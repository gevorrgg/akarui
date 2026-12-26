import Carbon
import XCTest

/// The Mac Settings window, driven as a Mac user would: ⌘, opens it, its toolbar switches panes and
/// names the window after the pane, it reopens on the pane last used, and what is changed in it shows
/// at once and is still there after a relaunch. Each test keeps its progress in its own scratch
/// database, never in the learner's.
@MainActor
final class SettingsWindowUITests: XCTestCase {
    private static let paneTitles = ["Appearance", "Sound", "Data"]
    private var app: XCUIApplication!
    private var progressName = ""

    override func setUp() async throws {
        continueAfterFailure = false
        progressName = "settings-\(UUID().uuidString)"
        app = XCUIApplication()
        launch()
    }

    override func tearDown() async throws {
        app.terminate()
    }

    func testCommandCommaOpensSettingsWithItsThreePanes() {
        openSettings()
        let window = settingsWindow

        choosePane("Sound")
        XCTAssertTrue(window.descendants(matching: .any)["setting.sound.playsAutomatically"].waitForExistence(timeout: 5))
        keepScreenshot(of: window, named: "sound")

        choosePane("Data")
        XCTAssertTrue(window.buttons["Export a Backup"].waitForExistence(timeout: 5))
        XCTAssertTrue(window.buttons["Restore from a Backup"].exists)
        keepScreenshot(of: window, named: "data")

        // Erasing asks first; cancelling keeps everything.
        window.buttons["Erase All Progress"].click()
        let cancel = app.buttons["Cancel"]
        XCTAssertTrue(cancel.waitForExistence(timeout: 5), "Erasing should ask first.")
        keepScreenshot(of: window, named: "erase-asks")
        cancel.click()

        choosePane("Appearance")
        XCTAssertTrue(window.descendants(matching: .any)["setting.appearance.colorMode"].waitForExistence(timeout: 5))
        keepScreenshot(of: window, named: "appearance")

        // Back goes to the pane before, Forward returns, as in System Settings.
        window.typeKey(Self.character(forKeyCode: UInt16(kVK_ANSI_LeftBracket)), modifierFlags: .command)
        wait(for: [expectation(for: NSPredicate(format: "title == 'Data'"), evaluatedWith: settingsWindow)], timeout: 5)
        window.typeKey(Self.character(forKeyCode: UInt16(kVK_ANSI_RightBracket)), modifierFlags: .command)
        wait(for: [expectation(for: NSPredicate(format: "title == 'Appearance'"), evaluatedWith: settingsWindow)], timeout: 5)
    }

    /// The search field finds settings by name, and the sidebar keeps only the panes it finds them in.
    func testSearchFindsSettings() {
        openSettings()
        let window = settingsWindow
        let search = window.searchFields.firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 5))
        search.coordinate(withNormalizedOffset: CGVector(dx: 0.7, dy: 0.5)).click()
        // Japanese input methods can enter full-width Latin letters. This also exercises the
        // Unicode path through XCTest on a Mac whose current keyboard has no Latin keys.
        search.typeText("Ｖｏｉｃｅ")
        keepScreenshot(of: window, named: "search-query")

        wait(for: [expectation(for: NSPredicate(format: "title == 'Sound'"), evaluatedWith: settingsWindow)], timeout: 5)
        XCTAssertTrue(window.descendants(matching: .any)["setting.sound.voiceName"].waitForExistence(timeout: 5))
        XCTAssertFalse(window.descendants(matching: .any)["setting.sound.speed"].exists)
        XCTAssertFalse(window.outlines.firstMatch.staticTexts["Appearance"].exists)
        keepScreenshot(of: window, named: "search")
    }

    func testTheAppMenuHasSettings() {
        let appMenu = app.menuBars.menuBarItems["Akarui"]
        XCTAssertTrue(appMenu.exists, "The app menu should be called Akarui.")
        appMenu.click()
        app.menuBars.menuItems["Settings…"].click()
        XCTAssertTrue(settingsWindow.waitForExistence(timeout: 10), "Akarui > Settings… should open Settings.")
    }

    func testSettingsReopenOnThePaneLastUsed() {
        openSettings()
        choosePane("Sound")
        closeSettings()

        openSettings()
        XCTAssertEqual(settingsWindow.title, "Sound", "Settings should reopen on the pane last used.")

        // And after a relaunch.
        closeSettings()
        app.terminate()
        launch()
        openSettings()
        XCTAssertEqual(settingsWindow.title, "Sound")

        choosePane("Appearance")
    }

    func testChangesShowAtOnceAndOutlastARelaunch() {
        openSettings()
        choosePane("Appearance")
        let window = settingsWindow

        choose("Compact", in: "setting.appearance.layout")
        choose("Dark", in: "setting.appearance.colorMode")
        window.buttons["Matcha colours"].click()

        let animations = window.switches["setting.appearance.usesAnimations"]
        XCTAssertTrue(animations.waitForExistence(timeout: 5))
        let animationsWereOn = isOn(animations)
        animations.click()
        XCTAssertNotEqual(isOn(animations), animationsWereOn)

        // At once: the main window is already in the new appearance.
        keepScreenshot(of: mainWindow, named: "main-window-after-the-change")
        keepScreenshot(of: window, named: "settings-after-the-change")

        closeSettings()
        app.terminate()
        launch()
        openSettings()
        choosePane("Appearance")
        let reopened = settingsWindow

        XCTAssertEqual(popUpValue("setting.appearance.layout"), "Compact")
        XCTAssertEqual(popUpValue("setting.appearance.colorMode"), "Dark")
        XCTAssertTrue(reopened.buttons["Matcha colours"].isSelected, "The chosen colours should be kept.")
        XCTAssertNotEqual(isOn(reopened.switches["setting.appearance.usesAnimations"]), animationsWereOn)
    }

    // Driving the app

    private func launch() {
        app.launchArguments = ["-AkaruiTestProgress", progressName]
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30), "The main window should open.")
    }

    private var settingsWindow: XCUIElement {
        app.windows.matching(NSPredicate(format: "title IN %@", Self.paneTitles)).firstMatch
    }

    private var mainWindow: XCUIElement {
        app.windows.matching(NSPredicate(format: "NOT (title IN %@)", Self.paneTitles)).firstMatch
    }

    private func openSettings() {
        pressCommand(withKeyCode: UInt16(kVK_ANSI_Comma))
        XCTAssertTrue(settingsWindow.waitForExistence(timeout: 10), "⌘, should open Settings.")
    }

    private func closeSettings() {
        pressCommand(withKeyCode: UInt16(kVK_ANSI_W))
        let isGone = NSPredicate(format: "exists == false")
        wait(for: [expectation(for: isGone, evaluatedWith: settingsWindow)], timeout: 5)
        XCTAssertTrue(mainWindow.exists, "⌘W should close Settings only.")
    }

    private func pressCommand(withKeyCode keyCode: UInt16) {
        app.pressCommand(withKeyCode: keyCode)
    }

    private static func character(forKeyCode keyCode: UInt16) -> String {
        XCUIApplication.character(forKeyCode: keyCode)
    }

    private func choosePane(_ title: String) {
        let pane = settingsWindow.outlines.firstMatch.staticTexts[title]
        XCTAssertTrue(pane.waitForExistence(timeout: 5), "The sidebar should have \(title).")
        pane.click()

        let isTitled = NSPredicate(format: "title == %@", title)
        wait(for: [expectation(for: isTitled, evaluatedWith: settingsWindow)], timeout: 5)
    }

    private func choose(_ label: String, in identifier: String) {
        let popUp = settingsWindow.popUpButtons[identifier]
        XCTAssertTrue(popUp.waitForExistence(timeout: 5), "\(identifier) should be a pop-up menu.")
        popUp.click()
        popUp.menuItems[label].click()
        XCTAssertEqual(popUpValue(identifier), label)
    }

    private func popUpValue(_ identifier: String) -> String? {
        settingsWindow.popUpButtons[identifier].value as? String
    }

    private func isOn(_ toggle: XCUIElement) -> Bool {
        (toggle.value as? Int ?? Int(toggle.value as? String ?? "") ?? 0) == 1
    }

    private func keepScreenshot(of element: XCUIElement, named name: String) {
        let attachment = XCTAttachment(screenshot: element.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }
}
