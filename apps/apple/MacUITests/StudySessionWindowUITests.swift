import XCTest

/// A study session on the Mac covers the whole window: the pages' sidebar button and title leave
/// the toolbar while it runs, and the window keeps its close, minimise and zoom buttons.
@MainActor
final class StudySessionWindowUITests: XCTestCase {
    private var app: XCUIApplication!

    override func setUp() async throws {
        continueAfterFailure = false
        app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "session-\(UUID().uuidString)"]
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30), "The main window should open.")
    }

    override func tearDown() async throws {
        app.terminate()
    }

    func testASessionTakesThePageControlsOutOfTheToolbar() {
        let window = app.windows.firstMatch
        let toolbar = window.toolbars.firstMatch
        XCTAssertTrue(toolbar.buttons["Hide Sidebar"].exists, "The pages should have a sidebar button.")
        XCTAssertTrue(toolbar.staticTexts["Learn"].exists, "The pages should have a title.")

        app.buttons["Start Learning"].click()
        XCTAssertTrue(window.buttons["End the session"].waitForExistence(timeout: 10), "A session should start.")

        let isGone = NSPredicate(format: "exists == false")
        wait(for: [expectation(for: isGone, evaluatedWith: toolbar.buttons["Hide Sidebar"])], timeout: 5)
        XCTAssertFalse(toolbar.staticTexts["Learn"].exists, "The page's title should leave with it.")
        XCTAssertTrue(window.buttons["_XCUI:CloseWindow"].exists, "The window should keep its close button.")
        keepScreenshot(of: window, named: "session")

        window.buttons["End the session"].click()
        XCTAssertTrue(toolbar.buttons["Hide Sidebar"].waitForExistence(timeout: 5), "The sidebar button should come back.")
        XCTAssertTrue(toolbar.staticTexts["Learn"].exists, "The page's title should come back.")
    }

    private func keepScreenshot(of element: XCUIElement, named name: String) {
        let attachment = XCTAttachment(screenshot: element.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
