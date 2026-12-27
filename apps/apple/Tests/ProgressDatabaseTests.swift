import SQLite3
import XCTest
@testable import Akarui_macOS

/// The saved progress: what the engine reports is kept, all of one response or none of it, and it is
/// all there again when the app opens next time.
final class ProgressDatabaseTests: XCTestCase {
    private var fileUrl: URL!

    override func setUpWithError() throws {
        fileUrl = try TestFolder.make().appendingPathComponent("progress.sqlite")
    }

    func testChangesAreKeptAfterReopening() throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        try database.applyTogether([
            .saveCharacter(["symbol": "字", "skills": [:]]),
            .saveGeneral(["dataVersion": 3]),
            .addReviews([["symbol": "字", "skill": "meaning", "exerciseId": "choice", "score": 1, "reviewedAt": 1_700_000_000_000]]),
        ])

        let reopened = try ProgressDatabase.open(at: fileUrl)

        XCTAssertEqual(try reopened.allCharacterTexts().count, 1)
        XCTAssertTrue(try reopened.allCharacterTexts()[0].contains("字"))
        XCTAssertNotNil(try reopened.generalText())
        XCTAssertEqual(try reopened.allReviews().map(\.symbol), ["字"])
        XCTAssertEqual(try reopened.allReviews().first?.reviewedAt, 1_700_000_000_000)
    }

    func testASavedCharacterIsReplacedNotDuplicated() throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        try database.applyTogether([.saveCharacter(["symbol": "日", "version": 1])])
        try database.applyTogether([.saveCharacter(["symbol": "日", "version": 2])])

        let texts = try database.allCharacterTexts()
        XCTAssertEqual(texts.count, 1)
        XCTAssertTrue(texts[0].contains("2"))
    }

    func testAFailedChangeSavesNothingOfItsResponse() throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        let unreadableReview: JSONValue = ["symbol": "字"]

        XCTAssertThrowsError(try database.applyTogether([
            .saveCharacter(["symbol": "月"]),
            .addReviews([unreadableReview]),
        ]))

        XCTAssertTrue(try database.allCharacterTexts().isEmpty, "Half of a response must never be saved.")
        XCTAssertTrue(try database.allReviews().isEmpty)
    }

    func testAnInterruptedReadCannotBeExportedOrMergedAsAnEmptyHistory() async throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        // A valid first row, then a runtime error in sqlite3_step rather than in prepare.
        try executeSQL("""
            INSERT INTO reviews (symbol, skill, exercise_id, score, reviewed_at)
                VALUES ('一', 'meaning', 'choice', 1, 1000), ('二', 'meaning', 'choice', 1, 2000);
            ALTER TABLE reviews RENAME TO saved_reviews;
            CREATE VIEW reviews AS SELECT id, symbol, skill, exercise_id, reviewed_at,
                CASE WHEN id = 2 THEN abs(-9223372036854775808) ELSE score END AS score FROM saved_reviews;
            """)

        XCTAssertThrowsError(try database.allReviews())
        for command in ["backup.export", "sync.merge"] {
            do {
                _ = try await engine.send(command)
                XCTFail("An unreadable history must stop \(command).")
            } catch is EngineError {}
        }

        try executeSQL("DROP VIEW reviews; ALTER TABLE saved_reviews RENAME TO reviews;")
        let backup = try await engine.send("backup.export")
        let file = try XCTUnwrap(JSONComparison.parseDocument(backup["text"]?.text ?? ""))
        XCTAssertEqual(file["reviews"]?.arrayValue.count, 2)
    }

    /// Unlike a failed answer, a failed mark can be rolled back while the exact session
    /// and drawing remain live in JavaScriptCore.
    func testFailedMarkLeavesTheOpenQuestionUsable() async throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        let engine = try await EngineConnection.start(progress: database, hasAudio: false)
        let intro = try await engine.send("session.start", as: SessionStep.self)
        let question = try await engine.send("session.continue", as: SessionStep.self)
        let mark = try XCTUnwrap(question.mark)
        XCTAssertEqual(intro.mark, mark)
        XCTAssertTrue(question.isQuestion)
        try executeSQL("CREATE TRIGGER deny_mark BEFORE INSERT ON general BEGIN SELECT RAISE(ABORT, 'Cannot write'); END;")
        do {
            _ = try await engine.send("marks.set", ["id": .string(mark.id), "field": "saved", "value": true])
            XCTFail("The write should have failed.")
        } catch is DatabaseError {}
        try executeSQL("DROP TRIGGER deny_mark;")
        let lookup = try await engine.send("marks.get", ["id": .string(mark.id)], as: MarkLookup.self)
        XCTAssertEqual(lookup.mark, mark)
        let feedback = try await engine.send("session.answer", [
            "answer": .null, "hasGivenUp": true, "milliseconds": 800
        ], as: Feedback.self)
        XCTAssertEqual(feedback.mark, mark, "Recovery must not discard the active question.")
    }

    func testAFailedSaveRequiresASuccessfulReloadBeforeAnotherRequest() async throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        let engine = try await EngineConnection.start(progress: database, hasAudio: true)
        try executeSQL("""
            CREATE TRIGGER deny_save BEFORE INSERT ON general BEGIN SELECT RAISE(ABORT, 'Cannot write'); END;
            """)
        do {
            _ = try await engine.send("settings.change", ["group": "appearance", "key": "palette", "value": "red"])
            XCTFail("The write should have failed.")
        } catch is DatabaseError {}

        try executeSQL("DROP TRIGGER deny_save; ALTER TABLE words RENAME TO missing_words;")
        do {
            _ = try await engine.send("settings")
            XCTFail("The unsaved change must not be visible if reloading fails.")
        } catch is DatabaseError {}

        try executeSQL("ALTER TABLE missing_words RENAME TO words;")
        let restored = try await engine.send("settings")
        XCTAssertEqual(restored["values"]?["appearance"]?["palette"]?.text, "blue")
    }

    func testWordsAreKeptReplacedAndDeleted() throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        try database.applyTogether([.saveWord(["text": "学校", "version": 1]), .saveWord(["text": "先生"])])
        try database.applyTogether([.saveWord(["text": "学校", "version": 2]), .deleteWord("先生")])

        let texts = try ProgressDatabase.open(at: fileUrl).allWordTexts()

        XCTAssertEqual(texts.count, 1)
        XCTAssertTrue(texts[0].contains("学校"))
        XCTAssertTrue(texts[0].contains("2"))
    }

    func testAnImportReplacesTheWordsToo() throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        try database.applyTogether([.saveWord(["text": "学校"])])
        try database.applyTogether([.replaceEverything(["general": [:], "characters": [], "words": [["text": "先生"]], "reviews": []])])

        let texts = try database.allWordTexts()

        XCTAssertEqual(texts.count, 1)
        XCTAssertTrue(texts[0].contains("先生"))
    }

    /// Progress saved before the app remembered words opens with everything in it, and can hold words.
    func testProgressFromTheFirstVersionIsMigrated() throws {
        try createProgressOfTheFirstVersion()

        let database = try ProgressDatabase.open(at: fileUrl)

        XCTAssertEqual(try database.allCharacterTexts().count, 1)
        XCTAssertEqual(try database.generalText(), "{}")
        XCTAssertEqual(try database.allReviews().map(\.symbol), ["日"])
        XCTAssertTrue(try database.allWordTexts().isEmpty)

        try database.applyTogether([.saveWord(["text": "学校"])])
        XCTAssertEqual(try database.allWordTexts().count, 1)
    }

    private func executeSQL(_ sql: String) throws {
        var connection: OpaquePointer?
        let result = sqlite3_open(fileUrl.path, &connection)
        defer { sqlite3_close(connection) }
        guard result == SQLITE_OK, sqlite3_exec(connection, sql, nil, nil, nil) == SQLITE_OK else {
            throw DatabaseError(message: String(cString: sqlite3_errmsg(connection)))
        }
    }

    private func createProgressOfTheFirstVersion() throws {
        try executeSQL("""
            CREATE TABLE characters (symbol TEXT PRIMARY KEY, progress TEXT NOT NULL);
            CREATE TABLE general (id INTEGER PRIMARY KEY CHECK (id = 1), data TEXT NOT NULL);
            CREATE TABLE reviews (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                symbol TEXT NOT NULL,
                skill TEXT NOT NULL,
                exercise_id TEXT NOT NULL,
                score REAL NOT NULL,
                reviewed_at INTEGER NOT NULL
            );
            INSERT INTO characters VALUES ('日', '{"symbol":"日"}');
            INSERT INTO general VALUES (1, '{}');
            INSERT INTO reviews (symbol, skill, exercise_id, score, reviewed_at) VALUES ('日', 'meaning', 'choice', 1, 1000);
            PRAGMA user_version = 1;
            """)
    }

    func testUnknownChangesAreRefused() {
        XCTAssertThrowsError(try ProgressChange.read(["kind": "rename-everything"]))
    }

    func testReviewsAreReadInTheOrderTheyWereMade() throws {
        let database = try ProgressDatabase.open(at: fileUrl)
        try database.applyTogether([.addReviews([
            ["symbol": "二", "skill": "meaning", "exerciseId": "e", "score": 1, "reviewedAt": 2_000],
            ["symbol": "一", "skill": "meaning", "exerciseId": "e", "score": 0.5, "reviewedAt": 1_000],
        ])])

        XCTAssertEqual(try database.allReviews().map(\.symbol), ["一", "二"])
    }
}
