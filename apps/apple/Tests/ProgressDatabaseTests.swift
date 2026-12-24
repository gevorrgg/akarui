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
