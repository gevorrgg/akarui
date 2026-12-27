import XCTest

/// Every test owns its progress database, including the restart that checks persistence.
@MainActor
final class LearnControlsUITests: XCTestCase {
    private let app = XCUIApplication()
    private var window: XCUIElement { app.windows.firstMatch }
    private var sheet: XCUIElement { app.sheets.firstMatch }
    private var start: XCUIElement { window.buttons["Start Learning"].firstMatch }
    private var resume: XCUIElement { window.buttons["Continue Learning"].firstMatch }

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiTestProgress", "learn-controls-\(UUID().uuidString)"]
        app.launch()
        XCTAssertTrue(start.waitForExistence(timeout: 30))
    }

    override func tearDown() async throws {
        app.terminate()
    }

    func testSingleActionAndSavedProfileAfterQuickPractice() {
        assertSingleAction(start)
        assertUniformGrid()
        capture("learn")
        window.typeKey("4", modifierFlags: .command)
        let settings = window.buttons["Exercise Settings"].firstMatch
        XCTAssertTrue(settings.waitForExistence(timeout: 8))
        settings.click()
        let picker = window.popUpButtons["exercises.sessionType"].firstMatch
        XCTAssertTrue(picker.waitForExistence(timeout: 8))
        XCTAssertEqual(picker.value as? String, "Smart session")
        picker.click()
        picker.menuItems["Weak spots"].firstMatch.click()
        let changed = NSPredicate(format: "value == %@", "Weak spots")
        wait(for: [expectation(for: changed, evaluatedWith: picker)], timeout: 8)
        window.typeKey("1", modifierFlags: .command)
        XCTAssertTrue(start.waitForExistence(timeout: 8))
        XCTAssertFalse(window.staticTexts["Weak spots"].exists)

        // A focused shortcut can introduce a character even on a missed-only plan.
        window.buttons["Characters"].firstMatch.click()
        let card = window.buttons["Got it"].firstMatch
        XCTAssertTrue(card.waitForExistence(timeout: 10))
        card.click()
        XCTAssertTrue(card.waitForNonExistence(timeout: 8))
        window.buttons["End the session"].firstMatch.click()
        XCTAssertTrue(resume.waitForExistence(timeout: 8))

        app.terminate()
        app.launch()
        XCTAssertTrue(resume.waitForExistence(timeout: 30))
        assertSingleAction(resume)
        capture("continue-learning")
        resume.click()
        // The temporary shortcut must not replace the saved missed-only profile.
        XCTAssertTrue(window.staticTexts["No weak spots right now"].firstMatch.waitForExistence(timeout: 10))
    }

    func testReplacementChoicesAndCancelDoNotChangeSlots() {
        openEditor()
        capture("quick-practice-editor")
        sheet.buttons["Replace Words"].firstMatch.click()
        let replacement = sheet.buttons["Difficult Characters"].firstMatch
        XCTAssertTrue(replacement.waitForExistence(timeout: 5))
        capture("quick-practice-choices")
        for name in ["Words", "Characters", "Handwriting", "Listening"] {
            XCTAssertFalse(sheet.buttons[name].exists)
        }
        replacement.click()
        XCTAssertTrue(sheet.buttons["Replace Difficult Characters"].firstMatch.waitForExistence(timeout: 5))
        sheet.buttons["Cancel"].firstMatch.click()
        XCTAssertTrue(sheet.waitForNonExistence(timeout: 8))
        XCTAssertTrue(window.buttons["Words"].exists)
        XCTAssertFalse(window.buttons["Difficult Characters"].exists)
        assertUniformGrid()
    }

    func testDragReorderPersistsAndRestoreDefaultsIsOnlyADraft() {
        openEditor()
        let words = sheet.buttons["Replace Words"].firstMatch
        let characters = sheet.buttons["Replace Characters"].firstMatch
        XCTAssertGreaterThan(words.frame.midY, characters.frame.midY)
        // The native Mac reorder grip sits immediately before the replacement button.
        let grip = words.coordinate(withNormalizedOffset: CGVector(dx: 0, dy: 0.5))
            .withOffset(CGVector(dx: -19, dy: 0))
        let first = characters.coordinate(withNormalizedOffset: CGVector(dx: 0, dy: 0.1))
            .withOffset(CGVector(dx: -19, dy: 0))
        grip.click(forDuration: 0.2, thenDragTo: first)
        XCTAssertLessThan(words.frame.midY, characters.frame.midY)
        sheet.buttons["Done"].firstMatch.click()
        XCTAssertTrue(sheet.waitForNonExistence(timeout: 8))

        app.terminate()
        app.launch()
        XCTAssertTrue(start.waitForExistence(timeout: 30))
        assertWordsFirst()
        openEditor()
        sheet.buttons["Restore Defaults"].firstMatch.click()
        XCTAssertGreaterThan(words.frame.midY, characters.frame.midY)
        sheet.buttons["Cancel"].firstMatch.click()
        XCTAssertTrue(sheet.waitForNonExistence(timeout: 8))
        assertWordsFirst()
    }

    private func openEditor() {
        window.buttons["Edit Quick Practice"].firstMatch.click()
        XCTAssertTrue(sheet.buttons["Replace Words"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertEqual(sheet.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Replace '")).count, 4)
    }

    private func assertWordsFirst() {
        let words = window.buttons["Words"].firstMatch.frame
        let characters = window.buttons["Characters"].firstMatch.frame
        XCTAssertEqual(words.midY, characters.midY, accuracy: 1)
        XCTAssertLessThan(words.midX, characters.midX)
    }

    private func assertSingleAction(_ action: XCUIElement) {
        let known = window.buttons.matching(identifier: "I already know hiragana")
        XCTAssertEqual(known.count, 1)
        XCTAssertEqual(known.firstMatch.frame.midX, action.frame.midX, accuracy: 1)
        XCTAssertLessThan(action.frame.maxY, known.firstMatch.frame.minY)
        XCTAssertFalse(window.descendants(matching: .any)["learn.sessionType"].firstMatch.exists)
        XCTAssertFalse(window.staticTexts["Smart session"].exists)
    }

    private func assertUniformGrid() {
        let frames = ["Characters", "Words", "Handwriting", "Listening"].map { window.buttons[$0].firstMatch.frame }
        for frame in frames {
            XCTAssertEqual(frame.width, frames[0].width, accuracy: 1)
            XCTAssertEqual(frame.height, frames[0].height, accuracy: 1)
        }
        XCTAssertEqual(frames[0].minX, frames[2].minX, accuracy: 1)
        XCTAssertEqual(frames[1].minX, frames[3].minX, accuracy: 1)
        XCTAssertEqual(frames[0].minY, frames[1].minY, accuracy: 1)
        XCTAssertEqual(frames[2].minY, frames[3].minY, accuracy: 1)
        XCTAssertGreaterThan(frames[1].minX, frames[0].maxX)
        XCTAssertGreaterThan(frames[2].minY, frames[0].maxY)
    }

    private func capture(_ name: String) {
        let attachment = XCTAttachment(screenshot: window.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
