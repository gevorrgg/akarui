import XCTest

/// Record the simulator from before launch to inspect the hand-off frame by frame.
/// A cold start has no minimum duration, so the logo need not be observable by XCTest.
@MainActor
final class MobileLaunchUITests: XCTestCase {
    private let app = XCUIApplication()

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiFreshProgress", "-AkaruiTestProgress", UUID().uuidString]
    }

    override func tearDown() async throws {
        app.terminate()
    }

    func testLaunchAndResume() {
        app.launch()
        let start = app.buttons["Start Learning"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 20))
        XCTAssertTrue(start.isHittable)
        XCTAssertFalse(app.staticTexts["Getting ready…"].exists)
        app.buttons["Edit Quick Practice"].firstMatch.tap()
        let editing = app.buttons["Replace Characters"].firstMatch
        XCTAssertTrue(editing.waitForExistence(timeout: 8))
        XCUIDevice.shared.press(.home)
        XCTAssertTrue(app.wait(for: .runningBackground, timeout: 8) || app.state == .runningBackgroundSuspended)
        app.activate()
        XCTAssertTrue(editing.waitForExistence(timeout: 8))
        XCTAssertTrue(editing.isHittable)
    }

    func testLaunchAtAnotherPage() {
        app.launchArguments += ["-AkaruiStartPage", "Lessons"]
        app.launch()
        let lesson = app.descendants(matching: .any)["lesson.kana-hiragana-a"].firstMatch
        XCTAssertTrue(lesson.waitForExistence(timeout: 20))
        XCTAssertTrue(lesson.isHittable)
        XCTAssertFalse(app.staticTexts["Getting ready…"].exists)
    }

    func testStartupFailure() {
        // A nonexistent sample on a disposable profile exercises the real startup error path.
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = "/missing-" + UUID().uuidString + ".json"
        app.launch()
        let error = app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'Akarui could not start:'")).firstMatch
        XCTAssertTrue(error.waitForExistence(timeout: 20))
        XCTAssertFalse(app.staticTexts["Getting ready…"].exists)
    }
}
