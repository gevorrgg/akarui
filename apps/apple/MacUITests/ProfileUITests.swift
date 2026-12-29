import XCTest

extension XCUIApplication {
    /// Exercise the actual nested link rather than jumping to a private debug destination.
    @MainActor
    func openPracticeFromProfile() {
        let window = windows.firstMatch
        window.typeKey("5", modifierFlags: .command)
        let link = window.descendants(matching: .any)["profile.exercises"].firstMatch
        XCTAssertTrue(link.waitForExistence(timeout: 10))
        if !link.isHittable { window.scrollViews["profile.sections"].firstMatch.scroll(byDeltaX: 0, deltaY: -2400) }
        XCTAssertTrue(link.wait(for: \.isHittable, toEqual: true, timeout: 5))
        link.click()
        XCTAssertTrue(window.buttons["Exercise Settings"].firstMatch.waitForExistence(timeout: 10))
    }
}

@MainActor
final class ProfileUITests: XCTestCase {
    private let app = XCUIApplication()
    private var window: XCUIElement { app.windows.firstMatch }

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiTestProgress", "profile-\(UUID().uuidString)", "-ApplePersistenceIgnoreState", "YES"]
        app.launch()
        XCTAssertTrue(window.buttons["Start Learning"].waitForExistence(timeout: 30))
    }

    override func tearDown() async throws { app.terminate() }

    func testEditingCancellingAndRelaunching() {
        window.typeKey("5", modifierFlags: .command)
        let edit = window.buttons["profile.edit"].firstMatch
        XCTAssertTrue(edit.waitForExistence(timeout: 8))
        XCTAssertFalse(window.buttons["profile.settings"].exists)
        capture("profile")
        edit.click()
        let input = app.textFields["profile.name"].firstMatch
        XCTAssertTrue(input.waitForExistence(timeout: 5))
        let original = input.value as? String
        XCTAssertFalse((original ?? "").isEmpty)
        capture("profile-editor")
        app.buttons["profile.suggest"].firstMatch.click()
        XCTAssertTrue(input.wait(for: \.isEnabled, toEqual: true, timeout: 6))
        XCTAssertNotEqual(input.value as? String, original)
        app.buttons["Cancel"].firstMatch.click()
        XCTAssertTrue(input.waitForNonExistence(timeout: 4))
        edit.click()
        XCTAssertTrue(input.waitForExistence(timeout: 5))
        XCTAssertEqual(input.value as? String, original)
        app.buttons["profile.suggest"].firstMatch.click()
        XCTAssertTrue(input.wait(for: \.isEnabled, toEqual: true, timeout: 6))
        let changed = input.value as? String
        XCTAssertNotEqual(changed, original)
        app.buttons["Save"].firstMatch.click()
        XCTAssertTrue(input.waitForNonExistence(timeout: 5))
        app.terminate()
        app.launch()
        XCTAssertTrue(window.buttons["Start Learning"].waitForExistence(timeout: 30))
        window.typeKey("5", modifierFlags: .command)
        XCTAssertTrue(edit.waitForExistence(timeout: 8))
        edit.click()
        XCTAssertTrue(input.waitForExistence(timeout: 5))
        XCTAssertEqual(input.value as? String, changed)
    }

    func testDataAndExercisesAreInsideProfile() {
        app.openPracticeFromProfile()
        XCTAssertTrue(window.buttons["Start Smart session"].waitForExistence(timeout: 8))
        capture("exercises")
        window.buttons["Exercise Settings"].click()
        XCTAssertTrue(window.popUpButtons["exercises.sessionType"].firstMatch.waitForExistence(timeout: 6))
        capture("exercise-settings")
        for _ in 0..<2 {
            let back = window.toolbars.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Back'")).firstMatch
            XCTAssertTrue(back.waitForExistence(timeout: 5))
            back.click()
        }
        let erase = window.buttons["Erase All Progress"].firstMatch
        XCTAssertTrue(erase.wait(for: \.isHittable, toEqual: true, timeout: 5))
        XCTAssertTrue(window.buttons["Export a Backup"].exists)
        XCTAssertTrue(window.buttons["Restore from a Backup"].exists)
        XCTAssertTrue(window.buttons["Sync Through a Folder"].exists)
        capture("profile-data")
        erase.click()
        let cancel = app.buttons["Cancel"].firstMatch
        XCTAssertTrue(cancel.waitForExistence(timeout: 5))
        cancel.click()
    }

    /// Swapping the sidebar root must not interpret a stack reset as Back.
    func testIndependentSidebarHistories() {
        app.openPracticeFromProfile()
        let settings = window.buttons["Exercise Settings"].firstMatch
        XCTAssertTrue(settings.waitForExistence(timeout: 8))
        settings.click()
        let picker = window.popUpButtons["exercises.sessionType"].firstMatch
        XCTAssertTrue(picker.waitForExistence(timeout: 8))
        window.typeKey("4", modifierFlags: .command)
        let card = window.buttons["あ, not studied yet"].firstMatch
        XCTAssertTrue(card.waitForExistence(timeout: 8))
        card.click()
        let back = window.toolbars.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Back'")).firstMatch
        XCTAssertTrue(back.waitForExistence(timeout: 6))
        window.typeKey("5", modifierFlags: .command)
        XCTAssertTrue(picker.waitForExistence(timeout: 8))
        back.click()
        XCTAssertTrue(settings.waitForExistence(timeout: 6))
        let showSidebar = window.toolbars.buttons["Show Sidebar"]
        if showSidebar.exists { showSidebar.click() }
        let cards = window.outlines.firstMatch.staticTexts["Cards"]
        XCTAssertTrue(cards.waitForExistence(timeout: 5))
        cards.click()
        XCTAssertTrue(back.waitForExistence(timeout: 6))
        back.click()
        XCTAssertTrue(card.waitForExistence(timeout: 8))
    }

    private func capture(_ title: String) {
        let attachment = XCTAttachment(screenshot: window.screenshot())
        attachment.name = title
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
