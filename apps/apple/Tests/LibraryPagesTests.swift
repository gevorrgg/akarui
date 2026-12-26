import XCTest
@testable import Akarui_macOS

/// Exercise the actual JavaScriptCore read path, including answers reused across tabs.
final class LibraryPagesTests: XCTestCase {
    func testEditsInvalidateTheCorrectScriptAndKeepWholeSounds() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("progress.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let initial = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(initial.editor.label, "Hiragana")
        XCTAssertEqual(initial.custom, [])
        let created = try await engine.send("deck.create", [
            "script": "hiragana", "name": "My sounds", "symbols": "きゃキャきゃきゅ",
        ], as: DeckDetail.self)
        XCTAssertEqual(created.kanji.map(\.symbol), ["きゃ", "きゅ"])
        let edited = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(edited.custom?.map(\.id), [created.id])
        let katakana = try await engine.lessons(script: "katakana")
        XCTAssertEqual(katakana.custom, [])
        let results = try await engine.lessons(script: "hiragana", search: "My sounds")
        XCTAssertEqual(results.results?.map(\.id), [created.id])
        let unfiltered = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(unfiltered, edited)
        _ = try await engine.send("deck.delete", ["id": .string(created.id)])
        let afterDeletion = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(afterDeletion.custom, [])
    }

    func testCardsAndLessonsRefreshTogetherAfterPractice() async throws {
        let database = try ProgressDatabase.open(at: TestFolder.make().appendingPathComponent("progress.sqlite"))
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let request: LibraryPages.Request = ["script": "hiragana"]
        let initial = try await engine.cards(request)
        XCTAssertEqual(initial.learnedCount, 0)
        let before = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(before.levels?.first?.learnedCount, 0)
        _ = try await engine.send("character.mark-known", ["symbol": "あ"])
        let updated = try await engine.cards(request)
        XCTAssertEqual(updated.learnedCount, 1)
        let after = try await engine.lessons(script: "hiragana")
        XCTAssertEqual(after.levels?.first?.learnedCount, 1)
    }
}
