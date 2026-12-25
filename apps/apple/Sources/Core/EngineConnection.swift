import Foundation
import JavaScriptCore

struct EngineError: LocalizedError, Sendable {
    let code: String
    let message: String

    var errorDescription: String? { message }
}

/// The learning engine (akarui-engine.js, the same file every platform runs), in JavaScriptCore on a
/// queue of its own so that the interface never waits for it. Requests are handled one after
/// another, and the progress changes of each are saved before its result is returned.
final class EngineConnection: @unchecked Sendable {
    private let queue = DispatchQueue(label: "app.akarui.engine", qos: .userInitiated)
    private let progress: ProgressDatabase
    private let bundle: Bundle
    private var context: JSContext!
    private var engine: JSValue!
    private var lastException: String?

    private init(progress: ProgressDatabase, bundle: Bundle) {
        self.progress = progress
        self.bundle = bundle
    }

    /// Loads the engine and opens it with the saved progress.
    static func start(progress: ProgressDatabase, hasAudio: Bool, bundle: Bundle = .main) async throws -> EngineConnection {
        let connection = EngineConnection(progress: progress, bundle: bundle)

        try await connection.onEngineQueue {
            try connection.load()
            let savedProgress = try connection.readSavedProgress(hasAudio: hasAudio)
            _ = try connection.handle("open", arguments: savedProgress)
        }

        return connection
    }

    /// Loads the engine without opening it, for replaying recorded requests (spec/vectors) in tests.
    static func load(progress: ProgressDatabase, bundle: Bundle = .main) async throws -> EngineConnection {
        let connection = EngineConnection(progress: progress, bundle: bundle)
        try await connection.onEngineQueue { try connection.load() }
        return connection
    }

    /// Sends a whole request as the engine receives it and returns its whole response, after its
    /// changes have been saved. The recorded scenario every platform replays goes through here.
    func sendRaw(_ requestText: String) async throws -> JSONValue {
        try await onEngineQueue {
            try self.respond(to: requestText)
        }
    }

    /// Sends a request and returns its result, after its changes have been saved.
    func send(_ command: String, _ arguments: [String: JSONValue] = [:]) async throws -> JSONValue {
        try await onEngineQueue {
            try self.handle(command, arguments: arguments)
        }
    }

    func send<Result: Decodable>(_ command: String, _ arguments: [String: JSONValue] = [:], as type: Result.Type) async throws -> Result {
        let result = try await send(command, arguments)
        return try EngineCoding.decode(type, from: result)
    }

    private func onEngineQueue<Value: Sendable>(_ work: @escaping @Sendable () throws -> Value) async throws -> Value {
        try await withCheckedThrowingContinuation { continuation in
            queue.async {
                continuation.resume(with: Result { try work() })
            }
        }
    }

    // Loading

    private func load() throws {
        guard let bundleUrl = bundle.url(forResource: "akarui-engine", withExtension: "js") else {
            throw EngineError(code: "internal", message: "The engine is missing from the app.")
        }

        let source = try String(contentsOf: bundleUrl, encoding: .utf8)
        let context = JSContext()!

        context.exceptionHandler = { [weak self] _, exception in
            self?.lastException = exception?.toString()
        }

        context.evaluateScript(source, withSourceURL: bundleUrl)
        try throwIfJavaScriptFailed()

        context.setObject(createHost(), forKeyedSubscript: "akaruiHost" as NSString)
        context.evaluateScript("""
            var akaruiEngine = AkaruiEngine.create({
                readContent: function (fileName) { return akaruiHost.readContent(fileName); },
                readReviews: function () { return akaruiHost.readReviews(); }
            });
            """)
        try throwIfJavaScriptFailed()

        self.context = context
        self.engine = context.objectForKeyedSubscript("akaruiEngine")
    }

    /// What the engine may ask of the app: study material and the saved reviews.
    private func createHost() -> [String: Any] {
        let readContent: @convention(block) (String) -> String = { [unowned self] fileName in
            (try? self.readContentFile(fileName)) ?? "null"
        }

        let readReviews: @convention(block) () -> String = { [unowned self] in
            (try? self.readReviewsAsJson()) ?? "[]"
        }

        return ["readContent": readContent, "readReviews": readReviews]
    }

    /// Only plain file names are read, and only from the content folder.
    private func readContentFile(_ fileName: String) throws -> String {
        let isPlainFileName = !fileName.contains("/") && fileName.hasSuffix(".json")

        guard isPlainFileName, let contentFolder = bundle.url(forResource: "content", withExtension: nil) else {
            throw EngineError(code: "internal", message: "\"\(fileName)\" is not a content file.")
        }

        let fileUrl = contentFolder.appendingPathComponent(fileName)
        return try String(contentsOf: fileUrl, encoding: .utf8)
    }

    private func readReviewsAsJson() throws -> String {
        let reviews = try progress.allReviews().map { review -> JSONValue in
            [
                "symbol": .string(review.symbol),
                "skill": .string(review.skill),
                "exerciseId": .string(review.exerciseId),
                "score": .number(review.score),
                "reviewedAt": .number(review.reviewedAt),
            ]
        }

        return try encodeAsText(.array(reviews))
    }

    private func readSavedProgress(hasAudio: Bool) throws -> [String: JSONValue] {
        let characters = try progress.allCharacterTexts().map(decodeText)
        let words = try progress.allWordTexts().map(decodeText)
        let generalText = try progress.generalText()
        let general = try generalText.map(decodeText) ?? .null

        return ["characters": .array(characters), "words": .array(words), "general": general, "hasAudio": .bool(hasAudio)]
    }

    // Requests

    private func handle(_ command: String, arguments: [String: JSONValue]) throws -> JSONValue {
        var request = arguments
        request["command"] = .string(command)
        request["now"] = .number(Self.currentMilliseconds())

        let response = try respond(to: try encodeAsText(.object(request)))
        let isSuccessful = response["ok"]?.boolValue ?? false

        guard isSuccessful else {
            throw readError(response["error"] ?? .null)
        }

        return response["result"] ?? .null
    }

    /// Hands one request to the engine and saves the changes it reports, all or nothing.
    private func respond(to requestText: String) throws -> JSONValue {
        let responseText = engine.invokeMethod("handle", withArguments: [requestText])?.toString() ?? ""
        try throwIfJavaScriptFailed()

        let response = try decodeText(responseText)
        try saveChanges(response["changes"]?.arrayValue ?? [])

        return response
    }

    private func saveChanges(_ changes: [JSONValue]) throws {
        if changes.isEmpty {
            return
        }

        let progressChanges = try changes.map(ProgressChange.read)
        try progress.applyTogether(progressChanges)
    }

    private func readError(_ error: JSONValue) -> EngineError {
        let code = error["code"]?.text ?? "internal"
        let message = error["message"]?.text ?? "The engine failed."

        return EngineError(code: code, message: message)
    }

    private func throwIfJavaScriptFailed() throws {
        guard let exception = lastException else {
            return
        }

        lastException = nil
        throw EngineError(code: "internal", message: exception)
    }

    private func encodeAsText(_ value: JSONValue) throws -> String {
        let data = try EngineCoding.encoder.encode(value)
        return String(decoding: data, as: UTF8.self)
    }

    private func decodeText(_ text: String) throws -> JSONValue {
        try EngineCoding.decoder.decode(JSONValue.self, from: Data(text.utf8))
    }

    static func currentMilliseconds() -> Double {
        (Date().timeIntervalSince1970 * 1000).rounded()
    }
}
