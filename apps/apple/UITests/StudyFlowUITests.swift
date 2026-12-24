import XCTest

/// The learner's main paths through the iPhone and iPad app, driven as a learner would: start from
/// nothing, study a whole session, end one early, and open every page. Screenshots of each kind of
/// screen are kept with the results, to look at every layout on every device the tests run on.
/// XCUIApplication belongs to the main actor, so the tests run there.
@MainActor
final class StudyFlowUITests: XCTestCase {
    private var app: XCUIApplication!

    override func setUp() async throws {
        continueAfterFailure = false
        app = XCUIApplication()
        app.launchArguments = ["-AkaruiFreshProgress"]
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 20), "The Learn page should open.")
    }

    func testAWholeSessionFromTheFirstCardToTheSummary() throws {
        keepScreenshot("learn")
        app.buttons["Start Learning"].tap()

        var seenKinds: Set<String> = []

        for _ in 0..<80 {
            if app.buttons["Done"].exists && app.staticTexts["By kind of question"].exists || isShowingSummary {
                break
            }

            if app.buttons["Got it"].exists {
                keepScreenshotOnce("introduction", seen: &seenKinds)
                app.buttons["Got it"].tap()
            } else if let continueButton = firstButton(startingWith: "Continue") {
                keepScreenshotOnce("feedback", seen: &seenKinds)
                continueButton.tap()
            } else if app.buttons["I don't know"].exists {
                keepScreenshotOnce("question", seen: &seenKinds)
                app.buttons["I don't know"].tap()
            }

            _ = app.buttons.firstMatch.waitForExistence(timeout: 2)
        }

        XCTAssertTrue(isShowingSummary, "A session should end with its summary.")
        keepScreenshot("summary")

        app.buttons["Done"].firstMatch.tap()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 5), "Done should go back to the Learn page.")
        XCTAssertFalse(app.staticTexts["0 answers"].exists)
    }

    func testEndingASessionEarlyReturnsToLearn() {
        app.buttons["Start Learning"].tap()
        XCTAssertTrue(app.buttons["Got it"].waitForExistence(timeout: 10))

        app.buttons["End the session"].tap()

        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 5))
    }

    func testEveryPageOpens() {
        openPage("Cards")
        let search = app.searchFields["Meaning, reading or kanji"]
        XCTAssertTrue(search.waitForExistence(timeout: 10))
        keepScreenshot("cards")

        app.buttons["日, not studied yet"].firstMatch.tap()
        XCTAssertTrue(app.buttons["Study it now"].waitForExistence(timeout: 10), "A card should open its character.")
        keepScreenshot("character")
        closeCharacter()

        search.tap()
        search.typeText("water\n")
        XCTAssertTrue(app.buttons["水, not studied yet"].waitForExistence(timeout: 10), "Searching by meaning should find 水.")

        openPage("Decks")
        XCTAssertTrue(app.staticTexts["Nature"].waitForExistence(timeout: 10), "Decks should list the decks of N5.")
        keepScreenshot("decks")
        app.staticTexts["Nature"].firstMatch.tap()
        XCTAssertTrue(app.navigationBars["Nature"].waitForExistence(timeout: 10), "A deck should open as a page.")
        keepScreenshot("deck")
        app.navigationBars.buttons.firstMatch.tap()

        openPage("Reading")
        XCTAssertTrue(app.staticTexts["Quick Reading"].waitForExistence(timeout: 20), "Reading should open the library.")
        keepScreenshot("reading")
        app.buttons["Find a Text"].tap()
        let read = app.buttons["Read"].firstMatch
        XCTAssertTrue(read.waitForExistence(timeout: 20), "Find a Text should choose a text.")
        keepScreenshot("quick-reading")
        read.tap()
        XCTAssertTrue(app.buttons["Text Options"].waitForExistence(timeout: 20), "The text should open in the reader.")
        keepScreenshot("reader")
        let word = app.buttons.matching(NSPredicate(format: "label CONTAINS ','")).element(boundBy: 2)
        if word.exists {
            word.tap()
            sleep(2)
            keepScreenshot("reader-word")
            app.swipeDown(velocity: .fast)
        }
        app.buttons["Text Options"].tap()
        sleep(1)
        keepScreenshot("reader-options")
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.9)).tap()
        app.navigationBars.buttons.firstMatch.tap()

        openPage("Exercises")
        XCTAssertTrue(app.staticTexts["Smart session"].waitForExistence(timeout: 10), "Exercises should list the session types.")
        XCTAssertTrue(app.staticTexts["Study"].exists, "Exercises should list the settings of every session.")
        keepScreenshot("exercises")

        openPage("Progress")
        keepScreenshot("progress")

        openPage("Settings")
        XCTAssertTrue(app.staticTexts["Light or dark"].waitForExistence(timeout: 10))
        keepScreenshot("settings")
    }

    /// The app's settings hold how it looks and sounds and the learner's data; what shapes learning
    /// is with the exercises, and nothing is in both places.
    func testSettingsAndExercisesEachHoldTheirOwnSettings() {
        openPage("Settings")
        XCTAssertTrue(app.staticTexts["Light or dark"].waitForExistence(timeout: 10))
        XCTAssertFalse(app.staticTexts["Kanji levels"].exists, "Learning settings belong to Exercises.")
        XCTAssertFalse(app.staticTexts["Strictness"].exists)

        openPage("Exercises")
        let study = app.collectionViews.staticTexts["Study"].firstMatch
        XCTAssertTrue(study.waitForExistence(timeout: 10))
        // On a phone it may sit under the tab bar until the list is scrolled.
        if !study.isHittable || study.frame.maxY > app.tabBars.firstMatch.frame.minY - 8 {
            app.swipeUp()
        }
        study.tap()
        XCTAssertTrue(app.staticTexts["Kanji levels"].waitForExistence(timeout: 10), "Exercises should show the settings for all sessions.")
        keepScreenshot("exercises-all-sessions")
        XCTAssertFalse(app.staticTexts["Light or dark"].exists, "Application settings belong to Settings.")
    }

    /// A change to the session type is saved by the engine and still there after leaving the page.
    func testAChangedSessionTypeStaysChanged() {
        openPage("Exercises")
        openSmartSession()
        let difficulty = button(startingWith: "Difficulty")
        XCTAssertTrue(difficulty.waitForExistence(timeout: 10))
        XCTAssertEqual(difficulty.label, "Difficulty, Adapts to you")

        difficulty.tap()
        app.buttons["Hard"].firstMatch.tap()
        XCTAssertTrue(app.buttons["Difficulty, Hard"].waitForExistence(timeout: 5), "The menu should show the new difficulty.")

        openPage("Learn")
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 10))
        openPage("Exercises")
        openSmartSession()

        XCTAssertTrue(app.buttons["Difficulty, Hard"].waitForExistence(timeout: 10), "The difficulty should still be Hard after leaving the page.")
        keepScreenshot("exercises-changed")
    }

    /// A session type is one short page; its mix, characters and exercises each open their own page.
    /// An exercise's options are behind a button beside it, and a change there shows under its name.
    func testEachPartOfASessionTypeOpensItsOwnPage() {
        openPage("Exercises")
        openSmartSession()
        XCTAssertTrue(app.buttons["sessionType.mix"].waitForExistence(timeout: 10))
        keepScreenshot("session-type")

        app.buttons["sessionType.mix"].tap()
        XCTAssertTrue(app.navigationBars["Mix"].waitForExistence(timeout: 5))
        keepScreenshot("mix")
        app.navigationBars.buttons.firstMatch.tap()

        app.buttons["sessionType.characters"].tap()
        XCTAssertTrue(app.navigationBars["Characters"].waitForExistence(timeout: 5))
        keepScreenshot("characters")
        app.navigationBars.buttons.firstMatch.tap()

        app.buttons["sessionType.exercises"].tap()
        let options = button(startingWith: "Options: ")
        XCTAssertTrue(options.waitForExistence(timeout: 5), "Each exercise in use should have its options.")
        keepScreenshot("exercises")
        options.tap()

        let frequency = button(startingWith: "How often")
        XCTAssertTrue(frequency.waitForExistence(timeout: 5))
        keepScreenshot("exercise-options")
        frequency.tap()
        app.buttons["Often"].firstMatch.tap()
        XCTAssertTrue(app.buttons["How often, Often"].waitForExistence(timeout: 5))

        // Away from the popover, the row says what changed.
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.05)).tap()
        let changed = app.staticTexts.matching(NSPredicate(format: "label CONTAINS 'Often'")).firstMatch
        XCTAssertTrue(changed.waitForExistence(timeout: 5), "“Often” should show under the exercise.")
        keepScreenshot("exercise-changed")
    }

    // Helpers

    private var isShowingSummary: Bool {
        app.staticTexts["New"].exists && app.buttons["Done"].exists
    }

    /// A tab, or a page in the sidebar. On a narrow screen Progress and Settings are not tabs: they
    /// are buttons in Learn's bar (Settings opens as a sheet, closed before the next page).
    private func openPage(_ title: String) {
        let close = app.buttons["Close"].firstMatch
        if close.exists && close.isHittable {
            close.tap()
        }

        let tabButton = app.tabBars.buttons[title].firstMatch
        let anyButton = app.buttons[title].firstMatch
        if tabButton.exists || anyButton.exists && anyButton.isHittable {
            (tabButton.exists ? tabButton : anyButton).tap()
            return
        }

        app.tabBars.buttons["Learn"].firstMatch.tap()
        let barButton = app.navigationBars.buttons[title].firstMatch
        XCTAssertTrue(barButton.waitForExistence(timeout: 5), "\(title) should be in Learn's bar on a narrow screen.")
        barButton.tap()
    }

    /// The session type Start Learning uses: shown beside the list on iPad, opened from it on iPhone.
    private func openSmartSession() {
        // Still open from before: a page keeps where the learner was.
        if app.buttons["sessionType.mix"].waitForExistence(timeout: 3) {
            return
        }

        // The row in the list, not Learn's session type menu, which has the same name.
        let row = app.collectionViews.staticTexts["Smart session"].firstMatch
        XCTAssertTrue(row.waitForExistence(timeout: 10))
        row.tap()

        XCTAssertTrue(app.buttons["sessionType.mix"].waitForExistence(timeout: 10), "The session type should open.")
    }

    private func closeCharacter() {
        let close = app.buttons["Close"].firstMatch
        let done = app.buttons["Done"].firstMatch

        if close.exists {
            close.tap()
        } else if done.exists {
            done.tap()
        } else {
            app.swipeDown()
        }

        XCTAssertTrue(app.searchFields.firstMatch.waitForExistence(timeout: 5))
    }

    private func button(startingWith prefix: String) -> XCUIElement {
        app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", prefix)).firstMatch
    }

    private func firstButton(startingWith prefix: String) -> XCUIElement? {
        let match = app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", prefix)).firstMatch
        return match.exists ? match : nil
    }

    private func keepScreenshotOnce(_ name: String, seen: inout Set<String>) {
        if seen.insert(name).inserted {
            keepScreenshot(name)
        }
    }

    /// Kept with the results; with TEST_RUNNER_AKARUI_SHOTS set to a folder, also written there.
    private func keepScreenshot(_ name: String) {
        let screenshot = app.screenshot()
        let attachment = XCTAttachment(screenshot: screenshot)
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)

        if let folder = ProcessInfo.processInfo.environment["AKARUI_SHOTS"] {
            try? screenshot.pngRepresentation.write(to: URL(fileURLWithPath: folder).appendingPathComponent("\(name).png"))
        }
    }
}
