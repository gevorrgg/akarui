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
    private var hasAudio = false
    private var needsReload = false
    let libraryPages = LibraryPages()
    /// The four library categories come from the initial home presentation. They
    /// are independent of the study route and do not require another home request.
    private(set) var libraryCategories: [Choice] = []
    private var widgetPublisher: WidgetDeckPublisher?

    private init(progress: ProgressDatabase, bundle: Bundle) {
        self.progress = progress
        self.bundle = bundle
    }

    /// Loads the engine and opens it with the saved progress.
    static func start(progress: ProgressDatabase, hasAudio: Bool, bundle: Bundle = .main,
                      widgetPublisher: WidgetDeckPublisher? = nil) async throws -> EngineConnection {
        let connection = EngineConnection(progress: progress, bundle: bundle)
        connection.widgetPublisher = widgetPublisher

        try await connection.onEngineQueue {
            try connection.load()
            let savedProgress = try connection.readSavedProgress(hasAudio: hasAudio)
            let home = try connection.handle("open", arguments: savedProgress)
            let initialHome = try EngineCoding.decode(HomeState.self, from: home)
            connection.libraryCategories = initialHome.scripts
            connection.libraryPages.setHome(initialHome)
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
            try self.reloadIfNeeded()
            return try self.respond(to: requestText)
        }
    }

    /// Sends a request and returns its result, after its changes have been saved.
    func send(_ command: String, _ arguments: [String: JSONValue] = [:]) async throws -> JSONValue {
        try await onEngineQueue {
            try self.reloadIfNeeded()
            return try self.handle(command, arguments: arguments)
        }
    }

    func send<Result: Decodable>(_ command: String, _ arguments: [String: JSONValue] = [:], as type: Result.Type) async throws -> Result {
        let result = try await send(command, arguments)
        return try EngineCoding.decode(type, from: result)
    }

    func lessons(script: String, search: String = "") async throws -> DeckLibrary {
        let request: LibraryPages.Request = ["script": .string(script), "search": .string(search)]
        return try await onEngineQueue {
            try self.reloadIfNeeded()
            return try self.libraryPages.readLessons(request) { try self.readPage("decks", request) }
        }
    }

    func cards(_ request: LibraryPages.Request) async throws -> BrowseState {
        try await onEngineQueue {
            try self.reloadIfNeeded()
            return try self.libraryPages.readCards(request) { try self.readPage("browse", request) }
        }
    }

    func home() async throws -> HomeState {
        try await onEngineQueue {
            try self.reloadIfNeeded()
            if let prepared = self.libraryPages.preparedHome { return prepared }
            let home: HomeState = try self.readPage("home", [:])
            self.libraryPages.setHome(home)
            return home
        }
    }

    func statistics(_ request: LibraryPages.Request) async throws -> StatisticsState {
        try await onEngineQueue {
            try self.reloadIfNeeded()
            return try self.libraryPages.readStatistics(request) { try self.readPage("statistics", request) }
        }
    }

    /// Decode a typed page directly instead of constructing thousands of JSONValue nodes,
    /// serializing them and decoding again. Browsing My Path never admits a lesson.
    private func readPage<Page: Decodable>(_ command: String, _ arguments: LibraryPages.Request) throws -> Page {
        let request = try requestText(command, arguments)
        let response = try EngineCoding.decoder.decode(PageResponse<Page>.self, from: invoke(request))
        try saveChanges(response.changes)
        guard response.ok, let page = response.result else {
            throw readError(response.error ?? .null)
        }
        return page
    }

    private struct PageResponse<Page: Decodable>: Decodable {
        let ok: Bool
        let result: Page?
        let error: JSONValue?
        let changes: [JSONValue]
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
        libraryPages.invalidateAll()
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
            do {
                return try self.readReviewsAsJson()
            } catch {
                // Never let a backup or merge mistake an unreadable history for an empty one.
                let context = JSContext.current()
                context?.exception = JSValue(newErrorFromMessage: error.localizedDescription, in: context)
                return ""
            }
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

    /// SQLite rolled back the write, but JavaScript already advanced the learner and session.
    /// Start with a fresh engine before the next request, retrying if the database is still unavailable.
    private func reloadIfNeeded() throws {
        guard needsReload else { return }

        let savedProgress = try readSavedProgress(hasAudio: hasAudio)
        try load()
        _ = try handle("open", arguments: savedProgress)
        needsReload = false
    }

    private func requestText(_ command: String, _ arguments: [String: JSONValue]) throws -> String {
        var request = arguments
        request["command"] = .string(command)
        request["now"] = .number(Self.currentMilliseconds())
        return try encodeAsText(.object(request))
    }

    private func handle(_ command: String, arguments: [String: JSONValue]) throws -> JSONValue {
        let response: JSONValue
        do {
            let impact: CacheImpact
            if command == "identity.save" { impact = .none }
            else if command == "marks.set", arguments["field"]?.text == "saved" { impact = .cards }
            else { impact = .all }
            response = try respond(to: requestText(command, arguments), impact: impact)
        } catch {
            // A failed SQLite commit must not discard a live question or the learner's
            // strokes. The inverse is valid only for this command, on this serial queue,
            // before any other engine request. Fall back to reloading on any mismatch.
            if needsReload, let rollback = ["marks.set": "marks.rollback", "identity.save": "identity.rollback"][command],
               undoUncommittedChange(rollback) { needsReload = false }
            throw error
        }
        let isSuccessful = response["ok"]?.boolValue ?? false

        guard isSuccessful else {
            throw readError(response["error"] ?? .null)
        }

        if command == "open" || command == "audio.set" {
            libraryPages.invalidateAll()
            hasAudio = arguments["hasAudio"]?.boolValue ?? false
        }
        if command == "open" || (command != "identity.save" && response["changes"]?.arrayValue.isEmpty == false) {
            publishWidgetSnapshot()
        }

        return response["result"] ?? .null
    }

    private func undoUncommittedChange(_ command: String) -> Bool {
        do {
            let request = try requestText(command, [:])
            let response = try EngineCoding.decoder.decode(JSONValue.self, from: invoke(request))
            return response["ok"]?.boolValue == true && response["result"]?["rolledBack"]?.boolValue == true
                && response["changes"]?.arrayValue.isEmpty == true
        } catch {
            return false
        }
    }

    /// Recheck time-sensitive collections such as recent mix-ups on foreground,
    /// even when there was no local edit and no sync file to merge.
    func refreshWidgetDecks() {
        queue.async { [weak self] in self?.publishWidgetSnapshot(recheckStorage: true) }
    }

    private func publishWidgetSnapshot(recheckStorage: Bool = false) {
        guard !needsReload else { return }
        widgetPublisher?.update(recheckStorage: recheckStorage) {
            let request = try requestText("widget.snapshot", [:])
            let response = try JSONDecoder().decode(PageResponse<WidgetDeckSnapshot>.self, from: invoke(request))
            guard response.ok, response.changes.isEmpty, let snapshot = response.result else {
                throw readError(response.error ?? .null)
            }
            return snapshot
        }
    }

    private func invoke(_ requestText: String) throws -> Data {
        let response = engine.invokeMethod("handle", withArguments: [requestText])?.toString() ?? ""
        try throwIfJavaScriptFailed()
        return Data(response.utf8)
    }

    private enum CacheImpact { case all, cards, none }

    /// Hands one request to the engine and saves the changes it reports, all or nothing.
    private func respond(to requestText: String, impact: CacheImpact = .all) throws -> JSONValue {
        do {
            let response = try EngineCoding.decoder.decode(JSONValue.self, from: invoke(requestText))
            try saveChanges(response["changes"]?.arrayValue ?? [], impact: impact)
            return response
        } catch {
            needsReload = true
            throw error
        }
    }

    private func saveChanges(_ changes: [JSONValue], impact: CacheImpact = .all) throws {
        if changes.isEmpty {
            return
        }

        do {
            let progressChanges = try changes.map(ProgressChange.read)
            try progress.applyTogether(progressChanges)
            switch impact {
            case .all: libraryPages.invalidateAll()
            case .cards: libraryPages.invalidateCards()
            case .none: break
            }
        } catch {
            needsReload = true
            throw error
        }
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
