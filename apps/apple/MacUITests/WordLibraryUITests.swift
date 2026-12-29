import Carbon
import XCTest

/// Drive the actual navigation stack; every run has a distinct disposable learner.
@MainActor
final class WordLibraryUITests: XCTestCase {
    private let app = XCUIApplication()
    private var window: XCUIElement { app.windows.firstMatch }

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiTestProgress", UUID().uuidString, "-AppleLanguages", "(en)", "-AppleLocale", "en_US"]
    }

    override func tearDown() async throws {
        app.terminate()
    }

    func testSearchOutsideTheCourseOpensAWordCard() {
        launch(page: "Cards")
        window.buttons["Words"].click()
        let rows = window.buttons.matching(NSPredicate(format: "identifier BEGINSWITH 'word.entry.'"))
        XCTAssertTrue(rows.firstMatch.waitForExistence(timeout: 8))
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let search = window.textFields.firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 8))
        app.typeText("honjitsu")
        let row = window.buttons["word.entry.本日"].firstMatch
        XCTAssertTrue(row.waitForExistence(timeout: 8))
        XCTAssertEqual(search.value as? String, "honjitsu")
        capture("honjitsu-search")
        row.click()
        XCTAssertTrue(window.buttons["Practise Word"].waitForExistence(timeout: 8))
        capture("honjitsu-detail")
        goBack()
        XCTAssertTrue(row.waitForExistence(timeout: 8))
    }

    func testSavedScopeSearchAndExam() {
        launch(page: "Cards")
        let saved = window.buttons["Show Saved"]
        let all = window.buttons["All"]
        XCTAssertTrue(all.waitForExistence(timeout: 10))
        XCTAssertEqual(saved.frame.midY, all.frame.midY, accuracy: 1)
        XCTAssertEqual(saved.frame.height, 38, accuracy: 1)
        XCTAssertFalse(window.buttons["Collections"].exists)
        saved.click()
        let exam = window.buttons["Start Exam"]
        XCTAssertTrue(saved.isSelected)
        XCTAssertFalse(exam.isEnabled)
        for category in ["Kanji", "Hiragana", "Katakana", "Words"] {
            window.buttons[category].click()
            XCTAssertTrue(saved.isSelected, category)
            XCTAssertTrue(window.buttons[category].isSelected)
        }
        XCTAssertTrue(window.buttons["Words"].isSelected)
        XCTAssertFalse(window.buttons["N5"].exists)
        XCTAssertFalse(exam.isEnabled)
        capture("empty-saved-words")

        saved.click()
        window.buttons["Not started"].click()
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let search = window.textFields.firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 8))
        search.typeText("utsukushii")
        let row = window.buttons["word.entry.美しい"].firstMatch
        XCTAssertTrue(row.waitForExistence(timeout: 8))
        capture("word-search")
        let flag = window.buttons["Mark as difficult"].firstMatch
        let bookmark = window.buttons["Save"].firstMatch
        XCTAssertEqual(bookmark.frame.minX - flag.frame.maxX, 8, accuracy: 1)
        XCTAssertEqual(bookmark.frame.midY, flag.frame.midY, accuracy: 1)
        hold(row)
        XCTAssertFalse(window.buttons["Open Card"].exists)
        XCTAssertFalse(window.buttons["Practise Word"].exists)
        XCTAssertTrue(window.buttons["Not started"].isSelected)
        XCTAssertTrue(row.exists)
        row.click()
        XCTAssertTrue(window.buttons["Practise Word"].waitForExistence(timeout: 8))
        window.buttons["Save"].firstMatch.click()
        XCTAssertTrue(window.buttons["Save"].firstMatch.isSelected)
        goBack()
        XCTAssertTrue(saved.waitForExistence(timeout: 8))
        saved.click()
        XCTAssertTrue(row.waitForExistence(timeout: 8))
        XCTAssertTrue(window.buttons["Not started"].isSelected)
        XCTAssertTrue(saved.isSelected)
        XCTAssertTrue(exam.wait(for: \.isEnabled, toEqual: true, timeout: 8))
        exam.click()
        let confirm = app.buttons["Confirm exam"].firstMatch
        XCTAssertTrue(confirm.waitForExistence(timeout: 8))
        capture("exam-word-setup")
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(confirm.waitForNonExistence(timeout: 5))
        XCTAssertTrue(saved.isSelected)
        exam.click()
        XCTAssertTrue(confirm.waitForExistence(timeout: 8))
        app.sheets.firstMatch.radioButtons["All"].firstMatch.click()
        confirm.click()
        let skip = window.buttons["I don't know"].firstMatch
        XCTAssertTrue(skip.waitForExistence(timeout: 10))
        XCTAssertFalse(window.buttons["Got it"].exists)
        capture("exam-word-question")
        skip.click()
        let next = window.buttons["Continue"].firstMatch
        // The feedback control enters from below the window. Existence alone
        // can give AppKit a click outside the content during that transition.
        XCTAssertTrue(next.waitForExistence(timeout: 5))
        XCTAssertTrue(next.wait(for: \.isHittable, toEqual: true, timeout: 5))
        capture("exam-word-feedback")
        next.click()
        XCTAssertTrue(window.buttons["Retake Exam"].waitForExistence(timeout: 8))
        capture("exam-word-result")
        window.buttons["Done"].firstMatch.click()
        XCTAssertTrue(window.staticTexts["Last exam: 0%"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertTrue(row.exists, "An exam should not introduce a word.")
    }

    func testReleasingLessonAndWordPeeksNeverFollowsTheLink() {
        launch(page: "Lessons")
        window.buttons["Words"].click()
        let lesson = window.links["lesson.topic-words-greetings"].firstMatch
        XCTAssertTrue(lesson.waitForExistence(timeout: 10))
        hold(lesson)
        XCTAssertTrue(lesson.isHittable)
        XCTAssertFalse(window.buttons["Start Lesson"].exists)
        lesson.click()
        let firstWord = window.buttons.matching(NSPredicate(format: "identifier BEGINSWITH 'lesson.word.'")).firstMatch
        XCTAssertTrue(firstWord.waitForExistence(timeout: 8))
        let position = firstWord.frame.midY
        hold(firstWord)
        XCTAssertTrue(firstWord.isHittable)
        XCTAssertEqual(firstWord.frame.midY, position, accuracy: 1)
        XCTAssertFalse(window.buttons["Practise Word"].exists)
        firstWord.click()
        XCTAssertTrue(window.buttons["Practise Word"].firstMatch.waitForExistence(timeout: 8))
    }

    func testCustomWordLessonAndAddingFromDetail() {
        launch(page: "Lessons")
        window.buttons["Words"].click()
        XCTAssertTrue(window.staticTexts["Greetings"].firstMatch.waitForExistence(timeout: 10))
        XCTAssertFalse(window.buttons["Topics"].exists)
        XCTAssertTrue(window.links.firstMatch.waitForExistence(timeout: 10))
        capture("word-topics")
        window.buttons["New Lesson"].click()
        let name = app.textFields["lesson-name"].firstMatch
        XCTAssertTrue(name.waitForExistence(timeout: 5))
        name.coordinate(withNormalizedOffset: CGVector(dx: 0.9, dy: 0.5)).click()
        name.typeText("Everyday")
        XCTAssertEqual(name.value as? String, "Everyday")
        let search = app.textFields["lesson-word-search"].firstMatch
        search.coordinate(withNormalizedOffset: CGVector(dx: 0.9, dy: 0.5)).click()
        search.typeText("美しい")
        let result = app.buttons["lesson.add.美しい"].firstMatch
        XCTAssertTrue(result.waitForExistence(timeout: 8))
        result.click()
        XCTAssertFalse(result.isEnabled)
        capture("word-editor")
        app.sheets.firstMatch.buttons["Save"].firstMatch.click()
        let first = window.buttons["lesson.word.美しい"].firstMatch
        XCTAssertTrue(first.waitForExistence(timeout: 10))
        XCTAssertFalse(window.buttons["Add to Study"].exists)
        window.typeKey("4", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Show Saved"].waitForExistence(timeout: 8))
        window.buttons["Words"].click()
        XCTAssertTrue(window.buttons["Words"].isSelected)
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let dictionary = window.textFields.firstMatch
        XCTAssertTrue(dictionary.waitForExistence(timeout: 8))
        dictionary.typeText("ありがとう")
        let second = window.buttons["word.entry.ありがとう"].firstMatch
        XCTAssertTrue(second.waitForExistence(timeout: 10))
        second.click()
        let add = window.buttons["Add to Lesson"].firstMatch
        XCTAssertTrue(add.waitForExistence(timeout: 8))
        add.click()
        let custom = app.buttons["Everyday"].firstMatch
        XCTAssertTrue(custom.waitForExistence(timeout: 8))
        custom.click()
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["lesson.word.ありがとう"].firstMatch.waitForExistence(timeout: 10))
        XCTAssertTrue(first.exists)
        capture("word-personal-lesson")
        window.buttons["Start Lesson"].firstMatch.click()
        XCTAssertTrue(window.buttons["Got it"].firstMatch.waitForExistence(timeout: 8))
        capture("word-introduction")
        window.buttons["Got it"].firstMatch.click()
        XCTAssertTrue(window.buttons["I don't know"].firstMatch.waitForExistence(timeout: 8))
        capture("word-check")
    }

    /// Optional gallery run. The host captures the exact window without its desktop or
    /// shadow at each named activity. The backup is imported into a scratch database only.
    func testSampleLearnerGallery() throws {
        let environment = ProcessInfo.processInfo.environment
        guard let sample = environment["AKARUI_GALLERY_BACKUP"], !sample.isEmpty else {
            throw XCTSkip("Requires a sample backup inside the test app container.")
        }
        app.launchArguments += ["-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = sample
        launch(page: "Cards")
        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["N5"].waitForExistence(timeout: 8))
        capture("cards")
        window.buttons["Hiragana"].click()
        XCTAssertTrue(window.buttons.matching(NSPredicate(format: "label BEGINSWITH 'あ,'")).firstMatch.waitForExistence(timeout: 8))
        capture("hiragana-cards")
        window.buttons["Katakana"].click()
        XCTAssertTrue(window.buttons.matching(NSPredicate(format: "label BEGINSWITH 'ア,'")).firstMatch.waitForExistence(timeout: 8))
        capture("katakana-cards")
        window.buttons["Words"].click()
        XCTAssertTrue(window.buttons["Words"].isSelected)
        let wordRows = window.buttons.matching(NSPredicate(format: "identifier BEGINSWITH 'word.entry.'"))
        XCTAssertTrue(wordRows.firstMatch.waitForExistence(timeout: 8))
        capture("words")
        window.buttons["Show Saved"].click()
        let word = window.buttons["word.entry.美しい"].firstMatch
        XCTAssertTrue(word.waitForExistence(timeout: 12))
        capture("saved-words")
        hold(word)
        XCTAssertFalse(window.buttons["Open Card"].exists)
        XCTAssertFalse(window.buttons["Practise Word"].exists)
        XCTAssertTrue(window.buttons["Show Saved"].isSelected)
        word.click()
        XCTAssertTrue(window.buttons["Practise Word"].waitForExistence(timeout: 10))
        capture("word")
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["My Path"].waitForExistence(timeout: 8))
        XCTAssertTrue(window.links.firstMatch.waitForExistence(timeout: 8))
        capture("my-path")
        window.buttons["Words"].click()
        XCTAssertTrue(window.staticTexts["Greetings"].firstMatch.waitForExistence(timeout: 8))
        capture("word-topics")
        window.buttons["Hiragana"].click()
        let basic = window.buttons["Basic"].firstMatch
        XCTAssertTrue(basic.waitForExistence(timeout: 8))
        basic.click()
        XCTAssertTrue(window.links.matching(NSPredicate(format: "label BEGINSWITH %@", "Ka + Ga,")).firstMatch.waitForExistence(timeout: 8))
        capture("hiragana-lessons")
        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["N5"].waitForExistence(timeout: 8))
        capture("lessons")
        window.typeKey("1", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Edit Quick Practice"].firstMatch.waitForExistence(timeout: 8))
        capture("learn")
    }

    /// Exercise the actual minimum window and the even narrower content remaining
    /// when a learner opts to show the sidebar there. Neither path may reset a filter.
    func testNarrowSavedWordsAndPreview() throws {
        guard let sample = ProcessInfo.processInfo.environment["AKARUI_NARROW_GALLERY_BACKUP"] else {
            throw XCTSkip("Requires a sample backup inside the test app container.")
        }
        app.launchArguments += ["-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = sample
        launch(page: "Cards")
        window.buttons["Words"].click()
        window.buttons["Show Saved"].click()
        let word = window.buttons["word.entry.日本"].firstMatch
        XCTAssertTrue(word.waitForExistence(timeout: 10))

        func resize(to width: CGFloat) {
            let edge = window.coordinate(withNormalizedOffset: CGVector(dx: 1, dy: 0.5))
                .withOffset(CGVector(dx: -1, dy: 0))
            edge.click(forDuration: 0.12, thenDragTo: edge.withOffset(CGVector(dx: width - window.frame.width, dy: 0)))
        }

        let original = window.frame.width
        defer { resize(to: original) }
        resize(to: 720)
        XCTAssertLessThan(window.frame.width, 740)
        let sidebar = window.toolbars.buttons["Show Sidebar"]
        XCTAssertTrue(sidebar.waitForExistence(timeout: 5))
        XCTAssertTrue(window.buttons["Show Saved"].isSelected)
        let flag = window.buttons["Mark as difficult"].firstMatch
        let save = window.buttons["Save"].firstMatch
        XCTAssertEqual(save.frame.minX - flag.frame.maxX, 8, accuracy: 1)
        XCTAssertEqual(save.frame.midY, flag.frame.midY, accuracy: 1)
        capture("narrow-saved-words")
        sidebar.click()
        XCTAssertTrue(window.outlines.firstMatch.waitForExistence(timeout: 5))
        XCTAssertTrue(window.buttons["Show Saved"].isSelected)
        capture("narrow-sidebar-words")
        hold(word)
        XCTAssertFalse(window.buttons["Open Card"].exists)
        XCTAssertFalse(window.buttons["Practise Word"].exists)
        XCTAssertTrue(window.buttons["Show Saved"].isSelected)
    }

    /// The displayed course lesson must be exactly the one the main button opens.
    /// This sample knows the first two hiragana rows and has no prior word reviews.
    func testFirstWordLessonMatchesLearnPreview() throws {
        guard let sample = ProcessInfo.processInfo.environment["AKARUI_FIRST_WORDS_BACKUP"] else {
            throw XCTSkip("Requires a first-words backup inside the test app container.")
        }
        app.launchArguments += ["-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = sample
        app.launch()
        let start = window.buttons["Continue Learning"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 25))
        let label = window.staticTexts.matching(NSPredicate(format: "label BEGINSWITH 'Words · '")).firstMatch
        XCTAssertTrue(label.exists)
        let lessonTitle = String(label.label.dropFirst("Words · ".count))
        let writing = window.staticTexts["いいえ"].firstMatch
        XCTAssertTrue(writing.exists)
        capture("learn-words")
        window.typeKey("2", modifierFlags: .command)
        let current = window.links.matching(NSPredicate(format: "label CONTAINS %@ AND label CONTAINS 'Current'", lessonTitle)).firstMatch
        XCTAssertTrue(current.waitForExistence(timeout: 10))
        XCTAssertTrue(current.isHittable)
        capture("path-first-words")
        current.click()
        XCTAssertTrue(window.buttons["lesson.word.いいえ"].firstMatch.waitForExistence(timeout: 10))
        capture("path-word-detail")
        goBack()
        window.typeKey("1", modifierFlags: .command)
        XCTAssertTrue(start.waitForExistence(timeout: 10))
        start.click()
        XCTAssertTrue(window.buttons["Got it"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertTrue(writing.exists)
        capture("first-word")
        window.buttons["Got it"].firstMatch.click()
        XCTAssertTrue(window.buttons["I don't know"].firstMatch.waitForExistence(timeout: 8))
        capture("first-check")
    }

    /// A saved classroom turn knows 学 and 生, but not 校. The full set
    /// remains available only when explicitly browsing the Words library.
    func testCurrentClassroomTurnDoesNotStartTheWholeTopic() throws {
        guard let sample = ProcessInfo.processInfo.environment["AKARUI_STUDENT_BACKUP"] else {
            throw XCTSkip("Requires a scratch learner who has unlocked 学生 but not 学校.")
        }
        app.launchArguments += ["-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = sample
        app.launchEnvironment["AKARUI_GALLERY_WIDTH"] = "720"
        launch(page: "Lessons")
        let classroom = window.links["lesson.topic-words-school"].firstMatch
        let student = window.buttons["lesson.word.学生"].firstMatch
        let school = window.buttons["lesson.word.学校"].firstMatch
        XCTAssertTrue(classroom.waitForExistence(timeout: 8))
        XCTAssertTrue(classroom.label.contains("Current"))
        XCTAssertTrue(classroom.isHittable)
        capture("path-classroom-current")
        hold(classroom)
        XCTAssertFalse(student.exists)
        classroom.click()
        XCTAssertTrue(student.waitForExistence(timeout: 8))
        XCTAssertFalse(school.exists)
        capture("path-classroom-available")
        goBack()
        window.buttons["Words"].click()
        XCTAssertTrue(window.buttons["path.stage.101"].firstMatch.waitForExistence(timeout: 6))
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let search = window.textFields.firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 6))
        search.typeText("学生")
        XCTAssertTrue(classroom.waitForExistence(timeout: 8))
        classroom.click()
        XCTAssertTrue(school.waitForExistence(timeout: 8))
        XCTAssertTrue(student.exists)
        capture("words-classroom-complete")
        goBack()
        // Opening a lesson folds the search field, not its query. Restore
        // keyboard focus before using Escape to clear the retained search.
        XCTAssertTrue(classroom.waitForExistence(timeout: 8))
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        XCTAssertTrue(search.waitForExistence(timeout: 6))
        XCTAssertEqual(search.value as? String, "学生")
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(window.buttons["path.stage.101"].firstMatch.waitForExistence(timeout: 6))
        window.buttons["My Path"].click()
        XCTAssertTrue(classroom.waitForExistence(timeout: 8))
        XCTAssertTrue(classroom.label.contains("Current"))
        classroom.click()
        XCTAssertTrue(student.waitForExistence(timeout: 8))
        window.buttons["Start Lesson"].firstMatch.click()
        XCTAssertTrue(window.buttons["Got it"].firstMatch.waitForExistence(timeout: 8))
        // Furigana renders the two kanji and their readings in separate
        // accessibility nodes. Verify the dictionary meaning of the active card.
        let meaning = window.staticTexts.matching(NSPredicate(format: "value BEGINSWITH 'student'")).firstMatch
        XCTAssertTrue(meaning.waitForExistence(timeout: 6))
        capture("path-classroom-introduction")
    }

    private func hold(_ row: XCUIElement) {
        let point = row.coordinate(withNormalizedOffset: CGVector(dx: 0.3, dy: 0.5))
        point.click(forDuration: 0.65, thenDragTo: point.withOffset(CGVector(dx: 1, dy: 0)))
    }

    private func launch(page: String) {
        app.launchArguments += ["-AkaruiStartPage", page]
        app.launch()
        XCTAssertTrue(window.buttons["Words"].waitForExistence(timeout: 25))
    }

    private func goBack() {
        let back = window.toolbars.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Back'")).firstMatch
        XCTAssertTrue(back.waitForExistence(timeout: 5))
        back.click()
    }

    private func capture(_ name: String) {
        let attachment = XCTAttachment(screenshot: window.screenshot())
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
        if ProcessInfo.processInfo.environment["AKARUI_CAPTURE_WINDOW"] == "1" {
            XCTContext.runActivity(named: "Akarui window: " + name) { _ in Thread.sleep(forTimeInterval: 1.2) }
        }
    }
}
