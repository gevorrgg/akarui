import XCTest

/// Start each test with its own database and reuse only that database on relaunch.
@MainActor
final class BeginnerCourseUITests: XCTestCase {
    private let app = XCUIApplication()

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiTestProgress", "beginner-\(UUID().uuidString)"]
        launch()
    }

    override func tearDown() async throws {
        app.terminate()
    }

    private func launch() {
        app.launch()
        XCTAssertTrue(app.staticTexts["Quick Practice"].firstMatch.waitForExistence(timeout: 30))
    }

    func testFirstStartIsIndependentOfBrowsingOtherScripts() {
        let window = app.windows.firstMatch
        XCTAssertFalse(app.buttons["Kanji"].exists)
        XCTAssertFalse(app.buttons["Katakana"].exists)
        XCTAssertFalse(app.buttons["Skip kana and study kanji"].exists)
        capture("beginner-route")
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Katakana"].waitForExistence(timeout: 5))
        window.buttons["Katakana"].click()
        window.typeKey("1", modifierFlags: .command)
        XCTAssertTrue(app.buttons["I already know hiragana"].waitForExistence(timeout: 5))
        app.buttons["Start Learning"].click()
        XCTAssertTrue(app.staticTexts["あ"].firstMatch.waitForExistence(timeout: 5))
        app.buttons["End the session"].click()
        XCTAssertTrue(app.buttons["I already know hiragana"].waitForExistence(timeout: 5))
        app.terminate()
        launch()
        XCTAssertTrue(app.buttons["I already know hiragana"].exists)
    }

    func testPersonalisedPracticeReopensAndResets() {
        app.buttons["Edit Quick Practice"].click()
        let replace = app.buttons["Replace Words"].firstMatch
        XCTAssertTrue(replace.waitForExistence(timeout: 5))
        capture("edit-pins")
        replace.click()
        app.buttons["Difficult Characters"].firstMatch.click()
        app.buttons["Done"].firstMatch.click()
        XCTAssertTrue(app.buttons["Difficult Characters"].firstMatch.waitForExistence(timeout: 5))
        app.terminate()
        launch()
        XCTAssertFalse(app.buttons["Words"].exists)
        XCTAssertTrue(app.buttons["Difficult Characters"].exists)
        capture("custom-dashboard")
        app.buttons["Edit Quick Practice"].click()
        let reset = app.buttons["Restore Defaults"].firstMatch
        XCTAssertTrue(reset.waitForExistence(timeout: 5))
        reset.click()
        app.buttons["Done"].firstMatch.click()
        XCTAssertTrue(app.buttons["Words"].firstMatch.waitForExistence(timeout: 5))
        app.buttons["Handwriting"].firstMatch.click()
        XCTAssertTrue(app.buttons["Got it"].firstMatch.waitForExistence(timeout: 5))
    }

    func testCardsExamStartsWithoutIntroductionAndSavesTheResult() {
        app.windows.firstMatch.typeKey("4", modifierFlags: .command)
        let start = app.buttons["Start Exam"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 5))
        start.click()
        let sheet = app.sheets.firstMatch
        XCTAssertTrue(sheet.buttons["Confirm exam"].waitForExistence(timeout: 5))
        capture("exam-setup")
        let custom = sheet.radioButtons["Custom"].firstMatch
        XCTAssertTrue(custom.waitForExistence(timeout: 5))
        custom.click()
        let number = sheet.textFields.firstMatch
        XCTAssertTrue(number.waitForExistence(timeout: 5))
        number.click()
        number.typeText("2")
        XCTAssertEqual(number.value as? String, "2")
        sheet.buttons["Confirm exam"].click()
        for _ in 0..<2 {
            let skip = app.buttons["I don't know"].firstMatch
            XCTAssertTrue(skip.waitForExistence(timeout: 5))
            XCTAssertFalse(app.buttons["Got it"].exists)
            capture("exam-question")
            skip.click()
            let next = app.buttons["Continue"].firstMatch
            XCTAssertTrue(next.waitForExistence(timeout: 5))
            next.click()
        }
        XCTAssertTrue(app.staticTexts["Exam Complete"].waitForExistence(timeout: 5))
        XCTAssertTrue(app.buttons["Practice Mistakes"].exists)
        XCTAssertTrue(app.buttons["Retake Exam"].exists)
        capture("exam-complete")
        app.buttons["Done"].firstMatch.click()
        XCTAssertTrue(app.staticTexts["Last exam: 0%"].waitForExistence(timeout: 5))
        capture("cards-last-exam")
        app.terminate()
        launch()

        app.windows.firstMatch.typeKey("5", modifierFlags: .command)
        XCTAssertTrue(app.buttons["profile.edit"].firstMatch.waitForExistence(timeout: 10))
        XCTAssertFalse(app.staticTexts["Exam history"].exists)
        app.windows.firstMatch.typeKey("4", modifierFlags: .command)
        XCTAssertTrue(app.staticTexts["Last exam: 0%"].firstMatch.waitForExistence(timeout: 8))
        capture("cards-last-exam-after-restart")
    }

    /// An optional, isolated fixture with repeated ぬ/め mistakes and all kana except は.
    func testCompareAndReadingFromScratchHistory() throws {
        guard let path = ProcessInfo.processInfo.environment["AKARUI_COMPARE_BACKUP"] else {
            throw XCTSkip("Needs the comparison fixture and the offline reading pack.")
        }
        app.terminate()
        app.launchArguments = ["-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = path
        app.launch()
        let window = app.windows.firstMatch
        let learn = window.buttons["Continue Learning"]
        XCTAssertTrue(learn.waitForExistence(timeout: 20))
        capture("learn-history")
        app.openPracticeFromProfile()
        let difficult = window.buttons.matching(NSPredicate(format: "label CONTAINS[c] 'Difficult cards'")).firstMatch
        XCTAssertTrue(difficult.waitForExistence(timeout: 8))
        difficult.click()
        let practise = window.buttons["Practise Pair"].firstMatch
        XCTAssertTrue(practise.waitForExistence(timeout: 8))
        capture("compare")
        window.buttons["Compare strokes"].firstMatch.click()
        XCTAssertTrue(window.buttons.matching(identifier: "Stroke order").element(boundBy: 1).waitForExistence(timeout: 5))
        capture("compare-strokes")
        practise.click()
        XCTAssertTrue(window.buttons["I don't know"].waitForExistence(timeout: 5))
        capture("compare-question")
        window.buttons["End the session"].firstMatch.click()
        window.typeKey("1", modifierFlags: .command)
        XCTAssertTrue(learn.waitForExistence(timeout: 8))
        learn.click()
        XCTAssertTrue(window.staticTexts["は"].firstMatch.waitForExistence(timeout: 8))
        window.buttons["Got it"].firstMatch.click()
        for _ in 0..<2 {
            let skip = window.buttons["I don't know"].firstMatch
            XCTAssertTrue(skip.waitForExistence(timeout: 5))
            skip.click()
            let next = window.buttons["Continue"].firstMatch
            XCTAssertTrue(next.waitForExistence(timeout: 5))
            next.click()
        }
        XCTAssertTrue(window.buttons["ha"].firstMatch.waitForExistence(timeout: 5))
        window.buttons["ha"].firstMatch.click()
        let next = window.buttons["Continue"].firstMatch
        XCTAssertTrue(next.waitForExistence(timeout: 5))
        next.click()
        let skip = window.buttons["I don't know"].firstMatch
        XCTAssertTrue(skip.waitForExistence(timeout: 5))
        skip.click()
        XCTAssertTrue(next.waitForExistence(timeout: 5))
        next.click()
        if skip.waitForExistence(timeout: 3) {
            window.buttons["End the session"].firstMatch.click()
        }
        capture("after-ha")
        let read = window.buttons["Read now"].firstMatch
        XCTAssertTrue(read.waitForExistence(timeout: 12))
        capture("reading-suggestion")
        read.click()
        XCTAssertTrue(window.sheets.firstMatch.waitForExistence(timeout: 5))
        capture("reading-now")
    }

    func testKnownAlphabetsAdvanceTheCourse() {
        for (script, nextSymbol) in [("hiragana", "ア"), ("katakana", "一")] {
            let known = app.buttons["I already know \(script)"]
            XCTAssertTrue(known.waitForExistence(timeout: 5))
            known.click()
            let confirm = app.buttons["Mark as known"].firstMatch
            XCTAssertTrue(confirm.waitForExistence(timeout: 5))
            confirm.click()
            XCTAssertTrue(app.staticTexts[nextSymbol].firstMatch.waitForExistence(timeout: 5))
            capture("after-\(script)")
            app.terminate()
            launch()
            XCTAssertTrue(app.staticTexts[nextSymbol].firstMatch.exists)
        }
        XCTAssertFalse(app.buttons["I already know katakana"].exists)
    }

    func testRecommendationStaysWhenRecallChanges() {
        openExerciseSettings()
        let slider = app.sliders["Recall from memory"].firstMatch
        let start = slider.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5))
        let end = slider.coordinate(withNormalizedOffset: CGVector(dx: 0.8, dy: 0.5))
        start.press(forDuration: 0.15, thenDragTo: end)
        let changed = app.staticTexts["80%"].firstMatch
        XCTAssertTrue(changed.waitForExistence(timeout: 5))
        XCTAssertTrue(app.staticTexts["Recommended: 50%"].exists)
        capture("recommended-recall")
        app.terminate()
        launch()
        openExerciseSettings()
        XCTAssertTrue(changed.waitForExistence(timeout: 5))
        app.buttons["Reset to 50%"].firstMatch.click()
        XCTAssertTrue(changed.waitForNonExistence(timeout: 5))
    }

    private func openExerciseSettings() {
        app.openPracticeFromProfile()
        let gear = app.buttons["Exercise Settings"].firstMatch
        XCTAssertTrue(gear.waitForExistence(timeout: 10))
        gear.click()
        XCTAssertTrue(app.staticTexts["Recommended: 50%"].waitForExistence(timeout: 5))
    }

    private func capture(_ name: String) {
        let capture = XCTAttachment(screenshot: app.windows.firstMatch.screenshot())
        capture.name = name
        capture.lifetime = .keepAlways
        add(capture)
    }
}
