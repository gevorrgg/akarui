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
        // A scratch database does not reset the device's last browsed JLPT level.
        app.launchArguments = ["-AkaruiFreshProgress", "-decks.level", "5"]
        if name.contains("testMarksDuringPracticeSurviveRelaunch") {
            app.launchArguments += ["-AkaruiTestProgress", UUID().uuidString]
        }
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 20), "The Learn page should open.")
    }

    /// Use a named scratch profile so the second launch sees the same learner. Saving a
    /// word that has not been studied must allow practising it without marking its kanji.
    func testMarksDuringPracticeSurviveRelaunch() {
        openWordCollections()
        app.buttons["All"].firstMatch.tap()
        let search = app.searchFields.firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 10))
        search.tap()
        search.typeText("utsukushii\n")
        let word = app.buttons["collection.entry.美しい"].firstMatch
        XCTAssertTrue(word.waitForExistence(timeout: 15))
        word.tap()
        let save = app.buttons["Save"].firstMatch
        XCTAssertTrue(app.navigationBars["Word"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertTrue(save.waitForExistence(timeout: 8))
        save.tap()
        XCTAssertTrue(save.isSelected)
        keepScreenshot("marks-word-card")
        // Both sheets have a Close button. Only the foremost toolbar is hittable.
        let close = app.buttons["word.close"].firstMatch
        if close.exists && close.isHittable {
            close.tap()
        } else {
            app.navigationBars["Word"].firstMatch.swipeDown()
        }
        XCTAssertTrue(app.navigationBars["Word"].firstMatch.waitForNonExistence(timeout: 5))
        app.buttons["Saved"].firstMatch.tap()
        let practice = app.buttons["collection.practice"].firstMatch
        XCTAssertTrue(practice.waitForExistence(timeout: 8))
        practice.tap()

        let gotIt = app.buttons["Got it"].firstMatch
        XCTAssertTrue(gotIt.waitForExistence(timeout: 8))
        let difficult = app.buttons["Mark as difficult"].firstMatch
        XCTAssertTrue(save.isSelected)
        XCTAssertFalse(difficult.isSelected)
        keepScreenshot("marks-introduction")
        gotIt.tap()

        // A single word has no multiple-choice distractors: restore the spelling.
        let first = app.buttons["美"].firstMatch
        XCTAssertTrue(first.waitForExistence(timeout: 8))
        first.tap()
        let progress = app.staticTexts["Session progress"].firstMatch
        XCTAssertTrue(progress.waitForExistence(timeout: 5))
        let before = progress.label
        difficult.tap()
        XCTAssertTrue(difficult.isSelected)
        XCTAssertTrue(save.isSelected)
        XCTAssertEqual(progress.label, before)
        XCTAssertTrue(app.buttons["Check"].firstMatch.isEnabled, "Flagging discarded a placed tile.")
        keepScreenshot("marks-question")
        app.buttons["し"].firstMatch.tap()
        app.buttons["い"].firstMatch.tap()
        app.buttons["Check"].firstMatch.tap()
        let next = app.buttons["Continue"].firstMatch
        XCTAssertTrue(next.waitForExistence(timeout: 8))
        XCTAssertTrue(save.isSelected)
        XCTAssertTrue(difficult.isSelected)
        keepScreenshot("marks-feedback")
        next.tap()
        let done = app.buttons["Done"].firstMatch
        XCTAssertTrue(done.waitForExistence(timeout: 8))
        done.tap()
        XCTAssertTrue(app.buttons["Collections"].firstMatch.waitForExistence(timeout: 8))
        app.buttons["Collections"].firstMatch.tap()
        XCTAssertTrue(app.buttons["Words"].firstMatch.waitForExistence(timeout: 8))
        app.buttons["Words"].firstMatch.tap()
        XCTAssertTrue(word.waitForExistence(timeout: 8))
        XCTAssertTrue(difficult.isSelected)
        XCTAssertTrue(save.isSelected)
        keepScreenshot("marks-saved-words")

        app.terminate()
        app.launch()
        XCTAssertTrue(app.buttons["Edit Quick Practice"].firstMatch.waitForExistence(timeout: 20))
        openWordCollections()
        app.buttons["Difficult"].firstMatch.tap()
        XCTAssertTrue(word.waitForExistence(timeout: 8))
        XCTAssertTrue(difficult.isSelected)
        XCTAssertTrue(save.isSelected)
        keepScreenshot("marks-after-relaunch")
        difficult.tap()
        XCTAssertTrue(word.waitForNonExistence(timeout: 8))
        app.buttons["Saved"].firstMatch.tap()
        XCTAssertTrue(word.waitForExistence(timeout: 8))
        XCTAssertTrue(save.isSelected)
        XCTAssertFalse(difficult.isSelected)
    }

    private func openWordCollections() {
        openPage("Cards")
        let collections = app.buttons["Collections"].firstMatch
        XCTAssertTrue(collections.waitForExistence(timeout: 10))
        collections.tap()
        let words = app.buttons["Words"].firstMatch
        XCTAssertTrue(words.waitForExistence(timeout: 8))
        words.tap()
    }

    /// Back on the replacement list must leave the editor and its unsaved slots open.
    func testBackSwipeReturnsToTheQuickPracticeDraft() throws {
        try XCTSkipUnless(UIDevice.current.userInterfaceIdiom == .phone)
        app.buttons["Edit Quick Practice"].firstMatch.tap()
        let replace = app.buttons["Replace Words"].firstMatch
        XCTAssertTrue(replace.waitForExistence(timeout: 8))
        replace.tap()
        let alternative = app.buttons["Difficult Characters"].firstMatch
        XCTAssertTrue(alternative.waitForExistence(timeout: 5))
        let leadingEdge = app.coordinate(withNormalizedOffset: CGVector(dx: 0.002, dy: 0.4))
        let trailingEdge = app.coordinate(withNormalizedOffset: CGVector(dx: 0.85, dy: 0.4))
        leadingEdge.press(forDuration: 0.1, thenDragTo: trailingEdge)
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
        let alternative = app.buttons["Difficult Characters"].firstMatch
        XCTAssertTrue(alternative.waitForExistence(timeout: 5))
        alternative.tap()
        app.buttons["Done"].firstMatch.tap()
        XCTAssertTrue(replace.waitForNonExistence(timeout: 8))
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

    /// iPad uses a sidebar-adaptable tab view. The compact phone bar keeps its own order.
    func testLibraryNavigationOrderAndSelection() throws {
        let pages = ["Learn", "Lessons", "Cards"]
        let buttons = try pages.map { try XCTUnwrap(visibleItem($0)) }
        let positions = buttons.map(\.frame)
        if positions[0].maxY <= positions[1].minY {
            XCTAssertLessThan(positions[1].midY, positions[2].midY)
        } else if UIDevice.current.userInterfaceIdiom == .phone {
            XCTAssertLessThan(positions[0].midX, positions[2].midX)
            XCTAssertLessThan(positions[2].midX, positions[1].midX)
        } else {
            XCTAssertLessThan(positions[0].midX, positions[1].midX)
            XCTAssertLessThan(positions[1].midX, positions[2].midX)
        }
        for (page, action) in [("Lessons", "New Lesson"), ("Cards", "Start Exam"), ("Learn", "Start Learning")] {
            openPage(page)
            XCTAssertTrue(app.buttons[action].firstMatch.waitForExistence(timeout: 8))
            XCTAssertTrue(try XCTUnwrap(visibleItem(page)).isSelected, page)
            keepScreenshot("navigation-" + page.lowercased())
        }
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
        keepScreenshot("lesson-search")
    }

    func testConfirmingEachAlphabetAdvancesTheCourse() {
        XCTAssertFalse(app.buttons["Skip kana and study kanji"].exists)
        XCTAssertFalse(app.buttons["Kanji"].exists)
        keepScreenshot("first-start")
        for script in ["hiragana", "katakana"] {
            let known = app.buttons["I already know \(script)"]
            XCTAssertTrue(known.waitForExistence(timeout: 5))
            known.tap()
            app.buttons["Mark as known"].firstMatch.tap()
            XCTAssertTrue(known.waitForNonExistence(timeout: 5))
        }
        app.buttons["Continue Learning"].tap()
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

        openPage("Progress")
        keepScreenshot("progress")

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
            app.buttons["Close"].firstMatch.tap()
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

        openPage("Progress")
        sleep(2)
        keepScreenshot("progress")

        openPage("Settings")
        let voice = app.descendants(matching: .any)["setting.sound.voiceName"].firstMatch
        if scrollTo(voice) {
            voice.tap()
            sleep(1)
            keepScreenshot("settings-voice")
            app.buttons["Natural, male"].firstMatch.tap()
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

    /// Mobile builds contain no speech pack, including when an imported voice name is a recording.
    func testMobileOffersOnlyDeviceVoices() {
        openPage("Settings")
        XCTAssertTrue(app.staticTexts["Theme"].waitForExistence(timeout: 10))
        let voice = app.descendants(matching: .any).matching(
            NSPredicate(format: "label BEGINSWITH 'Voice' OR label BEGINSWITH 'No Japanese voice yet'")
        ).firstMatch
        XCTAssertTrue(scrollTo(voice))
        let picker = button(startingWith: "Voice")
        if picker.exists {
            picker.tap()
            XCTAssertTrue(app.buttons["Best on this device"].firstMatch.waitForExistence(timeout: 5))
            XCTAssertFalse(app.buttons["Natural, female"].exists)
            XCTAssertFalse(app.buttons["Natural, male"].exists)
        } else {
            let instructions = app.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'No Japanese voice yet'"))
            XCTAssertTrue(instructions.firstMatch.exists)
        }
        keepScreenshot("device-voices")
    }

    /// The app's settings hold how it looks and sounds and the learner's data; what shapes learning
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

    /// A tab, or a page in the sidebar. On a narrow screen Reading and Exercises are not tabs: they
    /// are buttons in Learn's bar and open over it (closed before the next page).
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

        app.tabBars.buttons["Learn"].firstMatch.tap()
        let barButton = app.navigationBars.buttons[title].firstMatch
        XCTAssertTrue(barButton.waitForExistence(timeout: 5), "\(title) should be in Learn's bar on a narrow screen.")
        barButton.tap()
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
            let isAlongTheBottom = bar.exists && bar.frame.width > bar.frame.height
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

        if close.exists {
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
