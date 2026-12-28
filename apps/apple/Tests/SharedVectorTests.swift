import XCTest
@testable import Akarui_macOS

/// Replays spec/vectors/study-scenario.json, recorded with the reference engine in Node, through
/// JavaScriptCore. Every response must match, so the same learning history gives the same
/// scheduling here as on every other platform (the .NET apps replay it through Jint).
final class SharedVectorTests: XCTestCase {
    private static let relativeTolerance = 1e-9

    func testEveryResponseMatchesTheReferenceEngine() async throws {
        let vectorsUrl = try XCTUnwrap(Bundle(for: Self.self).url(forResource: "study-scenario", withExtension: "json"))
        let vectors = try EngineCoding.decoder.decode(JSONValue.self, from: Data(contentsOf: vectorsUrl))
        let exchanges = vectors["exchanges"]?.arrayValue ?? []
        XCTAssertGreaterThan(exchanges.count, 50, "The scenario should hold a whole study history.")

        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("progress.sqlite"))
        let engine = try await EngineConnection.load(progress: database)

        var checkedPersistedReviews = false
        for (index, exchange) in exchanges.enumerated() {
            let request = exchange["request"] ?? .null
            let requestText = String(decoding: try EngineCoding.encoder.encode(request), as: UTF8.self)
            let actual = try await engine.sendRaw(requestText)
            let difference = JSONComparison.findDifference(expected: exchange["response"] ?? .null, actual: actual, tolerance: Self.relativeTolerance, path: "response")

            XCTAssertNil(difference, "Exchange \(index) (\(request["command"]?.text ?? "?")) differs: \(difference ?? "")")

            if difference != nil {
                return
            }

            // Introductory checks are intentionally not reviews. Compare the actual
            // persisted count to each reference export rather than the question count.
            if request["command"]?.text == "backup.export" {
                let text = try XCTUnwrap(exchange["response"]?["result"]?["text"]?.text)
                let backup = try XCTUnwrap(JSONComparison.parseDocument(text))
                let reviews = try XCTUnwrap(backup["reviews"]?.arrayValue)
                XCTAssertEqual(try database.allReviews().count, reviews.count)
                checkedPersistedReviews = checkedPersistedReviews || !reviews.isEmpty
            }
        }
        XCTAssertTrue(checkedPersistedReviews, "The scenario should exercise review persistence.")
    }
}

/// Compares two JSON values; numbers may differ by a relative tolerance, as JavaScript engines may
/// round the last bit of floating-point results differently.
enum JSONComparison {
    static func findDifference(expected: JSONValue, actual: JSONValue, tolerance: Double, path: String) -> String? {
        switch (expected, actual) {
        case (.number(let expectedNumber), .number(let actualNumber)):
            let scale = max(abs(expectedNumber), abs(actualNumber), 1)
            return abs(expectedNumber - actualNumber) <= tolerance * scale ? nil : "\(path): \(expectedNumber) ≠ \(actualNumber)"

        case (.array(let expectedItems), .array(let actualItems)):
            guard expectedItems.count == actualItems.count else {
                return "\(path): \(expectedItems.count) items ≠ \(actualItems.count)"
            }

            for (index, pair) in zip(expectedItems, actualItems).enumerated() {
                if let difference = findDifference(expected: pair.0, actual: pair.1, tolerance: tolerance, path: "\(path)[\(index)]") {
                    return difference
                }
            }

            return nil

        case (.object(let expectedFields), .object(let actualFields)):
            guard Set(expectedFields.keys) == Set(actualFields.keys) else {
                let missing = Set(expectedFields.keys).subtracting(actualFields.keys).sorted()
                let extra = Set(actualFields.keys).subtracting(expectedFields.keys).sorted()
                return "\(path): missing \(missing), extra \(extra)"
            }

            for key in expectedFields.keys.sorted() {
                if let difference = findDifference(expected: expectedFields[key]!, actual: actualFields[key]!, tolerance: tolerance, path: "\(path).\(key)") {
                    return difference
                }
            }

            return nil

        case (.string(let expectedText), .string(let actualText)) where expectedText != actualText:
            // A backup is a JSON document inside a string; its numbers get the same tolerance.
            guard let expectedDocument = parseDocument(expectedText), let actualDocument = parseDocument(actualText) else {
                return "\(path): \"\(expectedText.prefix(80))\" ≠ \"\(actualText.prefix(80))\""
            }

            return findDifference(expected: expectedDocument, actual: actualDocument, tolerance: tolerance, path: "\(path)<json>")

        default:
            return expected == actual ? nil : "\(path): \(expected) ≠ \(actual)"
        }
    }
}

extension JSONComparison {
    /// Only objects and arrays count as documents; a plain word that happens to be JSON does not.
    static func parseDocument(_ text: String) -> JSONValue? {
        guard text.first == "{" || text.first == "[" else {
            return nil
        }

        return try? EngineCoding.decoder.decode(JSONValue.self, from: Data(text.utf8))
    }
}

/// A fresh folder for one test's files.
enum TestFolder {
    static func make() throws -> URL {
        let folderUrl = FileManager.default.temporaryDirectory.appendingPathComponent("AkaruiTests-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: folderUrl, withIntermediateDirectories: true)
        return folderUrl
    }
}
