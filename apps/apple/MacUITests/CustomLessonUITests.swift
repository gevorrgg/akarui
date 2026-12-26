import XCTest

/// Save real Japanese text through the Mac editor and verify that reopening the lesson
/// and starting a session use whole sounds in the selected alphabet.
@MainActor
final class CustomLessonUITests: XCTestCase {
    private let app = XCUIApplication()
    private var window: XCUIElement { app.windows.firstMatch }

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiTestProgress", "custom-\(UUID().uuidString)", "-AkaruiStartPage", "Lessons"]
        app.launch()
    }

    override func tearDown() async throws {
        app.terminate()
    }

    func testHiraganaLesson() {
        checkLesson(script: "Hiragana", other: "Katakana", first: "きゃ", second: "きゅ", foreign: "キャ")
    }

    func testKatakanaLesson() {
        checkLesson(script: "Katakana", other: "Hiragana", first: "キャ", second: "キュ", foreign: "きゃ")
    }

    private func checkLesson(script: String, other: String, first: String, second: String, foreign: String) {
        let name = "練習"
        let newLesson = window.buttons["New Lesson"]
        XCTAssertTrue(window.buttons[script].waitForExistence(timeout: 15))
        window.buttons[script].click()
        XCTAssertTrue(window.buttons["Basic"].waitForExistence(timeout: 8))
        newLesson.click()
        let title = app.textFields["lesson-name"].firstMatch
        XCTAssertTrue(title.waitForExistence(timeout: 5))
        title.coordinate(withNormalizedOffset: CGVector(dx: 0.9, dy: 0.5)).click()
        title.typeText(name)
        XCTAssertEqual(title.value as? String, name)
        let symbols = app.descendants(matching: .any)["lesson-symbols"].firstMatch
        XCTAssertTrue(symbols.exists)
        capture("new-" + script)
        let rule = "Only " + script.lowercased()
        let hint = NSPredicate(format: "label CONTAINS %@ OR value CONTAINS %@", rule, rule)
        XCTAssertTrue(app.staticTexts.matching(hint).firstMatch.exists)
        symbols.click()
        symbols.typeText(first + foreign + first)
        save()
        XCTAssertTrue(tile(first).waitForExistence(timeout: 5))
        XCTAssertFalse(tile(foreign).exists)

        app.descendants(matching: .any)["lesson-actions"].firstMatch.click()
        app.menuItems["Edit Lesson…"].firstMatch.click()
        XCTAssertTrue(symbols.waitForExistence(timeout: 5))
        symbols.click()
        symbols.typeKey("a", modifierFlags: .command)
        symbols.typeText(first + second)
        save()
        XCTAssertTrue(tile(second).waitForExistence(timeout: 5))
        capture("edited-" + script)

        app.terminate()
        app.launch()
        XCTAssertTrue(window.buttons[other].waitForExistence(timeout: 10))
        window.buttons[other].click()
        let custom = window.links.matching(NSPredicate(format: "label BEGINSWITH %@", name + ",")).firstMatch
        let otherRow = other == "Katakana" ? "ア イ ウ エ オ" : "あ い う え お"
        XCTAssertTrue(window.links.matching(NSPredicate(format: "label CONTAINS %@", otherRow)).firstMatch.waitForExistence(timeout: 5))
        XCTAssertFalse(custom.exists)
        window.buttons[script].click()
        XCTAssertTrue(custom.waitForExistence(timeout: 5))
        custom.click()
        XCTAssertTrue(tile(second).waitForExistence(timeout: 5))
        window.buttons["Start Lesson"].click()
        XCTAssertTrue(window.staticTexts[first].firstMatch.waitForExistence(timeout: 5))
        XCTAssertFalse(window.staticTexts[foreign].exists)
        capture("started-" + script)
    }

    private func save() {
        let button = app.buttons["Save"].firstMatch
        button.click()
        XCTAssertTrue(button.waitForNonExistence(timeout: 5))
    }

    private func tile(_ symbol: String) -> XCUIElement {
        window.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", symbol + ",")).firstMatch
    }

    private func capture(_ name: String) {
        let attachment = XCTAttachment(screenshot: window.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
