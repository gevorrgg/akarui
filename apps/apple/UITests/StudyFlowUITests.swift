import XCTest

extension XCUIApplication {
    /// The system search toolbar exposes a search field, not the legacy text
    /// field. Its prompt also changes when the iPad toolbar has room for it.
    @MainActor var wordSearchField: XCUIElement {
        if #available(iOS 26, *) { return searchFields.firstMatch }
        return textFields["Writing, reading or meaning"].firstMatch
    }
}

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
        // A scratch database does not reset the device's last browsed JLPT level.
        app.launchArguments = ["-AkaruiFreshProgress", "-decks.level", "5"]
        if name.contains("testShopping") {
            let size = name.contains("Amount") ? "32" : "24"
            app.launchArguments += ["-AkaruiOpenReadingText", "akarui:hiragana-011", "-reading.textSize", size]
        }
        if name.contains("testHiraganaReadingEdition") {
            app.launchArguments += ["-AkaruiOpenReadingText", "aozora:055356", "-AkaruiHiraganaOnly", "YES"]
        }
        if name.contains("testMarksDuringPracticeSurviveRelaunch") || name.contains("testCardsExamAndPersonalPractice")
            || name.contains("testMobileVoiceSelection") {
            app.launchArguments += ["-AkaruiTestProgress", UUID().uuidString]
        }
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 20), "The Learn page should open.")
    }

    private func openShopping() throws {
        openPage("Reading")
        let hint = app.staticTexts["Hold a word to translate a sentence."].firstMatch
        if !hint.waitForExistence(timeout: 12) {
            if app.staticTexts["This Text Cannot Be Opened"].firstMatch.exists || app.staticTexts["かいもの"].firstMatch.exists {
                throw XCTSkip("The updated offline pack is not bundled in this build.")
            }
            XCTFail("Shopping did not open.")
        }
    }

    /// Offsets distinguish the second ください from the one in the preceding request.
    func testShoppingWordAndPassage() throws {
        try openShopping()
        let words = app.descendants(matching: .any)
        let milk = words["reading.word.62"].firstMatch
        let request = words["reading.word.71"].firstMatch
        XCTAssertTrue(scrollTo(request))
        // The selection tray covers the last lines on compact phones. XCTest can
        // still report a covered word as hittable. Make room before the hold.
        if request.frame.maxY > app.frame.midY {
            let start = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.72))
            let end = app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.35))
            start.press(forDuration: 0.1, thenDragTo: end, withVelocity: .slow, thenHoldForDuration: 0.1)
        }
        XCTAssertEqual(milk.label, "ぎゅうにゅう")
        milk.press(forDuration: 0.7)
        let clear = app.buttons["Clear Selection"].firstMatch
        XCTAssertTrue(clear.waitForExistence(timeout: 5))
        XCTAssertTrue(app.staticTexts["And some milk too, please.”"].firstMatch.exists)
        XCTAssertFalse(app.staticTexts["gyuunyuu"].firstMatch.exists, "Releasing a hold must not open a word sheet.")
        XCTAssertTrue(scrollTo(request))
        request.tap()
        XCTAssertTrue(app.staticTexts["Some milk too, please."].firstMatch.waitForExistence(timeout: 5))
        keepScreenshot("shopping-phrase")
        clear.tap()
        XCTAssertTrue(clear.waitForNonExistence(timeout: 4))
        request.tap()
        XCTAssertTrue(app.staticTexts["kudasai"].firstMatch.waitForExistence(timeout: 5))
        XCTAssertTrue(app.staticTexts["please give me …"].firstMatch.exists)
        keepScreenshot("shopping-request")
    }

    func testShoppingAmountAtLargeSize() throws {
        try openShopping()
        let amount = app.descendants(matching: .any)["reading.word.85"].firstMatch
        XCTAssertTrue(scrollTo(amount))
        XCTAssertEqual(amount.label, "さんびゃくえん")
        XCTAssertTrue(app.frame.contains(amount.frame))
        // Press near 円's reading, not on the numeral at the beginning of the span.
        amount.coordinate(withNormalizedOffset: CGVector(dx: 0.92, dy: 0.8)).tap()
        XCTAssertTrue(app.staticTexts["sanbyaku en"].firstMatch.waitForExistence(timeout: 5))
        XCTAssertTrue(app.staticTexts["300 yen"].firstMatch.exists)
        keepScreenshot("shopping-amount")
    }

    /// An original katakana name and a kanji further down use the same source
    /// offsets after projection, with a hiragana label and no second ruby line.
    func testHiraganaReadingEdition() throws {
        openPage("Reading")
        let header = app.staticTexts["Hiragana Only · Original level: N4"].firstMatch
        if !header.waitForExistence(timeout: 12), app.staticTexts["This Text Cannot Be Opened"].firstMatch.exists {
            throw XCTSkip("This build does not bundle the optional hiragana edition.")
        }
        XCTAssertTrue(header.exists)
        let words = app.descendants(matching: .any)
        let name = words["reading.word.10"].firstMatch
        let moon = words["reading.word.48"].firstMatch
        XCTAssertTrue(scrollTo(name))
        XCTAssertEqual(name.label, "じょうふくいん")
        XCTAssertTrue(scrollTo(moon))
        XCTAssertEqual(moon.label, "つき")
        keepScreenshot("hiragana-edition")
        moon.press(forDuration: 0.7)
        let translated = app.staticTexts["When the moon came out, the wet bamboo leaves glistened."].firstMatch
        XCTAssertTrue(translated.waitForExistence(timeout: 5))
        keepScreenshot("hiragana-moon")
        let clear = app.buttons["Clear Selection"].firstMatch
        clear.tap()
        XCTAssertTrue(clear.waitForNonExistence(timeout: 4))
        moon.tap()
        XCTAssertTrue(app.staticTexts["tsuki"].firstMatch.waitForExistence(timeout: 5))
    }

    /// Use a named scratch profile so the second launch sees the same learner. Saving a
    /// word that has not been studied must allow practising it without marking its kanji.
    func testMarksDuringPracticeSurviveRelaunch() {
        openWords()
        searchWords(for: "utsukushii")
        let word = app.buttons["word.entry.美しい"].firstMatch
        XCTAssertTrue(word.waitForExistence(timeout: 15))
        word.tap()
        let save = app.buttons["Save"].firstMatch
        XCTAssertTrue(app.navigationBars["Word"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertTrue(save.waitForExistence(timeout: 8))
        save.tap()
        XCTAssertTrue(save.isSelected)
        keepScreenshot("marks-word-card")
        app.buttons["Practise Word"].firstMatch.tap()

        let gotIt = app.buttons["Got it"].firstMatch
        XCTAssertTrue(gotIt.waitForExistence(timeout: 8))
        let difficult = app.buttons["Mark as difficult"].firstMatch
        XCTAssertTrue(save.isSelected)
        XCTAssertFalse(difficult.isSelected)
        keepScreenshot("marks-introduction")
        let progress = app.staticTexts["Session progress"].firstMatch
        let original = progress.label
        gotIt.tap()
        let skip = app.buttons["I don't know"].firstMatch
        XCTAssertTrue(skip.waitForExistence(timeout: 8))
        let before = progress.label
        XCTAssertNotEqual(original, before)
        difficult.tap()
        XCTAssertTrue(difficult.isSelected)
        XCTAssertTrue(save.isSelected)
        XCTAssertEqual(progress.label, before)
        keepScreenshot("marks-question")
        skip.tap()
        let next = app.buttons["Continue"].firstMatch
        XCTAssertTrue(next.waitForExistence(timeout: 8))
        XCTAssertTrue(save.isSelected)
        XCTAssertTrue(difficult.isSelected)
        keepScreenshot("marks-feedback")
        next.tap()
        XCTAssertTrue(gotIt.waitForExistence(timeout: 8), "A missed introduction must return to its card.")
        XCTAssertTrue(difficult.isSelected)
        app.buttons["End the session"].firstMatch.tap()
        if app.buttons["Done"].firstMatch.waitForExistence(timeout: 2) { app.buttons["Done"].firstMatch.tap() }
        XCTAssertTrue(app.buttons["Practise Word"].firstMatch.waitForExistence(timeout: 8))
        goBack()
        let saved = app.buttons["Show Saved"].firstMatch
        XCTAssertTrue(saved.waitForExistence(timeout: 8))
        saved.tap()
        XCTAssertTrue(word.waitForExistence(timeout: 8))
        XCTAssertTrue(difficult.isSelected)
        XCTAssertTrue(save.isSelected)
        keepScreenshot("marks-saved-words")

        app.terminate()
        app.launch()
        XCTAssertTrue(app.buttons["Edit Quick Practice"].firstMatch.waitForExistence(timeout: 20))
        openWords()
        saved.tap()
        XCTAssertTrue(word.waitForExistence(timeout: 8))
        word.tap()
        XCTAssertTrue(app.buttons["Practise Word"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertTrue(difficult.isSelected)
        XCTAssertTrue(save.isSelected)
        keepScreenshot("marks-after-relaunch")
        difficult.tap()
        XCTAssertTrue(save.isSelected)
        XCTAssertFalse(difficult.isSelected)
        goBack()
        XCTAssertTrue(word.waitForExistence(timeout: 5))
        save.tap()
        XCTAssertTrue(word.waitForNonExistence(timeout: 8))
        XCTAssertFalse(app.buttons["Start Exam"].firstMatch.isEnabled)
    }

    private func openWords() {
        openPage("Cards")
        let saved = app.buttons["Show Saved"].firstMatch
        XCTAssertTrue(saved.waitForExistence(timeout: 10))
        XCTAssertFalse(app.buttons["Collections"].exists)
        let menu = app.buttons["Script"].firstMatch
        if menu.exists { menu.tap() }
        let words = app.buttons["Words"].firstMatch
        XCTAssertTrue(words.waitForExistence(timeout: 8))
        words.tap()
        XCTAssertTrue(app.scrollViews["cards.words"].firstMatch.waitForExistence(timeout: 12))
    }

    private func searchWords(for prefix: String) {
        let search = app.wordSearchField
        if search.exists && search.isHittable {
            search.tap()
        } else {
            app.buttons["Search"].firstMatch.tap()
        }
        XCTAssertTrue(search.waitForExistence(timeout: 8))
        search.typeText(prefix + "\n")
    }

    func testSavedWordFilterSearchAndNativeBack() {
        openWords()
        keepScreenshot("words")
        let saved = app.buttons["Show Saved"].firstMatch
        XCTAssertGreaterThanOrEqual(saved.frame.width, 44)
        saved.tap()
        XCTAssertTrue(saved.isSelected)
        XCTAssertTrue(app.staticTexts.matching(NSPredicate(format: "label CONTAINS 'No saved words'")).firstMatch.waitForExistence(timeout: 8))
        XCTAssertFalse(app.buttons["Start Exam"].firstMatch.isEnabled)
        keepScreenshot("empty-saved-words")
        saved.tap()
        // Exercise an okurigana word on the phone and a multi-kanji exam on iPad.
        let isTablet = UIDevice.current.userInterfaceIdiom == .pad
        let spelling = isTablet ? "美術館" : "美しい"
        let searchTerm = isTablet ? "bijutsukan" : "utsukushii"
        searchWords(for: searchTerm)
        let word = app.buttons["word.entry." + spelling].firstMatch
        XCTAssertTrue(word.waitForExistence(timeout: 10))
        let flag = app.buttons["Mark as difficult"].firstMatch
        let bookmark = app.buttons["Save"].firstMatch
        XCTAssertEqual(bookmark.frame.minX - flag.frame.maxX, 8, accuracy: 1)
        XCTAssertEqual(bookmark.frame.midY, flag.frame.midY, accuracy: 1)
        flag.tap()
        XCTAssertTrue(flag.isSelected)
        let initialPosition = word.frame
        word.press(forDuration: 0.8)
        XCTAssertFalse(app.buttons["Open Card"].exists)
        XCTAssertFalse(app.buttons["Practise Word"].exists)
        XCTAssertTrue(word.isHittable)
        XCTAssertTrue(flag.isSelected)
        XCTAssertEqual(initialPosition.midY, word.frame.midY, accuracy: 1)
        word.tap()
        XCTAssertTrue(app.buttons["Add to Lesson"].firstMatch.waitForExistence(timeout: 8))
        app.buttons["Save"].firstMatch.tap()
        keepScreenshot("word-details")
        if UIDevice.current.userInterfaceIdiom == .phone {
            let edge = app.coordinate(withNormalizedOffset: CGVector(dx: 0.002, dy: 0.4))
            edge.press(forDuration: 0.1, thenDragTo: app.coordinate(withNormalizedOffset: CGVector(dx: 0.88, dy: 0.4)))
        } else {
            goBack()
        }
        XCTAssertTrue(saved.waitForExistence(timeout: 8))
        saved.tap()
        XCTAssertTrue(word.waitForExistence(timeout: 8))
        XCTAssertTrue(saved.isSelected)
        XCTAssertFalse(app.buttons["Collections"].exists)
        let field = app.wordSearchField
        if !field.exists { app.buttons["Search"].firstMatch.tap() }
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        XCTAssertEqual(field.value as? String, searchTerm)
        keepScreenshot("saved-word-search")
        app.buttons["Start Exam"].firstMatch.tap()
        XCTAssertTrue(app.staticTexts["1 eligible word"].firstMatch.waitForExistence(timeout: 8))
        let mode = app.buttons["exam.mode"].firstMatch
        XCTAssertTrue(mode.waitForExistence(timeout: 6))
        mode.tap()
        let writing = app.buttons["Writing"].firstMatch
        XCTAssertTrue(writing.waitForExistence(timeout: 6))
        writing.tap()
        app.buttons["All"].firstMatch.tap()
        keepScreenshot("word-exam-setup")
        app.buttons["Confirm exam"].firstMatch.tap()
        let skip = app.buttons["I don't know"].firstMatch
        XCTAssertTrue(skip.waitForExistence(timeout: 8))
        XCTAssertFalse(app.buttons["Got it"].exists)
        XCTAssertTrue(app.staticTexts["Write the word from memory."].firstMatch.exists)
        XCTAssertFalse(app.buttons["Show the reading"].exists)
        XCTAssertFalse(app.buttons["Hint"].exists)
        keepScreenshot("word-exam-question")
        if isTablet { checkOnePartOfTheExamWord() }
        skip.tap()
        let next = app.buttons["Continue"].firstMatch
        XCTAssertTrue(next.waitForExistence(timeout: 8))
        next.tap()
        XCTAssertTrue(app.staticTexts["Exam Complete"].firstMatch.waitForExistence(timeout: 8))
        // The outgoing, answered pad must not try to open a drawing after
        // the exam has been archived, even while the transition is running.
        XCTAssertFalse(app.alerts.firstMatch.waitForExistence(timeout: 1))
        XCTAssertTrue(app.buttons["Retake Exam"].firstMatch.isHittable)
        keepScreenshot("word-exam-results")
    }

    /// Write just one rough stroke. Checking an individual kanji cannot tell the
    /// learner its correct spelling or even whether it was written correctly.
    private func checkOnePartOfTheExamWord() {
        let pad = app.descendants(matching: .any)["Writing pad"].firstMatch
        XCTAssertTrue(pad.waitForExistence(timeout: 8))
        let start = pad.coordinate(withNormalizedOffset: CGVector(dx: 0.24, dy: 0.3))
        start.press(forDuration: 0.1, thenDragTo: pad.coordinate(withNormalizedOffset: CGVector(dx: 0.8, dy: 0.3)))
        let check = app.buttons["Check"].firstMatch
        XCTAssertTrue(check.wait(for: \.isEnabled, toEqual: true, timeout: 6))
        check.tap()
        let submitted = app.descendants(matching: .any)["Character submitted"].firstMatch
        XCTAssertTrue(submitted.waitForExistence(timeout: 6))
        XCTAssertTrue(pad.waitForExistence(timeout: 6))
        XCTAssertFalse(app.staticTexts["美"].exists)
        XCTAssertFalse(app.buttons["Show the reading"].exists)
        XCTAssertFalse(app.buttons["Hint"].exists)
        keepScreenshot("word-exam-part")
    }

    /// The same surface handles a single tap and a diagonal drag. A drag must not
    /// activate the menu or start practice, and Cancel must leave Learn untouched.
    func testDragInTheQuickPracticeGrid() {
        app.buttons["Edit Quick Practice"].firstMatch.tap()
        let characters = app.buttons["Replace Characters"].firstMatch
        let listening = app.buttons["Replace Listening"].firstMatch
        XCTAssertTrue(characters.waitForExistence(timeout: 8))
        XCTAssertTrue(listening.isHittable)
        let destination = listening.frame
        characters.press(forDuration: 0.65, thenDragTo: listening)
        XCTAssertEqual(characters.frame.midX, destination.midX, accuracy: 2)
        XCTAssertEqual(characters.frame.midY, destination.midY, accuracy: 2)
        XCTAssertFalse(app.descendants(matching: .any)["Saved Characters"].firstMatch.exists)
        keepScreenshot("practice-reordered")
        app.buttons["Cancel"].firstMatch.tap()
        XCTAssertTrue(app.buttons["Edit Quick Practice"].firstMatch.waitForExistence(timeout: 5))
        XCTAssertLessThan(app.buttons["Characters"].firstMatch.frame.midX, app.buttons["Words"].firstMatch.frame.midX)
    }

    /// Back on the replacement list must leave the editor and its unsaved slots open.
    func testDismissingTheChooserReturnsToTheQuickPracticeDraft() throws {
        try XCTSkipUnless(UIDevice.current.userInterfaceIdiom == .phone)
        app.buttons["Edit Quick Practice"].firstMatch.tap()
        let replace = app.buttons["Replace Words"].firstMatch
        XCTAssertTrue(replace.waitForExistence(timeout: 8))
        replace.tap()
        let alternative = app.descendants(matching: .any)["Difficult Characters"].firstMatch
        XCTAssertTrue(alternative.waitForExistence(timeout: 5))
        XCTAssertFalse(app.textFields["Search exercises"].exists)
        XCTAssertFalse(app.staticTexts["Move to position"].exists)
        keepScreenshot("practice-choices")
        // A native menu, not a second sheet. Tapping outside cancels only the choice.
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.04, dy: 0.88)).tap()
        XCTAssertTrue(replace.waitForExistence(timeout: 5))
        XCTAssertTrue(app.buttons["Cancel"].firstMatch.isHittable)
        XCTAssertFalse(alternative.exists)
    }

    /// The scope comes from the visible shelf; a one-question exam must leave Learn untouched.
    func testCardsExamAndPersonalPractice() {
        let edit = app.buttons["Edit Quick Practice"].firstMatch
        XCTAssertTrue(edit.waitForExistence(timeout: 8))
        keepScreenshot("practice-home")
        edit.tap()
        let replace = app.buttons["Replace Words"].firstMatch
        XCTAssertTrue(replace.waitForExistence(timeout: 8))
        keepScreenshot("practice-editor")
        replace.tap()
        let alternative = app.descendants(matching: .any)["Difficult Characters"].firstMatch
        XCTAssertTrue(alternative.waitForExistence(timeout: 5))
        alternative.tap()
        app.buttons["Done"].firstMatch.tap()
        XCTAssertTrue(replace.waitForNonExistence(timeout: 8))
        XCTAssertFalse(app.buttons["Words"].exists)
        app.terminate()
        app.launch()
        XCTAssertTrue(app.buttons["Difficult Characters"].firstMatch.waitForExistence(timeout: 12))
        XCTAssertFalse(app.buttons["Words"].exists)
        openPage("Cards")
        let exam = app.buttons["Start Exam"].firstMatch
        XCTAssertTrue(exam.waitForExistence(timeout: 8))
        exam.tap()
        let custom = app.buttons["Custom"].firstMatch
        XCTAssertTrue(custom.waitForExistence(timeout: 8))
        keepScreenshot("exam-setup")
        custom.tap()
        let number = app.textFields["1–10,000 questions"].firstMatch
        XCTAssertTrue(number.waitForExistence(timeout: 5))
        number.tap()
        number.typeText("1")
        XCTAssertEqual(number.value as? String, "1")
        keepScreenshot("exam-custom")
        let start = app.buttons["Confirm exam"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 5))
        XCTAssertTrue(start.isEnabled)
        if start.isHittable {
            start.tap()
        } else {
            // A floating iPad sheet may be covered by the keyboard. The form also supports
            // submitting the count directly from the current input field.
            number.typeText("\n")
        }
        let skip = app.buttons["I don't know"].firstMatch
        XCTAssertTrue(skip.waitForExistence(timeout: 8))
        XCTAssertFalse(app.buttons["Got it"].exists)
        keepScreenshot("exam-question")
        skip.tap()
        let next = app.buttons["Continue"].firstMatch
        XCTAssertTrue(next.waitForExistence(timeout: 8))
        next.tap()
        XCTAssertTrue(app.staticTexts["Exam Complete"].firstMatch.waitForExistence(timeout: 8))
        keepScreenshot("exam-complete")
        app.buttons["Done"].firstMatch.tap()
        XCTAssertTrue(app.staticTexts["Last exam: 0%"].firstMatch.waitForExistence(timeout: 8))
        keepScreenshot("last-exam")
        openPage("Learn")
        XCTAssertTrue(app.buttons["Start Learning"].firstMatch.waitForExistence(timeout: 8))
    }

    /// Study tabs stay in the same order when the profile moves to the sidebar header.
    func testLibraryNavigationOrderAndSelection() throws {
        let pages = ["Learn", "Lessons", "Reading", "Cards"]
        let buttons = try pages.map { try XCTUnwrap(visibleItem($0)) }
        let positions = buttons.map(\.frame)
        if positions[0].maxY <= positions[1].minY {
            XCTAssertEqual(positions.map(\.midY), positions.map(\.midY).sorted())
        } else {
            XCTAssertLessThan(positions[0].midX, positions[1].midX)
            XCTAssertEqual(positions.map(\.midX), positions.map(\.midX).sorted())
        }
        for (page, action) in [("Lessons", "New Lesson"), ("Cards", "Start Exam"), ("Learn", "Start Learning")] {
            openPage(page)
            XCTAssertTrue(app.buttons[action].firstMatch.waitForExistence(timeout: 8))
            XCTAssertTrue(try XCTUnwrap(visibleItem(page)).isSelected, page)
            keepScreenshot("navigation-" + page.lowercased())
        }
    }

    /// The compact menu exposes the same shelves as the wider segments.
    private func chooseLessonCategory(_ name: String) {
        let menu = app.buttons["Script"].firstMatch
        if menu.exists { menu.tap() }
        let button = app.buttons[name].firstMatch
        XCTAssertTrue(button.waitForExistence(timeout: 6))
        button.tap()
    }

    func testTopicSurvivesTabletRotation() throws {
        try XCTSkipUnless(UIDevice.current.userInterfaceIdiom == .pad)
        let device = XCUIDevice.shared
        defer { device.orientation = .portrait }
        openPage("Lessons")
        chooseLessonCategory("Words")
        let heading = app.buttons["path.stage.101"].firstMatch
        XCTAssertTrue(heading.waitForExistence(timeout: 8))
        heading.tap()
        for orientation in [UIDeviceOrientation.landscapeLeft, .portrait] {
            device.orientation = orientation
            XCTAssertTrue(heading.waitForExistence(timeout: 6))
            XCTAssertEqual(heading.value as? String, "Collapsed")
            XCTAssertEqual(app.frame.width > app.frame.height, orientation.isLandscape)
            keepScreenshot(orientation.isLandscape ? "words-landscape" : "words-portrait", screen: true)
        }
    }

    func testMyPathAndTopics() {
        openPage("Lessons")
        let controls = app.descendants(matching: .any)
        let current = controls["lesson.kana-hiragana-a"].firstMatch
        XCTAssertTrue(current.waitForExistence(timeout: 10))
        XCTAssertTrue(current.label.contains("Current"))
        let heading = app.buttons["path.stage.11"].firstMatch
        XCTAssertTrue(heading.exists)
        keepScreenshot("path-new")
        heading.tap()
        XCTAssertTrue(current.waitForNonExistence(timeout: 5))
        keepScreenshot("path-folded")
        for (category, identifier) in [("Hiragana", "kana-hiragana-a"), ("Katakana", "kana-katakana-a"), ("Words", "topic-words-greetings")] {
            chooseLessonCategory(category)
            XCTAssertTrue(controls["lesson." + identifier].firstMatch.waitForExistence(timeout: 8))
        }
        XCTAssertTrue(app.buttons["path.stage.101"].firstMatch.exists)
        XCTAssertFalse(app.buttons["Topics"].exists)
        XCTAssertFalse(app.buttons["Readable"].exists)
        XCTAssertFalse(app.buttons["Your Course"].exists)
        keepScreenshot("path-topics")
        let lesson = controls["lesson.topic-words-greetings"].firstMatch
        let originalTop = lesson.frame.minY
        lesson.press(forDuration: 1.6)
        XCTAssertFalse(app.buttons["Start Lesson"].exists)
        XCTAssertTrue(lesson.isHittable)
        XCTAssertEqual(lesson.frame.minY, originalTop, accuracy: 1)
        lesson.tap()
        XCTAssertTrue(app.buttons["Start Lesson"].firstMatch.waitForExistence(timeout: 8))
        keepScreenshot("path-word-lesson")
        goBack()
        XCTAssertTrue(app.buttons["path.stage.101"].firstMatch.waitForExistence(timeout: 6))
        chooseLessonCategory("Kanji")
        let count = controls.matching(NSPredicate(format: "label BEGINSWITH 'Count 1 to 5'")).firstMatch
        XCTAssertTrue(count.waitForExistence(timeout: 8))
        keepScreenshot("path-kanji")
        chooseLessonCategory("My Path")
        XCTAssertTrue(heading.waitForExistence(timeout: 8))
        XCTAssertFalse(current.exists)
        heading.tap()
        XCTAssertTrue(current.waitForExistence(timeout: 8))
        openPage("Cards")
        XCTAssertTrue(app.buttons["Show Saved"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertFalse(app.buttons["My Path"].exists)
    }

    func testSingleCourseActionAndBalancedCardsHeader() {
        XCTAssertFalse(app.descendants(matching: .any)["learn.sessionType"].firstMatch.exists)
        XCTAssertFalse(app.staticTexts["Smart session"].exists)
        XCTAssertTrue(app.buttons["Start Learning"].firstMatch.isHittable)
        openPage("Cards")
        let start = app.buttons["Start Exam"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 8))
        let title = app.staticTexts["Cards"].firstMatch
        let search = app.buttons["Search"].firstMatch
        XCTAssertEqual(start.frame.midY, search.frame.midY, accuracy: 1)
        XCTAssertEqual(start.frame.height, search.frame.height, accuracy: 1)
        XCTAssertLessThan(start.frame.maxX, title.frame.minX)
        XCTAssertLessThan(title.frame.maxX, search.frame.minX)
        let middle = (start.frame.minX + search.frame.maxX) / 2
        XCTAssertEqual(title.frame.midX, middle, accuracy: 2)
        let kanji = app.buttons["Kanji"].firstMatch
        let script = kanji.exists ? kanji : app.buttons["Script"].firstMatch
        XCTAssertTrue(script.waitForExistence(timeout: 5))
        XCTAssertGreaterThanOrEqual(script.frame.height, 44)
        XCTAssertGreaterThanOrEqual(app.buttons["Show Saved"].firstMatch.frame.height, 44)
        keepScreenshot("cards-centered")
        search.tap()
        let field = app.textFields["Meaning, reading or kanji"].firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        XCTAssertEqual(title.frame.midX, middle, accuracy: 2)
        XCTAssertTrue(title.frame.maxX < field.frame.minX || title.frame.maxY < field.frame.minY)
        keepScreenshot("cards-expanded")
    }

    /// The extra lesson action must not take space from the title. On compact
    /// phones search uses the next line without hiding the lesson editor.
    func testLessonSearchKeepsTheSameCentre() {
        openPage("Lessons")
        let title = app.staticTexts["Lessons"].firstMatch
        let create = app.buttons["New Lesson"].firstMatch
        let search = app.buttons["Search"].firstMatch
        XCTAssertTrue(create.waitForExistence(timeout: 8))
        XCTAssertTrue(search.waitForExistence(timeout: 5))
        if UIDevice.current.userInterfaceIdiom == .phone {
            XCTAssertGreaterThanOrEqual(app.buttons["Script"].firstMatch.frame.height, 44)
        }
        let course = app.buttons["lessons.overall"].firstMatch
        XCTAssertTrue(course.waitForExistence(timeout: 8))
        let progress = course.label
        XCTAssertTrue(progress.contains(" 0%"))
        XCTAssertLessThan(course.frame.maxX, title.frame.minX)
        let centre = title.frame.midX
        if UIDevice.current.userInterfaceIdiom == .phone {
            XCTAssertEqual(centre, app.frame.midX, accuracy: 2)
        }
        XCTAssertLessThan(title.frame.maxX, search.frame.minX)
        XCTAssertLessThan(search.frame.maxX, create.frame.minX)
        let original = create.frame
        search.tap()
        let field = app.textFields["Search lessons"].firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 6))
        XCTAssertEqual(centre, title.frame.midX, accuracy: 2)
        XCTAssertEqual(create.frame.midX, original.midX, accuracy: 2)
        XCTAssertTrue(field.frame.minX > title.frame.maxX || field.frame.minY > title.frame.maxY)
        field.typeText("ka")
        XCTAssertTrue(app.descendants(matching: .any).matching(
            NSPredicate(format: "label BEGINSWITH %@", "Ka + Ga,")
        ).firstMatch.waitForExistence(timeout: 8))
        XCTAssertEqual(course.label, progress)
        XCTAssertLessThan(course.frame.maxX, title.frame.minX)
        keepScreenshot("lesson-search")
    }

    func testConfirmingEachAlphabetAdvancesTheCourse() {
        XCTAssertFalse(app.buttons["Skip kana and study kanji"].exists)
        XCTAssertFalse(app.buttons["Kanji"].exists)
        let startFrame = app.buttons["Start Learning"].firstMatch.frame
        XCTAssertGreaterThanOrEqual(startFrame.height, 48)
        XCTAssertTrue(app.frame.contains(startFrame))
        if UIDevice.current.userInterfaceIdiom == .phone && app.frame.height > app.frame.width {
            XCTAssertEqual(startFrame.width, min(app.frame.width, 554) - 32, accuracy: 2)
        }
        keepScreenshot("first-start")
        for script in ["hiragana", "katakana"] {
            let known = app.buttons["I already know \(script)"]
            XCTAssertTrue(known.waitForExistence(timeout: 5))
            known.tap()
            app.buttons["Mark as known"].firstMatch.tap()
            XCTAssertTrue(known.waitForNonExistence(timeout: 5))
        }
        openPage("Lessons")
        let course = app.buttons["lessons.overall"].firstMatch
        XCTAssertTrue(course.waitForExistence(timeout: 8))
        let progress = course.label
        XCTAssertFalse(progress.contains(" 0%"))
        let levels = app.descendants(matching: .any)
        let numbers = levels["path.topic.lesson-5-1"].firstMatch
        XCTAssertTrue(numbers.waitForExistence(timeout: 8))
        XCTAssertFalse(app.buttons["path.topic.lesson-5-1"].exists)
        let firstNumbers = levels["lesson.lesson-5-1"].firstMatch
        XCTAssertTrue(firstNumbers.isHittable)
        XCTAssertTrue(firstNumbers.label.contains("Current"))
        XCTAssertLessThan(numbers.frame.midY, firstNumbers.frame.minY)
        XCTAssertTrue(levels["lesson.lesson-5-2"].firstMatch.exists)
        keepScreenshot("known-path")
        chooseLessonCategory("Hiragana")
        XCTAssertTrue(app.buttons["path.stage.6"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertEqual(course.label, progress)
        keepScreenshot("known-hiragana")
        course.tap()
        XCTAssertTrue(app.staticTexts["lessons.overall.title"].firstMatch.waitForExistence(timeout: 5))
        keepScreenshot("overall-explanation")
        app.coordinate(withNormalizedOffset: CGVector(dx: 0.82, dy: 0.8)).tap()
        openPage("Learn")
        let resume = app.buttons["Continue Learning"].firstMatch
        XCTAssertTrue(resume.waitForExistence(timeout: 8))
        // Both states use the same full-width action in the lesson column.
        XCTAssertEqual(resume.frame.height, startFrame.height, accuracy: 1)
        XCTAssertEqual(resume.frame.width, startFrame.width, accuracy: 1)
        XCTAssertEqual(resume.frame.midX, startFrame.midX, accuracy: 1)
        keepScreenshot("continue-learning")
        resume.tap()
        XCTAssertTrue(app.staticTexts["一"].firstMatch.waitForExistence(timeout: 10))
    }

    func testAWholeSessionFromTheFirstCardToTheSummary() throws {
        keepScreenshot("learn")
        app.buttons["Start Learning"].tap()

        var seenKinds: Set<String> = []

        for _ in 0..<120 {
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
        XCTAssertTrue(app.buttons["Continue Learning"].waitForExistence(timeout: 5), "Done should go back to the Learn page.")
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
        if app.buttons["Script"].firstMatch.exists { app.buttons["Script"].firstMatch.tap() }
        app.buttons["Kanji"].firstMatch.tap()
        XCTAssertTrue(app.buttons["日, not studied yet"].firstMatch.waitForExistence(timeout: 10))
        keepScreenshot("cards")

        app.buttons["日, not studied yet"].firstMatch.tap()
        XCTAssertTrue(app.buttons["Study it now"].waitForExistence(timeout: 10), "A card should open its character.")
        keepScreenshot("character")
        closeCharacter()

        app.buttons["Search"].firstMatch.tap()
        let search = app.textFields["Meaning, reading or kanji"].firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 5))
        search.typeText("water\n")
        XCTAssertTrue(app.buttons["水, not studied yet"].waitForExistence(timeout: 10), "Searching by meaning should find 水.")

        openPage("Lessons")
        chooseLessonCategory("Kanji")
        let lesson = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", "Count 1 to 5")).firstMatch
        XCTAssertTrue(lesson.waitForExistence(timeout: 10), "Lessons should list the lessons of N5.")
        keepScreenshot("decks")
        lesson.tap()
        XCTAssertTrue(app.navigationBars["Count 1 to 5"].waitForExistence(timeout: 10), "A lesson should open as a page.")
        keepScreenshot("deck")
        goBack()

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
        goBack()

        openPage("Exercises")
        XCTAssertTrue(app.buttons["Start Smart session"].waitForExistence(timeout: 10), "Exercises should list the sessions to start.")
        XCTAssertTrue(app.buttons["Exercise Settings"].exists, "Exercises should have its gear.")
        keepScreenshot("exercises")

        goBack()
        XCTAssertTrue(app.buttons["profile.edit"].firstMatch.waitForExistence(timeout: 8))
        keepScreenshot("profile-data")

        openPage("Settings")
        XCTAssertTrue(app.staticTexts["Theme"].waitForExistence(timeout: 10))
        keepScreenshot("settings")
    }

    /// Screenshots for the README, of a learner with 80 days of history. Runs only when
    /// TEST_RUNNER_AKARUI_SAMPLE_BACKUP names a backup (`node tests/makeSampleBackup.ts <path>`) and
    /// TEST_RUNNER_AKARUI_SHOTS a folder to write the screenshots to.
    func testScreenshotsOfALearnerWithHistory() throws {
        guard let backupPath = ProcessInfo.processInfo.environment["AKARUI_SAMPLE_BACKUP"] else {
            throw XCTSkip("Only for the README's screenshots: set TEST_RUNNER_AKARUI_SAMPLE_BACKUP.")
        }

        app.terminate()
        app.launchArguments = ["-AkaruiFreshProgress", "-decks.level", "5"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = backupPath
        app.launch()
        XCTAssertTrue(app.buttons["Continue Learning"].waitForExistence(timeout: 30))
        sleep(2)
        keepScreenshot("learn")

        openPage("Lessons")
        chooseLessonCategory("Kanji")
        let firstLesson = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", "Count 1 to 5")).firstMatch
        XCTAssertTrue(firstLesson.waitForExistence(timeout: 10))
        sleep(1)
        keepScreenshot("lessons")

        openPage("Cards")
        sleep(3)
        keepScreenshot("cards")
        let water = button(startingWith: "水,")
        if water.waitForExistence(timeout: 5) {
            water.tap()
            sleep(2)
            keepScreenshot("character")
            closeCharacter()
        }

        openPage("Reading")
        XCTAssertTrue(app.staticTexts["Quick Reading"].waitForExistence(timeout: 20))
        app.buttons["Find a Text"].tap()
        let read = app.buttons["Read"].firstMatch
        if read.waitForExistence(timeout: 20) {
            read.tap()
            if app.buttons["Text Options"].waitForExistence(timeout: 30) {
                sleep(2)
                keepScreenshot("reader")
                goBack()
            }
        }

        openPage("Profile")
        sleep(2)
        keepScreenshot("profile")

        openPage("Settings")
        let voice = app.descendants(matching: .any)["setting.sound.voiceName"].firstMatch
        if scrollTo(voice) {
            voice.tap()
            sleep(1)
            keepScreenshot("settings-voice")
            let male = app.buttons["Natural, male"].firstMatch
            (male.exists ? male : app.buttons["Best on this device"].firstMatch).tap()
        }

        // Scrolled down, the tab bar is folded away; a new launch starts on Learn.
        app.terminate()
        app.launch()
        XCTAssertTrue(app.buttons["Continue Learning"].waitForExistence(timeout: 30))
        app.buttons["Continue Learning"].tap()
        var questionCount = 0
        for _ in 0..<40 where questionCount < 3 {
            if app.buttons["Got it"].exists {
                keepScreenshot("introduction")
                app.buttons["Got it"].tap()
            } else if let continueButton = firstButton(startingWith: "Continue") {
                continueButton.tap()
            } else if app.buttons["I don't know"].exists {
                questionCount += 1
                sleep(1)
                keepScreenshot("question-\(questionCount)")
                app.buttons["I don't know"].tap()
            }

            _ = app.buttons.firstMatch.waitForExistence(timeout: 2)
        }
    }

    /// The real settings menu follows the installed pack. A named scratch profile
    /// checks that selecting a recording survives a new process on iPhone and iPad.
    func testMobileVoiceSelection() {
        openPage("Settings")
        XCTAssertTrue(app.staticTexts["Theme"].waitForExistence(timeout: 10))
        let voice = app.descendants(matching: .any)["setting.sound.voiceName"].firstMatch
        XCTAssertTrue(scrollTo(voice))
        let expectsPack = ProcessInfo.processInfo.environment["AKARUI_EXPECT_VOICES"] == "1"
        if !expectsPack && !button(startingWith: "Voice").exists {
            XCTAssertTrue(app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'No Japanese voice yet'")).firstMatch.exists)
            return
        }
        voice.tap()
        let female = app.buttons["Natural, female"].firstMatch
        let male = app.buttons["Natural, male"].firstMatch
        if !expectsPack && app.buttons["Best on this device"].firstMatch.exists {
            XCTAssertFalse(female.exists)
            XCTAssertFalse(male.exists)
            keepScreenshot("device-voices")
            return
        }
        XCTAssertTrue(female.waitForExistence(timeout: 5))
        XCTAssertTrue(male.isHittable)
        keepScreenshot("settings-voice")
        male.tap()
        assertVoiceSelection("Natural, male")
        app.terminate()
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 20))
        openPage("Settings")
        XCTAssertTrue(scrollTo(voice))
        assertVoiceSelection("Natural, male")
        voice.tap()
        female.tap()
        assertVoiceSelection("Natural, female")
    }

    private func assertVoiceSelection(_ name: String) {
        let choice = app.buttons.matching(NSPredicate(
            format: "identifier == 'setting.sound.voiceName' AND (value CONTAINS %@ OR label CONTAINS %@)", name, name
        )).firstMatch
        XCTAssertTrue(choice.waitForExistence(timeout: 5), "Expected selected voice: \(name)")
    }

    /// Native iPad tab and sidebar presentations must share one stack and never present
    /// two Profile rows. The system control is not present in the compact tab bar.
    func testIPadSidebarKeepsTheActiveProfileDestination() throws {
        try XCTSkipUnless(UIDevice.current.userInterfaceIdiom == .pad, "Requires an iPad.")
        let header = app.buttons["sidebar.profile"].firstMatch
        // A wide iPad can relaunch with the sidebar already visible. The button to
        // minimize it is a different native control from the one in the top bar.
        XCUIDevice.shared.orientation = .landscapeLeft
        defer { XCUIDevice.shared.orientation = .portrait }
        if !header.wait(for: \.isHittable, toEqual: true, timeout: 3) {
            assertIPadTopTabs()
            let show = app.buttons["ToggleSideBar"].firstMatch
            XCTAssertTrue(show.wait(for: \.isHittable, toEqual: true, timeout: 5))
            show.tap()
        }
        XCTAssertTrue(header.wait(for: \.isHittable, toEqual: true, timeout: 6))
        let noDuplicate = app.cells["Profile"].firstMatch.waitForNonExistence(timeout: 5)
        keepScreenshot("profile-ipad-sidebar", screen: true)
        XCTAssertTrue(noDuplicate, "Only the profile header should be visible.")
        header.tap()
        let gear = app.buttons["profile.settings"].firstMatch
        XCTAssertTrue(gear.waitForExistence(timeout: 8))
        gear.tap()
        let theme = app.buttons["setting.appearance.colorMode"].firstMatch
        XCTAssertTrue(theme.waitForExistence(timeout: 5))
        if header.exists && header.isHittable {
            let minimize = app.buttons["ToggleSidebar"].firstMatch
            XCTAssertTrue(minimize.wait(for: \.isHittable, toEqual: true, timeout: 5))
            minimize.tap()
        }
        XCTAssertTrue(theme.wait(for: \.isHittable, toEqual: true, timeout: 5))
        assertIPadTopTabs(selected: "Profile")
        keepScreenshot("profile-ipad-settings", screen: true)
        goBack()
        XCTAssertTrue(gear.waitForExistence(timeout: 5))
        keepScreenshot("profile-ipad-tabs", screen: true)
    }

    private func assertIPadTopTabs(selected: String? = nil) {
        let labels = ["Learn", "Lessons", "Reading", "Cards", "Profile"]
        // The native back button in Settings also has the label "Profile".
        let buttons = labels.map { label in
            app.buttons.matching(NSPredicate(format: "label == %@ AND identifier != 'BackButton'", label)).firstMatch
        }
        for button in buttons { XCTAssertTrue(button.wait(for: \.isHittable, toEqual: true, timeout: 5)) }
        if let selected {
            // The tab's identifier can change with its symbol or sidebar customization.
            XCTAssertEqual(buttons.filter { $0.isSelected }.map { $0.label }, [selected])
        }
        let positions = buttons.map { $0.frame.midX }
        XCTAssertEqual(positions, positions.sorted())
        XCTAssertEqual(Set(positions).count, labels.count)
    }

    func testProfileRemembersFoldedLevelsAcrossTabs() {
        openPage("Profile")
        let levels = app.buttons["profile.levels"].firstMatch
        XCTAssertTrue(scrollTo(levels))
        XCTAssertEqual(levels.value as? String, "Expanded")
        levels.tap()
        XCTAssertTrue(app.staticTexts["Everyday words"].firstMatch.waitForNonExistence(timeout: 3))
        // A minimised iPhone bar only exposes its selected tab. Tap it to
        // restore the other destinations, without relying on a scroll distance.
        let learn = app.tabBars.buttons["Learn"].firstMatch
        let profile = app.tabBars.buttons["Profile"].firstMatch
        if !learn.exists, profile.exists, profile.isHittable {
            profile.tap()
        }
        if !learn.exists, !app.buttons["Learn"].exists {
            // Some OS versions expose the compact bar as a single control.
            let bar = app.tabBars.firstMatch
            if bar.exists && bar.isHittable { bar.tap() }
            for _ in 0..<3 where !learn.exists && !app.buttons["Learn"].exists {
                app.swipeDown(velocity: .fast)
            }
        }
        openPage("Learn")
        openPage("Profile")
        XCTAssertTrue(scrollTo(levels))
        XCTAssertEqual(levels.value as? String, "Collapsed")
        levels.tap()
        XCTAssertTrue(app.staticTexts["Everyday words"].firstMatch.waitForExistence(timeout: 3))
    }

    /// The Profile tab owns both destinations; neither gear may open the other's settings.
    func testProfileEditorAndNestedNavigation() {
        openPage("Profile")
        let edit = app.buttons["profile.edit"].firstMatch
        let settings = app.buttons["profile.settings"].firstMatch
        XCTAssertTrue(edit.waitForExistence(timeout: 8))
        XCTAssertTrue(settings.isHittable)
        XCTAssertFalse(app.staticTexts["Exam history"].exists)
        keepScreenshot("profile")
        edit.tap()
        let input = app.textFields["profile.name"].firstMatch
        XCTAssertTrue(input.waitForExistence(timeout: 5))
        let original = input.value as? String
        XCTAssertFalse((original ?? "").isEmpty)
        keepScreenshot("profile-editor")
        app.buttons["profile.suggest"].firstMatch.tap()
        XCTAssertTrue(input.wait(for: \.isEnabled, toEqual: true, timeout: 6))
        XCTAssertNotEqual(input.value as? String, original)
        app.buttons["Cancel"].firstMatch.tap()
        XCTAssertTrue(input.waitForNonExistence(timeout: 6))
        edit.tap()
        XCTAssertTrue(input.waitForExistence(timeout: 5))
        XCTAssertEqual(input.value as? String, original)
        app.buttons["profile.suggest"].firstMatch.tap()
        let save = app.buttons["Save"].firstMatch
        XCTAssertTrue(save.wait(for: \.isEnabled, toEqual: true, timeout: 6))
        let changed = input.value as? String
        save.tap()
        XCTAssertTrue(input.waitForNonExistence(timeout: 6))
        XCTAssertEqual(edit.value as? String, changed)
        settings.tap()
        XCTAssertTrue(app.staticTexts["Theme"].firstMatch.waitForExistence(timeout: 6))
        XCTAssertFalse(app.buttons["Export a Backup"].exists)
        keepScreenshot("general-settings")
        goBack()
        let practice = app.descendants(matching: .any)["profile.exercises"].firstMatch
        XCTAssertTrue(scrollTo(practice))
        XCTAssertTrue(app.buttons["Export a Backup"].exists)
        XCTAssertTrue(app.buttons["Restore from a Backup"].exists)
        keepScreenshot("profile-data")
        practice.tap()
        XCTAssertTrue(app.buttons["Start Smart session"].waitForExistence(timeout: 8))
        keepScreenshot("profile-exercises")
        openExerciseSettings()
        keepScreenshot("profile-exercise-settings")
        goBack()
        XCTAssertTrue(app.buttons["Exercise Settings"].waitForExistence(timeout: 6))
        goBack()
        XCTAssertTrue(practice.wait(for: \.isHittable, toEqual: true, timeout: 5))
    }

    /// The app's settings hold how it looks and sounds. Profile holds data; what shapes learning
    /// is with the exercises, and nothing is in both places.
    func testSettingsAndExercisesEachHoldTheirOwnSettings() {
        openPage("Settings")
        XCTAssertTrue(app.staticTexts["Theme"].waitForExistence(timeout: 10))
        XCTAssertFalse(app.staticTexts["Kanji levels"].exists, "Learning settings belong to Exercises.")
        XCTAssertFalse(app.staticTexts["Strictness"].exists)

        openPage("Exercises")
        openExerciseSettings()
        let recall = app.sliders["Recall from memory"].firstMatch
        XCTAssertTrue(recall.waitForExistence(timeout: 5))
        // XCTest drags approximately; the end stop is unambiguous even on a narrow phone.
        recall.adjust(toNormalizedSliderPosition: 1)
        XCTAssertTrue(app.staticTexts["100%"].firstMatch.waitForExistence(timeout: 5))
        XCTAssertTrue(app.staticTexts["Recommended: 50%"].firstMatch.waitForExistence(timeout: 5))
        keepScreenshot("recommended-recall")
        XCTAssertTrue(scrollTo(app.staticTexts["Kanji levels"]), "Exercise Settings should show the settings for all sessions.")
        keepScreenshot("exercises-all-sessions")
        XCTAssertFalse(app.staticTexts["Theme"].exists, "Application settings belong to Settings.")
    }

    /// A change to the session type is saved by the engine and still there after leaving the page.
    func testAChangedSessionTypeStaysChanged() {
        openPage("Exercises")
        openExerciseSettings()
        let difficulty = button(startingWith: "Difficulty")
        XCTAssertTrue(difficulty.waitForExistence(timeout: 10))
        XCTAssertEqual(difficulty.label, "Difficulty, Adapts to you")

        difficulty.tap()
        app.buttons["Hard"].firstMatch.tap()
        XCTAssertTrue(app.buttons["Difficulty, Hard"].waitForExistence(timeout: 5), "The menu should show the new difficulty.")

        openPage("Learn")
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 10))
        openPage("Exercises")
        openExerciseSettings()

        XCTAssertTrue(app.buttons["Difficulty, Hard"].waitForExistence(timeout: 10), "The difficulty should still be Hard after leaving the page.")
        keepScreenshot("exercises-changed")
    }

    /// Exercise Settings is one page; its characters and its exercises each open their own page. An
    /// exercise's options are behind a button beside it, and a change there shows under its name.
    func testEachPartOfExerciseSettingsOpensItsOwnPage() {
        openPage("Exercises")
        openExerciseSettings()
        keepScreenshot("exercise-settings")

        button(startingWith: "Characters").tap()
        XCTAssertTrue(app.navigationBars["Characters"].waitForExistence(timeout: 5))
        keepScreenshot("characters")
        goBack()

        let exercises = app.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Exercises' AND label CONTAINS ' on'")).firstMatch
        XCTAssertTrue(scrollTo(exercises), "Exercise Settings should open the list of exercises.")
        exercises.tap()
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

    /// As on the Mac: a kind of exercise lists its exercises, a tap starts one, and a liked one is in
    /// Favorites on the first page.
    func testALikedExerciseAppearsInFavorites() {
        openPage("Exercises")
        let writing = button(startingWith: "Writing")
        XCTAssertTrue(scrollTo(writing), "The library should list Writing.")
        writing.tap()

        let like = app.buttons["Like Guided strokes"].firstMatch
        XCTAssertTrue(like.waitForExistence(timeout: 10))
        like.tap()
        keepScreenshot("exercise-category")
        goBack()

        XCTAssertTrue(scrollTo(app.staticTexts["Favorites"]), "A liked exercise should bring Favorites.")
        keepScreenshot("exercises-favorites")

        // Back to as it was, for the other tests.
        app.buttons["Like Guided strokes"].firstMatch.tap()
    }

    /// A writing exercise started from Exercises shows its writing pad once the new characters have
    /// been introduced (the pad was missing when its drawing was never asked for).
    func testAWritingExerciseShowsItsPad() {
        openPage("Exercises")
        let writing = button(startingWith: "Writing")
        XCTAssertTrue(scrollTo(writing), "The library should list Writing.")
        writing.tap()

        let start = app.buttons["Start Guided strokes"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 10))
        start.tap()

        let gotIt = app.buttons["Got it"].firstMatch
        XCTAssertTrue(gotIt.waitForExistence(timeout: 5))
        gotIt.tap()

        let pad = app.descendants(matching: .any)["Writing pad"].firstMatch
        XCTAssertTrue(pad.waitForExistence(timeout: 10), "The writing pad should be shown.")
        keepScreenshot("writing-pad")
    }

    /// Holding a card shows it and letting go hides it, as on the Mac: nothing opens, and the app goes
    /// on running (the system's context menu preview, used before, could stop it).
    func testHoldingACardPeeksWithoutOpeningIt() {
        openPage("Cards")
        let tile = app.buttons["あ, not studied yet"].firstMatch
        XCTAssertTrue(tile.waitForExistence(timeout: 10))

        tile.press(forDuration: 1.2)
        sleep(1)

        XCTAssertEqual(app.state, .runningForeground, "Holding a card should not stop the app.")
        XCTAssertFalse(app.buttons["Study it now"].exists, "Holding a card should not open it.")
        XCTAssertTrue(tile.isHittable, "The card should be gone once the finger is lifted.")

        tile.tap()
        XCTAssertTrue(app.buttons["Study it now"].waitForExistence(timeout: 10), "A tap should still open it.")
        closeCharacter()
    }

    // Helpers

    private var isShowingSummary: Bool {
        app.staticTexts["New"].exists && app.buttons["Done"].exists
    }

    /// Nested destinations are reached through Profile using the visible controls.
    private func openPage(_ title: String) {
        if title == "Settings" || title == "Exercises" {
            openPage("Profile")
            if title == "Exercises", app.buttons["Exercise Settings"].exists || app.sliders["Recall from memory"].exists {
                return
            }
            if app.navigationBars["Settings"].exists || app.navigationBars["Exercises"].exists { goBack() }
            let control = app.descendants(matching: .any)[title == "Settings" ? "profile.settings" : "profile.exercises"].firstMatch
            XCTAssertTrue(control.waitForExistence(timeout: 8))
            if title == "Settings" {
                for _ in 0..<8 where !control.isHittable { app.swipeDown() }
            } else {
                XCTAssertTrue(scrollTo(control))
            }
            control.tap()
            return
        }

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

        // A sidebar left open shows every page.
        if let item = visibleItem(title) {
            item.tap()
            return
        }

        // On iPad (and the open iPhone Duo) a page the floating tab bar has no room for is in the sidebar.
        let sidebar = app.buttons["ToggleSideBar"].firstMatch
        if sidebar.exists && sidebar.isHittable {
            sidebar.tap()
            if let item = visibleItem(title) {
                item.tap()
                return
            }
            sidebar.tap()
        }

        XCTFail("No primary destination for \(title)")
    }

    /// A button or a sidebar row with this name that can be tapped now, if there is one.
    private func visibleItem(_ title: String) -> XCUIElement? {
        app.descendants(matching: .any)
            .matching(NSPredicate(format: "label == %@", title))
            .allElementsBoundByIndex
            .first { [.button, .cell].contains($0.elementType) && $0.isHittable }
    }

    /// Back to the page before. iOS 27 keeps the back button out of the navigation bar's elements.
    private func goBack() {
        let back = app.buttons["BackButton"].firstMatch
        XCTAssertTrue(back.waitForExistence(timeout: 5) || app.navigationBars.buttons.firstMatch.exists, "There should be a way back.")
        (back.exists ? back : app.navigationBars.buttons.firstMatch).tap()
    }

    /// Exercise Settings, opened with the gear beside the title of Exercises.
    private func openExerciseSettings() {
        // Still open from before: a page keeps where the learner was.
        if app.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Start Learning uses'")).firstMatch.waitForExistence(timeout: 3) {
            return
        }

        let gear = app.buttons["Exercise Settings"].firstMatch
        XCTAssertTrue(gear.waitForExistence(timeout: 10))
        gear.tap()
        XCTAssertTrue(button(startingWith: "Start Learning uses").waitForExistence(timeout: 10), "Exercise Settings should open.")
    }

    /// Scrolls the page until the element is on the screen (the rows of a long list are made as they
    /// come into view), and says whether it is.
    @discardableResult
    private func scrollTo(_ element: XCUIElement) -> Bool {
        for _ in 0..<12 {
            // A tab bar along the bottom covers the last rows; one at the side (iPad, the open Duo) does not.
            let bar = app.tabBars.firstMatch
            let isAlongTheBottom = bar.exists && bar.frame.minY > app.frame.midY
            let bottom = isAlongTheBottom ? bar.frame.minY - 4 : app.frame.maxY

            if element.exists && element.isHittable && element.frame.maxY < bottom {
                return true
            }
            // A drag rather than swipeUp(), which the iPhone Duo simulator does not scroll with.
            app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.75))
                .press(forDuration: 0.1, thenDragTo: app.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.35)))
        }

        return element.exists && element.isHittable
    }

    private func closeCharacter() {
        let close = app.buttons["Close"].firstMatch
        let done = app.buttons["Done"].firstMatch

        if app.buttons["BackButton"].firstMatch.exists {
            goBack()
        } else if close.exists {
            close.tap()
        } else if done.exists {
            done.tap()
        } else {
            app.swipeDown()
        }

        XCTAssertTrue(app.buttons["Start Exam"].firstMatch.waitForExistence(timeout: 5))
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
    private func keepScreenshot(_ name: String, screen: Bool = false) {
        // During rotation an application-only capture can crop the landscape window
        // to its former portrait frame. Record the entire isolated simulator instead.
        let screenshot = screen || UIDevice.current.userInterfaceIdiom == .pad ? XCUIScreen.main.screenshot() : app.screenshot()
        let attachment = XCTAttachment(screenshot: screenshot)
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)

        if let folder = ProcessInfo.processInfo.environment["AKARUI_SHOTS"] {
            try? screenshot.pngRepresentation.write(to: URL(fileURLWithPath: folder).appendingPathComponent("\(name).png"))
        }
    }
}
