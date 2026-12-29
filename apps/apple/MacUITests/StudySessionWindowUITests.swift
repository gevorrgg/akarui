import XCTest

/// A study session on the Mac covers the whole window: the pages' sidebar button and title leave
/// the toolbar while it runs, and the window keeps its close, minimise and zoom buttons.
@MainActor
final class StudySessionWindowUITests: XCTestCase {
    private var app: XCUIApplication!

    override func setUp() async throws {
        continueAfterFailure = false
        app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "session-\(UUID().uuidString)", "-ApplePersistenceIgnoreState", "YES"]
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30), "The main window should open.")
    }

    override func tearDown() async throws {
        app.terminate()
    }

    func testASessionTakesThePageControlsOutOfTheToolbar() {
        let window = app.windows.firstMatch
        let toolbar = window.toolbars.firstMatch
        let toggleName = toolbar.buttons["Hide Sidebar"].exists ? "Hide Sidebar" : "Show Sidebar"
        XCTAssertTrue(toolbar.buttons[toggleName].exists, "The pages should have a sidebar button.")
        XCTAssertTrue(toolbar.staticTexts["Learn"].exists, "The pages should have a title.")

        app.buttons["Start Learning"].click()
        XCTAssertTrue(window.buttons["End the session"].waitForExistence(timeout: 10), "A session should start.")

        let isGone = NSPredicate(format: "exists == false")
        wait(for: [expectation(for: isGone, evaluatedWith: toolbar.buttons[toggleName])], timeout: 5)
        XCTAssertFalse(toolbar.buttons["Show Sidebar"].exists || toolbar.buttons["Hide Sidebar"].exists)
        XCTAssertFalse(toolbar.staticTexts["Learn"].exists, "The page's title should leave with it.")
        XCTAssertTrue(window.buttons["_XCUI:CloseWindow"].exists, "The window should keep its close button.")
        let bookmark = window.buttons["Save"].firstMatch
        let flag = window.buttons["Mark as difficult"].firstMatch
        XCTAssertTrue(bookmark.waitForExistence(timeout: 8))
        XCTAssertTrue(flag.exists)
        XCTAssertGreaterThanOrEqual(bookmark.frame.minX - flag.frame.maxX, 7)
        keepScreenshot(of: window, named: "session")

        window.buttons["End the session"].click()
        XCTAssertTrue(toolbar.buttons[toggleName].waitForExistence(timeout: 5), "The sidebar button should come back.")
        XCTAssertTrue(toolbar.staticTexts["Learn"].exists, "The page's title should come back.")
    }

    func testAlreadyKnownOnExerciseSkipsThePadAndCompletesTheRow() {
        let window = app.windows.firstMatch
        clickButton("Start Learning")
        clickButton("Got it")
        XCTAssertTrue(window.descendants(matching: .any)["Writing pad"].firstMatch.waitForExistence(timeout: 8))
        clickButton("I know this already")
        for symbol in ["い", "う", "え", "お"] {
            XCTAssertTrue(window.buttons["Got it"].waitForExistence(timeout: 5))
            XCTAssertTrue(window.staticTexts[symbol].firstMatch.waitForExistence(timeout: 5))
            clickButton("I know this already")
        }
        XCTAssertTrue(window.staticTexts["Session Complete"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertFalse(window.buttons["I don't know"].exists)
        XCTAssertFalse(window.staticTexts["Nothing to ask"].exists)
        clickButton("Done")
    }

    /// A mark edit must leave both the SwiftUI pad and its engine-side stroke history alive.
    func testMarksPreserveGuidedDrawing() throws {
        let window = app.windows.firstMatch
        let pen = try StudyPen()
        clickButton("Start Learning")
        clickButton("Save")
        assertProgress(0)
        clickButton("Got it")
        let pad = window.descendants(matching: .any)["Writing pad"].firstMatch
        XCTAssertTrue(pad.waitForExistence(timeout: 8))
        let undo = window.buttons["Undo"].firstMatch
        XCTAssertTrue(undo.waitForExistence(timeout: 5))
        XCTAssertFalse(undo.isEnabled)
        let frame = pad.frame
        try pen.write("あ", on: pad, maximumStrokes: 1)
        XCTAssertTrue(undo.wait(for: \.isEnabled, toEqual: true, timeout: 5))

        let flag = window.buttons["Mark as difficult"].firstMatch
        let bookmark = window.buttons["Save"].firstMatch
        XCTAssertTrue(bookmark.isSelected)
        XCTAssertFalse(flag.isSelected)
        flag.click()
        XCTAssertTrue(flag.isSelected)
        XCTAssertTrue(bookmark.isSelected)
        XCTAssertTrue(undo.isEnabled)
        XCTAssertEqual(pad.frame, frame)
        assertProgress(1)
        keepScreenshot(of: window, named: "marks-guided")

        bookmark.click()
        XCTAssertFalse(bookmark.isSelected)
        XCTAssertTrue(flag.isSelected)
        XCTAssertTrue(undo.isEnabled)
        clickButton("Undo")
        XCTAssertTrue(undo.wait(for: \.isEnabled, toEqual: false, timeout: 5))
        XCTAssertTrue(flag.isSelected)
        flag.click()
        XCTAssertFalse(flag.isSelected)
        XCTAssertFalse(bookmark.isSelected)
        assertProgress(1)
        keepScreenshot(of: window, named: "marks-guided-cleared")
    }

    /// Switching from tracing to a clean attempt must not resize the sheet of paper.
    func testWritingPadKeepsItsSizeAcrossIntroductionSteps() {
        let window = app.windows.firstMatch
        clickButton("Start Learning")
        assertProgress(0)
        clickButton("Got it")
        let pad = window.descendants(matching: .any)["Writing pad"].firstMatch
        XCTAssertTrue(pad.waitForExistence(timeout: 5))
        assertProgress(1)
        let guidedSize = pad.frame.size
        XCTAssertEqual(guidedSize.width, guidedSize.height, accuracy: 1)
        keepScreenshot(of: window, named: "guided-a")
        clickButton("I don't know")
        assertProgress(2)
        clickButton("Continue")
        XCTAssertTrue(window.buttons["Check"].waitForExistence(timeout: 5))
        assertProgress(2)
        XCTAssertTrue(window.buttons["Hint"].isEnabled)
        XCTAssertEqual(pad.frame.width, guidedSize.width, accuracy: 1)
        XCTAssertEqual(pad.frame.height, guidedSize.height, accuracy: 1)
        keepScreenshot(of: window, named: "independent-a")
    }

    /// The first card, both writing steps, and the check each advance a single counter.
    func testHiraganaRowFromFirstCardToSummary() throws {
        let window = app.windows.firstMatch
        let sounds = [("あ", "a"), ("い", "i"), ("う", "u"), ("え", "e"), ("お", "o")]
        let pen = try StudyPen()
        XCTAssertFalse(window.buttons["Skip kana and study kanji"].exists)
        XCTAssertTrue(window.buttons["I already know hiragana"].waitForExistence(timeout: 5))
        clickButton("Start Learning")

        for (index, pair) in sounds.enumerated() {
            let (symbol, sound) = pair
            let completed = index * 4
            XCTAssertTrue(window.buttons["Got it"].waitForExistence(timeout: 5))
            XCTAssertTrue(window.staticTexts[symbol].firstMatch.waitForExistence(timeout: 5))
            assertProgress(completed)
            keepScreenshot(of: window, named: "card-\(sound)")
            clickButton("Got it")
            try write(symbol, sound: sound, using: pen, completed: completed)
            XCTAssertTrue(window.staticTexts["Which sound is this?"].waitForExistence(timeout: 5))
            assertProgress(completed + 3)
            XCTAssertTrue(window.staticTexts[symbol].firstMatch.exists)
            let alternatives = window.buttons.matching(NSPredicate(format: "label MATCHES %@", "[a-z]+"))
            XCTAssertEqual(alternatives.count, 4)
            keepScreenshot(of: window, named: "check-\(sound)")
            clickButton(sound)
            clickButton("Continue")
        }

        XCTAssertTrue(window.staticTexts["Match each kana with its sound."].waitForExistence(timeout: 5))
        assertProgress(sounds.count * 4)
        keepScreenshot(of: window, named: "match-row")
        assertEqualColumns(sounds, in: window)
        for (symbol, sound) in sounds {
            clickButton(symbol)
            clickButton(sound)
        }
        clickButton("Continue")
        XCTAssertTrue(window.buttons["I don't know"].waitForExistence(timeout: 5))
        assertProgress(sounds.count * 4 + 1)
        keepScreenshot(of: window, named: "regular-practice")

        // Any exercise can follow. Giving up here also exercises the normal retries.
        for _ in 0..<45 {
            let skip = window.buttons["I don't know"].firstMatch
            if !skip.waitForExistence(timeout: 1) {
                if window.buttons["Done"].waitForExistence(timeout: 2) { break }
                if window.buttons["Got it"].exists { clickButton("Got it"); continue }
            }
            XCTAssertTrue(skip.exists)
            skip.click()
            clickButton("Continue")
        }
        XCTAssertTrue(window.staticTexts["By kind of question"].waitForExistence(timeout: 5))
        keepScreenshot(of: window, named: "summary")
        clickButton("Done")
        clickButton("Words")
        XCTAssertTrue(window.staticTexts["New word"].firstMatch.waitForExistence(timeout: 5))
        keepScreenshot(of: window, named: "word-card")
        clickButton("Got it")
        XCTAssertTrue(window.buttons["I don't know"].waitForExistence(timeout: 5))
        keepScreenshot(of: window, named: "word-question")
    }

    private func assertProgress(_ completed: Int) {
        let counter = app.windows.firstMatch.staticTexts["Session progress"].firstMatch
        XCTAssertTrue(counter.waitForExistence(timeout: 5))
        let text = counter.value as? String ?? counter.label
        XCTAssertTrue(text.hasPrefix("\(completed) / "), text)
    }

    private func write(_ symbol: String, sound: String, using pen: StudyPen, completed: Int) throws {
        let window = app.windows.firstMatch
        let pad = window.descendants(matching: .any)["Writing pad"].firstMatch
        XCTAssertTrue(window.buttons["Hint"].waitForExistence(timeout: 5))
        assertProgress(completed + 1)
        XCTAssertTrue(pad.waitForExistence(timeout: 5))
        let guidedSize = pad.frame.size
        XCTAssertEqual(guidedSize.width, guidedSize.height, accuracy: 1)
        keepScreenshot(of: window, named: "guided-\(sound)")
        try pen.write(symbol, on: pad)
        keepScreenshot(of: window, named: "traced-\(sound)")
        if !window.buttons["Continue"].exists {
            // A straight drag cannot complete a curved model such as the last stroke of あ.
            clickButton("I don't know")
        }
        clickButton("Continue")
        XCTAssertTrue(window.buttons["Check"].waitForExistence(timeout: 5))
        assertProgress(completed + 2)
        XCTAssertTrue(window.buttons["Hint"].isEnabled)
        XCTAssertEqual(pad.frame.width, guidedSize.width, accuracy: 1)
        XCTAssertEqual(pad.frame.height, guidedSize.height, accuracy: 1)
        keepScreenshot(of: window, named: "blank-\(sound)")
        try pen.write(symbol, on: pad)
        keepScreenshot(of: window, named: "written-\(sound)")
        clickButton("Check")
        clickButton("Continue")
    }

    /// Compare frames by visual row, not by solution: the columns are shuffled separately.
    private func assertEqualColumns(_ sounds: [(String, String)], in window: XCUIElement) {
        let left = sounds.map { window.buttons[$0.0].frame }.sorted { $0.minY < $1.minY }
        let right = sounds.map { window.buttons[$0.1].frame }.sorted { $0.minY < $1.minY }
        for (character, sound) in zip(left, right) {
            XCTAssertGreaterThan(character.width, 100)
            XCTAssertEqual(character.width, sound.width, accuracy: 1)
            XCTAssertEqual(character.height, sound.height, accuracy: 1)
            XCTAssertEqual(character.minY, sound.minY, accuracy: 1)
            XCTAssertEqual(character.maxY, sound.maxY, accuracy: 1)
            XCTAssertEqual(sound.minX - character.maxX, 12, accuracy: 1)
        }
    }

    /// Start the same family twice. The second run should introduce its marked sounds, not
    /// replay its first three cards or silently switch to the other alphabet.
    func testStartCombinedKatakanaFromLessons() {
        let window = app.windows.firstMatch
        window.typeKey("2", modifierFlags: .command)
        clickButton("Katakana")
        let firstRow = window.links.matching(NSPredicate(format: "label BEGINSWITH %@", "A,")).firstMatch
        XCTAssertTrue(firstRow.waitForExistence(timeout: 5))
        XCTAssertTrue(firstRow.label.contains("0 of 5 learned"))
        keepScreenshot(of: window, named: "katakana-lessons")
        clickButton("Combined")
        let row = window.links.matching(NSPredicate(format: "label BEGINSWITH %@", "Kya + Gya,")).firstMatch
        XCTAssertTrue(row.waitForExistence(timeout: 5))
        XCTAssertTrue(row.label.contains("0 of 6 learned"))
        keepScreenshot(of: window, named: "combined-lessons")
        row.click()
        XCTAssertTrue(window.buttons["Start Lesson"].waitForExistence(timeout: 5))
        XCTAssertFalse(window.buttons["Add to Study"].exists)
        keepScreenshot(of: window, named: "kya-lesson")
        clickButton("Start Lesson")
        let sounds = [("キャ", "kya"), ("キュ", "kyu"), ("キョ", "kyo")]
        for (index, pair) in sounds.enumerated() {
            let (symbol, sound) = pair
            let completed = index * 4
            XCTAssertTrue(window.staticTexts[symbol].firstMatch.waitForExistence(timeout: 5))
            XCTAssertFalse(window.staticTexts["きゃ"].firstMatch.exists)
            assertProgress(completed)
            clickButton("Got it")
            for writingStep in 1...2 {
                XCTAssertTrue(window.descendants(matching: .any)["Writing pad"].firstMatch.waitForExistence(timeout: 5))
                assertProgress(completed + writingStep)
                if sound == "kya" {
                    keepScreenshot(of: window, named: writingStep == 1 ? "kya-guided" : "kya-blank")
                }
                clickButton("I don't know")
                clickButton("Continue")
            }
            XCTAssertTrue(window.buttons[sound].waitForExistence(timeout: 5))
            assertProgress(completed + 3)
            if sound == "kya" { keepScreenshot(of: window, named: "kya-check") }
            clickButton(sound)
            clickButton("Continue")
        }
        XCTAssertTrue(window.staticTexts["Match each kana with its sound."].waitForExistence(timeout: 5))
        assertEqualColumns(sounds, in: window)
        keepScreenshot(of: window, named: "katakana-mix")
        clickButton("End the session")
        clickButton("Continue Lesson")
        XCTAssertTrue(window.staticTexts["ギャ"].firstMatch.waitForExistence(timeout: 5))
        XCTAssertFalse(window.staticTexts["ぎゃ"].firstMatch.exists)
        keepScreenshot(of: window, named: "gya-card")
    }

    private func clickButton(_ label: String) {
        let button = app.windows.firstMatch.buttons[label].firstMatch
        XCTAssertTrue(button.waitForExistence(timeout: 5), "Missing button: \(label)")
        button.click()
    }

    private func keepScreenshot(of element: XCUIElement, named name: String) {
        let screenshot = element.screenshot()
        let attachment = XCTAttachment(screenshot: screenshot)
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
        if let folder = ProcessInfo.processInfo.environment["AKARUI_SHOTS"] {
            let file = URL(fileURLWithPath: folder).appendingPathComponent("\(name).png")
            try? screenshot.pngRepresentation.write(to: file)
        }
    }
}
