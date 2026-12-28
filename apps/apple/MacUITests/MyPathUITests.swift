import Carbon
import XCTest

/// Drive the actual macOS window. Never import fixtures into the user's database.
@MainActor
final class MyPathUITests: XCTestCase {
    private let app = XCUIApplication()
    private var window: XCUIElement { app.windows.firstMatch }
    private var first: XCUIElement { window.links["lesson.kana-hiragana-a"].firstMatch }
    private var heading: XCUIElement { window.buttons["path.stage.11"].firstMatch }

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiTestProgress", UUID().uuidString, "-AkaruiStartPage", "Lessons",
                               "-AppleLanguages", "(en)", "-AppleLocale", "en_US", "-decks.level", "5"]
    }

    override func tearDown() async throws {
        app.terminate()
    }

    private var overall: XCUIElement { window.buttons["lessons.overall"].firstMatch }

    /// Check the actual toolbar wings, not just the position of the SwiftUI title.
    private func checkCourseHeader() {
        XCTAssertTrue(overall.waitForExistence(timeout: 8))
        let heading = window.toolbars.staticTexts.matching(NSPredicate(format: "label == %@", "Lessons")).element(boundBy: 0)
        XCTAssertTrue(heading.waitForExistence(timeout: 5))
        let title = heading.frame
        let divider = window.descendants(matching: .splitter).firstMatch
        let hasSidebar = window.outlines.staticTexts["Learn"].firstMatch.exists
        let left = hasSidebar ? divider.frame.midX : window.frame.minX
        XCTAssertEqual(title.midX, (left + window.frame.maxX) / 2, accuracy: 2)
        XCTAssertGreaterThanOrEqual(overall.frame.minX, left)
        XCTAssertLessThan(overall.frame.maxX, title.minX)
        XCTAssertLessThan(title.maxX, window.toolbars.descendants(matching: .any)["New Lesson"].firstMatch.frame.minX)
        print("Course header: width=\(window.frame.width) sidebar=\(hasSidebar) centre=\(title.midX) expected=\((left + window.frame.maxX) / 2)")
    }

    func testSectionsSearchAndIndependentShelves() {
        app.launch()
        XCTAssertTrue(first.waitForExistence(timeout: 20))
        XCTAssertTrue(first.label.contains("Current"))
        XCTAssertTrue(window.buttons["My Path"].isSelected)
        for label in ["Basic", "N5", "Topics", "My Course", "Readable"] {
            XCTAssertFalse(window.buttons[label].exists)
        }
        let centre = window.toolbars.staticTexts["Lessons"].frame.midX
        XCTAssertEqual((window.buttons["My Path"].frame.minX + window.buttons["Words"].frame.maxX) / 2, centre, accuracy: 2)
        checkCourseHeader()
        let total = overall.label
        XCTAssertTrue(total.contains(" 0%"))
        capture("path-new")
        heading.hover()
        capture("path-heading-hover")
        heading.click()
        XCTAssertTrue(first.waitForNonExistence(timeout: 5))
        let n5 = window.buttons["path.stage.5"].firstMatch
        XCTAssertTrue(n5.waitForExistence(timeout: 6))
        capture("path-folded")
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let search = window.textFields.firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 6))
        search.typeText("1 to 5")
        let count = window.links.matching(NSPredicate(format: "label CONTAINS 'Count 1 to 5'")).firstMatch
        XCTAssertTrue(count.waitForExistence(timeout: 8))
        capture("path-search")
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(n5.waitForExistence(timeout: 5))
        XCTAssertFalse(first.exists)
        n5.click()
        XCTAssertTrue(count.waitForExistence(timeout: 5))
        count.click()
        XCTAssertTrue(window.buttons["Start Lesson"].firstMatch.waitForExistence(timeout: 8))
        let back = window.toolbars.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Back'")).firstMatch
        XCTAssertTrue(back.waitForExistence(timeout: 8))
        back.click()
        XCTAssertTrue(count.waitForExistence(timeout: 6))
        XCTAssertFalse(first.exists)
        for (choice, level) in [("Kanji", "path.stage.5"), ("Hiragana", "path.stage.6"), ("Katakana", "path.stage.6")] {
            window.buttons[choice].click()
            XCTAssertTrue(window.buttons[level].waitForExistence(timeout: 6))
            XCTAssertTrue(window.buttons[choice].isSelected)
            XCTAssertEqual(overall.label, total)
            capture("path-" + choice.lowercased())
            XCTAssertFalse(window.buttons["Topics"].exists)
        }
        window.buttons["Words"].click()
        XCTAssertTrue(window.buttons["path.stage.101"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertTrue(window.links["lesson.topic-words-greetings"].firstMatch.isHittable)
        XCTAssertFalse(window.buttons["Basic"].exists)
        XCTAssertFalse(window.buttons["Topics"].exists)
        XCTAssertFalse(window.buttons["Your Course"].exists)
        capture("path-topics")
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        XCTAssertTrue(search.waitForExistence(timeout: 6))
        search.typeText("美しい")
        XCTAssertEqual(search.value as? String, "美しい")
        XCTAssertTrue(window.links["lesson.topic-words-adjectives"].firstMatch.waitForExistence(timeout: 8))
        XCTAssertEqual(overall.label, total)
        capture("path-topic-search")
        app.typeKey(.escape, modifierFlags: [])
        window.buttons["My Path"].click()
        XCTAssertTrue(count.waitForExistence(timeout: 8))
        XCTAssertFalse(first.exists)
        app.terminate()
        app.launch()
        XCTAssertTrue(first.waitForExistence(timeout: 20))
        XCTAssertTrue(first.isHittable, "A new visit opens the current stage at its active lesson.")
        // The first N5 lesson is outside the lazy viewport below the expanded
        // alphabet. Reveal its position without touching the saved N5 disclosure.
        heading.click()
        XCTAssertTrue(n5.waitForExistence(timeout: 6))
        XCTAssertTrue(count.waitForExistence(timeout: 6), "N5 must retain its independent expansion across launches.")
    }

    /// The stage, not its topic labels, owns disclosure. Test both layouts after a real route change.
    func testKnownKanaShowsNumberLessonsUnderOneStaticTopic() throws {
        let startPage = try XCTUnwrap(app.launchArguments.firstIndex(of: "Lessons"))
        app.launchArguments[startPage] = "Learn"
        app.launch()
        for script in ["hiragana", "katakana"] {
            let known = app.buttons["I already know \(script)"].firstMatch
            XCTAssertTrue(known.waitForExistence(timeout: 20))
            known.click()
            app.buttons["Mark as known"].firstMatch.click()
            XCTAssertTrue(known.waitForNonExistence(timeout: 6))
        }
        XCTAssertTrue(app.staticTexts["一"].firstMatch.waitForExistence(timeout: 8))
        let original = window.frame.width
        if original < 900 { resize(to: 960) }
        defer { if abs(original - window.frame.width) > 1 { resize(to: original) } }
        window.typeKey("2", modifierFlags: .command)
        let stage = window.buttons["path.stage.5"].firstMatch
        let caption = window.descendants(matching: .any)["path.topic.lesson-5-1"].firstMatch
        let firstNumbers = window.links["lesson.lesson-5-1"].firstMatch
        let nextNumbers = window.links["lesson.lesson-5-2"].firstMatch
        XCTAssertTrue(caption.waitForExistence(timeout: 10))
        XCTAssertFalse(window.buttons["path.topic.lesson-5-1"].exists)
        XCTAssertTrue(firstNumbers.label.contains("Current"))
        XCTAssertLessThan(caption.frame.midY, firstNumbers.frame.minY)
        XCTAssertLessThan(firstNumbers.frame.midY, nextNumbers.frame.midY)
        XCTAssertTrue(nextNumbers.isHittable)
        capture("path-n5-wide")
        resize(to: 720)
        XCTAssertEqual(window.frame.width, 720, accuracy: 1)
        XCTAssertTrue(firstNumbers.isHittable && nextNumbers.isHittable)
        capture("path-n5-narrow")
        stage.click()
        XCTAssertTrue(caption.waitForNonExistence(timeout: 6))
        XCTAssertFalse(firstNumbers.exists)
        capture("path-n5-closed")
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        window.textFields.firstMatch.typeText("Count 6 to 10")
        XCTAssertTrue(nextNumbers.waitForExistence(timeout: 8))
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(nextNumbers.waitForNonExistence(timeout: 6))
        stage.click()
        XCTAssertTrue(caption.waitForExistence(timeout: 6))
        XCTAssertTrue(nextNumbers.isHittable)
    }

    /// The row is a single whole example; a hold previews the original ordered
    /// entries. A release, including one beyond the row, must not push the lesson.
    func testWordLessonPreviewAndRelease() throws {
        guard let backup = ProcessInfo.processInfo.environment["AKARUI_WORD_LESSON_BACKUP"] else {
            throw XCTSkip("Requires a scratch learner with a custom Study in Japan vocabulary lesson.")
        }
        app.launchArguments += ["-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = backup
        app.launch()
        XCTAssertTrue(overall.waitForExistence(timeout: 20))
        let credit = overall.label
        XCTAssertFalse(credit.contains(" 0%"))
        window.buttons["Words"].click()
        let personal = window.links.matching(NSPredicate(format: "label CONTAINS 'Study in Japan'")).firstMatch
        XCTAssertTrue(personal.waitForExistence(timeout: 8))
        XCTAssertTrue(personal.label.contains("学校"))
        XCTAssertTrue(personal.label.contains("school"))
        let greetings = window.links["lesson.topic-words-greetings"].firstMatch
        XCTAssertTrue(greetings.label.contains("おはよう"))
        XCTAssertFalse(greetings.label.contains("こんにちは"))
        XCTAssertEqual(personal.frame.height, greetings.frame.height, accuracy: 2)
        XCTAssertEqual(overall.label, credit)
        capture("path-personal")
        let point = personal.coordinate(withNormalizedOffset: CGVector(dx: 0.4, dy: 0.5))
        point.click(forDuration: 1.4, thenDragTo: point.withOffset(CGVector(dx: 0, dy: 90)))
        XCTAssertTrue(personal.isHittable)
        XCTAssertFalse(window.buttons["Start Lesson"].exists)
        capture("path-released")
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let field = window.textFields.firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 6))
        field.typeText("学校")
        let classroom = window.links["lesson.topic-words-school"].firstMatch
        XCTAssertTrue(classroom.waitForExistence(timeout: 8))
        XCTAssertTrue(classroom.label.contains("school"))
        capture("path-classroom")
        let row = classroom.coordinate(withNormalizedOffset: CGVector(dx: 0.3, dy: 0.5))
        row.click(forDuration: 1.4, thenDragTo: row.withOffset(CGVector(dx: 1, dy: 0)))
        XCTAssertFalse(window.buttons["Start Lesson"].exists)
        classroom.click()
        XCTAssertTrue(window.buttons["lesson.word.学校"].firstMatch.waitForExistence(timeout: 8))
    }

    /// Exercise every native preview host using the same real mouse sequence.
    /// A recording of this test can also be inspected during the scale and fade.
    func testHeldPreviewsAcrossPages() throws {
        let width = Double(ProcessInfo.processInfo.environment["AKARUI_PEEK_WIDTH"] ?? "") ?? 960
        app.launchArguments += ["-AkaruiFreshProgress"]
        if let fixture = ProcessInfo.processInfo.environment["AKARUI_WORD_LESSON_BACKUP"] {
            app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = fixture
        }
        app.launch()
        XCTAssertTrue(overall.waitForExistence(timeout: 20))
        let initialWidth = window.frame.width
        if abs(initialWidth - width) > 1 { resize(to: width) }
        defer { if abs(initialWidth - width) > 1 { resize(to: initialWidth) } }
        XCTAssertEqual(window.frame.width, width, accuracy: 1)

        func preview(_ target: XCUIElement, outside: Bool = false) {
            XCTAssertTrue(target.waitForExistence(timeout: 8))
            let frame = target.frame
            let toolbar = window.toolbars.firstMatch
            let toolbarFrame = toolbar.frame
            let point = target.coordinate(withNormalizedOffset: CGVector(dx: 0.38, dy: 0.5))
            point.click(forDuration: 1.25, thenDragTo: point.withOffset(CGVector(dx: 1, dy: outside ? frame.height + 5 : 0)))
            XCTAssertEqual(toolbar.frame, toolbarFrame)
            XCTAssertTrue(target.isHittable)
            XCTAssertEqual(target.frame.midY, frame.midY, accuracy: 1)
            XCTAssertFalse(window.buttons["Open Card"].exists)
        }

        let back = window.toolbars.buttons.matching(NSPredicate(format: "label BEGINSWITH 'Back'")).firstMatch
        window.buttons["Words"].click()
        let greetings = window.links["lesson.topic-words-greetings"].firstMatch
        // The unified toolbar must remain in exactly the same place in both
        // layouts. Check the same hold with and without the native sidebar.
        let show = window.toolbars.buttons["Show Sidebar"].firstMatch
        let hide = window.toolbars.buttons["Hide Sidebar"].firstMatch
        let wasHidden = show.exists
        preview(greetings, outside: true)
        (wasHidden ? show : hide).click()
        XCTAssertTrue((wasHidden ? hide : show).waitForExistence(timeout: 5))
        preview(greetings)
        if width < 800 && wasHidden {
            hide.click()
            XCTAssertTrue(show.waitForExistence(timeout: 5))
        }
        greetings.click()
        preview(window.buttons["lesson.word.おはよう"].firstMatch)
        back.click()
        window.buttons["Kanji"].click()
        let count = window.links["lesson.lesson-5-1"].firstMatch
        preview(count)
        count.click()
        let one = window.buttons.matching(NSPredicate(format: "label BEGINSWITH '一,'")).firstMatch
        preview(one, outside: true)
        back.click()
        window.typeKey("3", modifierFlags: .command)
        window.buttons["Kanji"].click()
        preview(one)
        window.buttons["Words"].click()
        let firstWord = window.buttons.matching(NSPredicate(format: "identifier BEGINSWITH 'word.entry.'")).firstMatch
        preview(firstWord)
        let flag = window.buttons["Mark as difficult"].firstMatch
        if (flag.value as? String) != "On" { flag.click() }
        XCTAssertEqual(flag.value as? String, "On")
        window.typeKey("4", modifierFlags: .command)
        let difficult = window.buttons.matching(NSPredicate(format: "label CONTAINS[c] 'Difficult cards'")).firstMatch
        XCTAssertTrue(difficult.waitForExistence(timeout: 8))
        difficult.click()
        let words = window.descendants(matching: .any)["Words"].firstMatch
        XCTAssertTrue(words.waitForExistence(timeout: 6))
        words.click()
        let collection = window.buttons.matching(NSPredicate(format: "identifier BEGINSWITH 'collection.entry.'")).firstMatch
        preview(collection)
    }

    func testNewLessonFromPathAsksForType() {
        app.launch()
        XCTAssertTrue(first.waitForExistence(timeout: 20))
        window.descendants(matching: .any)["New Lesson"].firstMatch.click()
        let material = app.menuItems["Words"].firstMatch
        XCTAssertTrue(material.waitForExistence(timeout: 6))
        for category in ["Kanji", "Hiragana", "Katakana"] {
            XCTAssertTrue(app.menuItems[category].firstMatch.exists)
        }
        capture("path-new-lesson")
        material.click()
        XCTAssertTrue(app.textFields["lesson-word-search"].firstMatch.waitForExistence(timeout: 8))
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(first.waitForExistence(timeout: 6))
    }

    /// The current lesson is visible from the first presentation and is not
    /// re-centred when returning from a detail, a different shelf or a search.
    func testEstablishedPathPositionAndNarrowWindow() throws {
        guard let backup = ProcessInfo.processInfo.environment["AKARUI_NARROW_GALLERY_BACKUP"] else {
            throw XCTSkip("Requires an existing learner fixture in the test app's container.")
        }
        app.launchArguments += ["-AkaruiFreshProgress"]
        app.launchEnvironment["AKARUI_SAMPLE_BACKUP"] = backup
        app.launch()
        let current = window.links.matching(NSPredicate(format: "label CONTAINS 'Current'")).firstMatch
        XCTAssertTrue(current.waitForExistence(timeout: 25))
        XCTAssertTrue(current.isHittable)
        if window.frame.width < 900 { resize(to: 960) }
        let reveal = window.toolbars.buttons["Show Sidebar"].firstMatch
        if !window.outlines.staticTexts["Learn"].firstMatch.waitForExistence(timeout: 2) { reveal.click() }
        XCTAssertTrue(window.toolbars.buttons["Hide Sidebar"].firstMatch.waitForExistence(timeout: 5))
        checkCourseHeader()
        let overallLabel = overall.label
        XCTAssertFalse(overallLabel.contains(" 0%"))
        capture("path-established")
        overall.click()
        // AppKit presents the explanation in a separate child window.
        XCTAssertEqual(overall.value as? String, "Expanded")
        let popover = XCTAttachment(screenshot: window.screenshot())
        popover.name = "path-overall"
        popover.lifetime = .keepAlways
        add(popover)
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertEqual(overall.value as? String, "Collapsed")
        XCTAssertTrue(current.isHittable)
        window.toolbars.buttons["Hide Sidebar"].firstMatch.click()
        XCTAssertTrue(window.toolbars.buttons["Show Sidebar"].firstMatch.waitForExistence(timeout: 5))
        checkCourseHeader()
        capture("path-wide-hidden")
        window.toolbars.buttons["Show Sidebar"].firstMatch.click()
        XCTAssertTrue(window.toolbars.buttons["Hide Sidebar"].firstMatch.waitForExistence(timeout: 5))
        window.typeKey("1", modifierFlags: .command)
        let selector = window.staticTexts.matching(NSPredicate(format: "value BEGINSWITH 'Kanji · '")).firstMatch
        XCTAssertTrue(selector.waitForExistence(timeout: 8))
        let stage = try XCTUnwrap(selector.value as? String)
        let previewName = String(stage.dropFirst("Kanji · ".count))
        capture("path-matching-learn")
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(current.waitForExistence(timeout: 8))
        XCTAssertTrue(current.label.contains(previewName))
        let original = window.frame.width
        defer {
            resize(to: original)
            let show = window.toolbars.buttons["Show Sidebar"].firstMatch
            if show.exists { show.click() }
        }
        if original > 860 {
            resize(to: 856)
            XCTAssertTrue(current.isHittable)
            capture("path-medium")
        }
        resize(to: 720)
        XCTAssertTrue(current.isHittable)
        checkCourseHeader()
        capture("path-narrow")
        let showSidebar = window.toolbars.buttons["Show Sidebar"].firstMatch
        XCTAssertTrue(showSidebar.waitForExistence(timeout: 5))
        showSidebar.click()
        let hideSidebar = window.toolbars.buttons["Hide Sidebar"].firstMatch
        XCTAssertTrue(hideSidebar.waitForExistence(timeout: 5))
        checkCourseHeader()
        capture("path-narrow-sidebar")
        hideSidebar.click()
        XCTAssertTrue(showSidebar.waitForExistence(timeout: 5))
        current.hover()
        window.scroll(byDeltaX: 0, deltaY: 290)
        let row = current
        XCTAssertTrue(row.isHittable)
        let y = row.frame.midY
        capture("path-scrolled")
        window.buttons["Words"].click()
        XCTAssertTrue(window.buttons["path.stage.101"].firstMatch.waitForExistence(timeout: 8))
        capture("path-topics-narrow")
        window.buttons["My Path"].click()
        XCTAssertTrue(row.waitForExistence(timeout: 8))
        XCTAssertTrue(row.isHittable)
        XCTAssertEqual(row.frame.midY, y, accuracy: 5)
        capture("path-restored")
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let search = window.textFields.firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 6))
        search.typeText("か")
        XCTAssertEqual(search.value as? String, "か")
        checkCourseHeader()
        XCTAssertGreaterThan(search.frame.minX, window.toolbars.staticTexts.matching(NSPredicate(format: "label == %@", "Lessons")).element(boundBy: 0).frame.maxX)
        XCTAssertEqual(overall.label, overallLabel)
        capture("path-narrow-search")
        XCTAssertTrue(window.links["lesson.kana-hiragana-ka"].firstMatch.waitForExistence(timeout: 8))
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(row.waitForExistence(timeout: 8))
        XCTAssertEqual(row.frame.midY, y, accuracy: 5)
    }

    private func resize(to width: CGFloat) {
        let edge = window.coordinate(withNormalizedOffset: CGVector(dx: 1, dy: 0.5)).withOffset(CGVector(dx: -1, dy: 0))
        edge.click(forDuration: 0.12, thenDragTo: edge.withOffset(CGVector(dx: width - window.frame.width, dy: 0)))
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
