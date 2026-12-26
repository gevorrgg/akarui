import Carbon
import XCTest

/// Screenshots of the Mac app for the README, of a learner with 80 days of history. Runs only when
/// TEST_RUNNER_AKARUI_SAMPLE_BACKUP names a backup (`node tests/makeSampleBackup.ts <path>`); the
/// screenshots are written to the folder TEST_RUNNER_AKARUI_SHOTS names and kept with the results.
@MainActor
final class ReadmeScreenshotsUITests: XCTestCase {
    private var app: XCUIApplication!

    /// ⌘1 to ⌘6 open the pages in the order of the sidebar.
    private enum PageKey {
        static let learn = UInt16(kVK_ANSI_1)
        static let cards = UInt16(kVK_ANSI_2)
        static let lessons = UInt16(kVK_ANSI_3)
        static let reading = UInt16(kVK_ANSI_4)
        static let exercises = UInt16(kVK_ANSI_5)
        static let progress = UInt16(kVK_ANSI_6)
    }

    override func setUp() async throws {
        guard let backupPath = ProcessInfo.processInfo.environment["AKARUI_SAMPLE_BACKUP"] else {
            throw XCTSkip("Only for the README's screenshots: set TEST_RUNNER_AKARUI_SAMPLE_BACKUP.")
        }

        continueAfterFailure = true
        app = XCUIApplication()
        // In English, as the README is, whatever the language of this Mac. The flag without a value
        // comes last: AppKit reads "-name value" pairs, and would take the next one for its value.
        app.launchArguments = ["-AppleLanguages", "(en)", "-AppleLocale", "en_US", "-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = backupPath
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30), "The main window should open.")
    }

    override func tearDown() async throws {
        app?.terminate()
    }

    func testScreenshotsOfALearnerWithHistory() {
        let window = app.windows.firstMatch
        sleep(2)
        keepScreenshot(of: window, named: "mac-learn")

        openPage(PageKey.cards)
        keepScreenshot(of: window, named: "mac-cards")
        let water = firstButton(startingWith: "水,")
        if let water {
            water.click()
            sleep(3)
            keepScreenshot(of: window, named: "mac-character")
            app.typeKey(XCUIKeyboardKey.escape, modifierFlags: [])
            sleep(1)
        }

        openPage(PageKey.lessons)
        keepScreenshot(of: window, named: "mac-lessons")
        let firstLesson = app.staticTexts["The Elements"].firstMatch
        if firstLesson.waitForExistence(timeout: 5) {
            firstLesson.click()
            sleep(3)
            keepScreenshot(of: window, named: "mac-lesson")
        }

        openPage(PageKey.reading)
        if app.buttons["Find a Text"].waitForExistence(timeout: 20) {
            keepScreenshot(of: window, named: "mac-reading")
            app.buttons["Find a Text"].click()
            let read = app.buttons["Read"].firstMatch
            if read.waitForExistence(timeout: 20) {
                read.click()
                sleep(3)
                keepScreenshot(of: window, named: "mac-reader")
            }
        }

        openPage(PageKey.exercises)
        keepScreenshot(of: window, named: "mac-exercises")

        openPage(PageKey.progress)
        keepScreenshot(of: window, named: "mac-progress")

        keepScreenshotOfTheVoiceSetting()

        openPage(PageKey.learn)
        app.buttons["Start Learning"].click()
        for step in 0..<30 {
            sleep(2)
            keepScreenshot(of: window, named: "mac-session-\(step)")

            if app.buttons["Got it"].exists {
                app.buttons["Got it"].click()
            } else if let continueButton = firstButton(startingWith: "Continue") {
                continueButton.click()
            } else if app.buttons["I don't know"].exists {
                app.buttons["I don't know"].click()
            }
        }
    }

    /// The Settings window on its Sound pane, where the voice is chosen.
    private func keepScreenshotOfTheVoiceSetting() {
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_Comma))
        let settingsWindow = app.windows.matching(NSPredicate(format: "title IN %@", ["Appearance", "Sound", "Data"])).firstMatch
        guard settingsWindow.waitForExistence(timeout: 10) else {
            return
        }

        let soundPane = settingsWindow.outlines.firstMatch.staticTexts["Sound"]
        if soundPane.waitForExistence(timeout: 5) {
            soundPane.click()
            sleep(1)
        }

        let voice = settingsWindow.popUpButtons["setting.sound.voiceName"]
        if voice.waitForExistence(timeout: 5) {
            keepScreenshot(of: settingsWindow, named: "mac-settings-sound")
        }

        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_W))
        sleep(1)
    }

    private func openPage(_ keyCode: UInt16) {
        app.pressCommand(withKeyCode: keyCode)
        sleep(3)
    }

    private func firstButton(startingWith prefix: String) -> XCUIElement? {
        let match = app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", prefix)).firstMatch
        return match.exists ? match : nil
    }

    private func keepScreenshot(of element: XCUIElement, named name: String) {
        let screenshot = element.screenshot()
        let attachment = XCTAttachment(screenshot: screenshot)
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)

        if let folder = ProcessInfo.processInfo.environment["AKARUI_SHOTS"] {
            try? screenshot.pngRepresentation.write(to: URL(fileURLWithPath: folder).appendingPathComponent("\(name).png"))
        }
    }
}
