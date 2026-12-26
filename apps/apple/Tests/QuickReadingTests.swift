import SQLite3
import XCTest
@testable import Akarui_macOS

/// A tiny, deterministic pack: two exact matches, one nearby level, and a forbidden script.
final class QuickReadingTests: XCTestCase {
    private func makeLibrary() throws -> ReadingLibrary {
        let url = try TestFolder.make().appendingPathComponent("pack.sqlite")
        var database: OpaquePointer?
        XCTAssertEqual(sqlite3_open(url.path, &database), SQLITE_OK)
        let schema = """
            CREATE TABLE samples (id INTEGER PRIMARY KEY, estimated_level INTEGER, script TEXT);
            INSERT INTO samples VALUES (1, 6, 'hiragana'), (2, 6, 'hiragana'), (3, 5, 'hiragana'), (4, 6, NULL);
            CREATE VIEW texts AS SELECT id, CAST(id AS TEXT) AS uid, 'Example' AS title, NULL AS subtitle,
                NULL AS title_english, '' AS author, '' AS origin, estimated_level, NULL AS assigned_level,
                6.0 AS difficulty, 40 AS characters, 2 AS reading_minutes, 0 AS unique_kanji,
                'food' AS primary_category, '' AS excerpt, script FROM samples;
            CREATE VIEW text_categories AS SELECT id AS text_id, primary_category AS category FROM texts;
            CREATE VIEW text_profiles AS SELECT id AS text_id, X'' AS kanji, X'' AS vocabulary FROM samples;
            CREATE TABLE kanji (id, symbol, akarui_level);
            CREATE TABLE vocabulary (id, kanji, is_akarui_word, is_common, is_kana_only, is_content_word);
            """
        XCTAssertEqual(sqlite3_exec(database, schema, nil, nil, nil), SQLITE_OK)
        sqlite3_close(database)
        return try ReadingLibrary(url: url)
    }

    func testOnlyExhaustedFiltersAreRelaxedAndScriptIsNeverDropped() async throws {
        let library = try makeLibrary()
        let settings = QuickReadingSettings(category: "food", level: .beginner, length: .short, script: .hiragana)
        func choose(skipping: Set<Int>) async throws -> QuickReadingChoice? {
            try await QuickReading.choose(library: library, profile: .empty, history: .init(), settings: settings, skipping: skipping)
        }

        let lastMatch = try await choose(skipping: [1])
        XCTAssertEqual(lastMatch?.text.id, 2)
        XCTAssertEqual(lastMatch?.relaxed, [])
        let fallback = try await choose(skipping: [1, 2])
        XCTAssertEqual(fallback?.text.id, 3)
        XCTAssertEqual(fallback?.relaxed, ["level"])
        let noMatch = try await choose(skipping: [1, 2, 3])
        XCTAssertNil(noMatch)
    }

    func testOldReadMarkerAndRankingSurviveTwoHundredNewerTexts() async throws {
        let history = try ReadingHistory(url: TestFolder.make().appendingPathComponent("history.sqlite"))
        await history.recordOpening(uid: "1", title: "First", at: Date(timeIntervalSince1970: 1))
        await history.setFinished(uid: "1", true)
        for index in 1...200 {
            await history.recordOpening(uid: "other-\(index)", title: "Other")
        }

        let snapshot = await history.snapshot()
        XCTAssertEqual(snapshot.newestFirst.count, 201)
        XCTAssertNotNil(snapshot.byUid["1"]?.finishedAt)
        let choice = try await QuickReading.choose(
            library: makeLibrary(), profile: .empty, history: snapshot,
            settings: QuickReadingSettings(level: .beginner, script: .hiragana), skipping: []
        )
        XCTAssertEqual(choice?.text.id, 2, "The older, finished text should lose the tie.")
    }
}
