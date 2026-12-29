import SQLite3
import XCTest
@testable import Akarui_macOS

/// A tiny, deterministic pack: two exact matches, one nearby level, and a forbidden script.
final class QuickReadingTests: XCTestCase {
    private func makeLibrary(withHiraganaEdition: Bool = false) throws -> ReadingLibrary {
        let url = try TestFolder.make().appendingPathComponent("pack.sqlite")
        var database: OpaquePointer?
        XCTAssertEqual(sqlite3_open(url.path, &database), SQLITE_OK)
        let schema = """
            CREATE TABLE samples (id INTEGER PRIMARY KEY, estimated_level INTEGER, script TEXT);
            INSERT INTO samples VALUES (1, 6, 'hiragana'), (2, 6, 'hiragana'), (3, 5, 'hiragana'), (4, 6, NULL), (5, 6, NULL);
            CREATE VIEW texts AS SELECT id, CAST(id AS TEXT) AS uid, 'Example' AS title, NULL AS subtitle,
                NULL AS title_english, '' AS author, '' AS origin, estimated_level, NULL AS assigned_level,
                6.0 AS difficulty, 40 AS characters, CASE WHEN id = 5 THEN 23 ELSE 2 END AS reading_minutes, 0 AS unique_kanji,
                'food' AS primary_category, '' AS excerpt, script FROM samples;
            CREATE VIEW text_categories AS SELECT id AS text_id, primary_category AS category FROM texts;
            CREATE VIEW text_profiles AS SELECT id AS text_id, X'' AS kanji, X'' AS vocabulary FROM samples;
            CREATE TABLE kanji (id, symbol, akarui_level);
            CREATE TABLE vocabulary (id, kanji, is_akarui_word, is_common, is_kana_only, is_content_word);
            """
        XCTAssertEqual(sqlite3_exec(database, schema, nil, nil, nil), SQLITE_OK)
        if withHiraganaEdition {
            let edition = """
                INSERT INTO samples VALUES (6, 4, NULL);
                CREATE TABLE hiragana_readings (text_id INTEGER PRIMARY KEY, level, minutes, title, excerpt, projection);
                INSERT INTO hiragana_readings VALUES (6, 6, 22, 'ひよりげた', 'あさ', '{}');
                """
            XCTAssertEqual(sqlite3_exec(database, edition, nil, nil, nil), SQLITE_OK)
        }
        sqlite3_close(database)
        return try ReadingLibrary(url: url)
    }

    func testEditionMatchesItsReadingLevelAndSourceLevelWithoutReplacingTheOriginal() async throws {
        let library = try makeLibrary(withHiraganaEdition: true)
        for level in [ReadingLevel.beginner, .n4] {
            let settings = QuickReadingSettings(level: level, length: .long, script: .hiragana)
            let choice = try await QuickReading.choose(library: library, profile: .empty, history: .init(), settings: settings, skipping: [])
            let offered = try XCTUnwrap(choice?.text)
            XCTAssertEqual(offered.uid, "6")
            XCTAssertEqual(offered.level, .n4)
            XCTAssertEqual(offered.hiraganaLevel, .beginner)
            XCTAssertEqual(offered.readingMinutes, 22)
            XCTAssertEqual(offered.title, "ひよりげた")
            XCTAssertEqual(offered.excerpt, "あさ")
            let page = try await library.page(.init(level: level, script: .hiragana), offset: 0, limit: 10)
            XCTAssertEqual(page.texts, [offered])
        }
        let original = try await library.summary(uid: "6")
        XCTAssertEqual(original?.title, "Example")
        XCTAssertEqual(original?.readingMinutes, 2)
        XCTAssertNil(original?.hiraganaLevel)
    }

    func testOldHistoryRemembersLastEditionWithoutSplittingProgress() async throws {
        let url = try TestFolder.make().appendingPathComponent("history.sqlite")
        var database: OpaquePointer?
        XCTAssertEqual(sqlite3_open(url.path, &database), SQLITE_OK)
        let legacy = """
            CREATE TABLE history (uid TEXT PRIMARY KEY, title, first_opened_at, last_opened_at,
                open_count, paragraph INTEGER NOT NULL DEFAULT 0, finished_at);
            INSERT INTO history VALUES ('example', 'Original', 1, 2, 3, 7, 5);
            """
        XCTAssertEqual(sqlite3_exec(database, legacy, nil, nil, nil), SQLITE_OK)
        sqlite3_close(database)
        let history = try ReadingHistory(url: url)
        let original = await history.snapshot().byUid["example"]
        XCTAssertEqual(original?.hiraganaOnly, false)
        await history.recordOpening(uid: "example", title: "ひらがな", hiraganaOnly: true)
        let reopened = try ReadingHistory(url: url)
        let snapshot = await reopened.snapshot()
        XCTAssertEqual(snapshot.newestFirst.count, 1)
        let entry = try XCTUnwrap(snapshot.byUid["example"])
        XCTAssertTrue(entry.hiraganaOnly)
        XCTAssertEqual(entry.paragraph, 7)
        XCTAssertEqual(entry.finishedAt, original?.finishedAt)
        XCTAssertEqual(entry.openCount, 4)
        await reopened.recordOpening(uid: "example", title: "Original")
        let final = await reopened.snapshot().byUid["example"]
        XCTAssertEqual(final?.hiraganaOnly, false)
        XCTAssertEqual(final?.paragraph, 7)
    }

    func testNoExplicitFilterIsDroppedToFindAnotherText() async throws {
        let library = try makeLibrary()
        var settings = QuickReadingSettings(category: "food", level: .beginner, length: .short, script: .hiragana)
        func choose(skipping: Set<String> = []) async throws -> QuickReadingChoice? {
            try await QuickReading.choose(library: library, profile: .empty, history: .init(), settings: settings, skipping: skipping)
        }

        let lastMatch = try await choose(skipping: ["1"])
        XCTAssertEqual(lastMatch?.text.uid, "2")
        let exhausted = try await choose(skipping: ["1", "2"])
        XCTAssertNil(exhausted)
        settings.length = .long
        let noLongHiragana = try await choose()
        XCTAssertNil(noLongHiragana)
        settings.script = .any
        let long = try await choose()
        XCTAssertEqual(long?.text.readingMinutes, 23)
        settings.category = "other"
        let wrongTopic = try await choose()
        XCTAssertNil(wrongTopic)
    }

    @MainActor
    func testRestoringThePanelKeepsTheExactUidAndRejectsResultsForPreviousFilters() async throws {
        let library = try makeLibrary()
        let filters = QuickReadingSettings(level: .beginner, length: .short, script: .hiragana)
        let session = QuickReadingSession()
        session.use(filters)
        try await session.find(for: filters) { skipped in
            try await QuickReading.choose(library: library, profile: .empty, history: .init(), settings: filters, skipping: skipped)
        }
        session.use(filters)
        XCTAssertEqual(session.choice?.text.uid, "1")
        try await session.find(for: filters) { skipped in
            XCTAssertEqual(skipped, ["1"])
            session.use(QuickReadingSettings(length: .long))
            session.use(filters)
            return try await QuickReading.choose(library: library, profile: .empty, history: .init(), settings: filters, skipping: skipped)
        }
        XCTAssertNil(session.choice)
        XCTAssertFalse(session.isChoosing)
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
