import Carbon
import XCTest

/// The library works even if the learner never visits Learn to change the daily study script.
@MainActor
final class LibraryNavigationUITests: XCTestCase {
    /// Click the rows themselves rather than their shortcuts. Check both the selected
    /// native cell and the content, since the page ID need not match its row index.
    func testSidebarOrderSelectionAndDestinations() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "sidebar-\(UUID().uuidString)", "-ApplePersistenceIgnoreState", "YES"]
        app.launch()
        defer { app.terminate() }
        let window = app.windows.firstMatch
        XCTAssertTrue(window.buttons["Start Learning"].waitForExistence(timeout: 30))
        let sidebar = window.outlines.firstMatch
        let showSidebar = window.toolbars.buttons["Show Sidebar"]
        if showSidebar.exists { showSidebar.click() }
        XCTAssertTrue(sidebar.staticTexts["Learn"].waitForExistence(timeout: 5))

        let profile = window.buttons["sidebar.profile"].firstMatch
        XCTAssertTrue(profile.waitForExistence(timeout: 6))
        XCTAssertLessThanOrEqual(profile.frame.maxY, sidebar.staticTexts["Learn"].frame.minY)
        XCTAssertTrue(sidebar.staticTexts["Learn"].isHittable)
        for removed in ["Exercises", "Progress", "Settings"] { XCTAssertFalse(sidebar.staticTexts[removed].exists) }
        profile.click()
        XCTAssertTrue(window.buttons["profile.edit"].waitForExistence(timeout: 8))
        XCTAssertFalse(window.buttons["profile.settings"].exists)
        let titles = ["Learn", "Lessons", "Reading", "Cards"]
        let rows = titles.map { sidebar.staticTexts[$0].frame.midY }
        XCTAssertEqual(rows, rows.sorted())
        XCTAssertEqual(Set(rows).count, titles.count)

        for title in titles.dropFirst() + ["Learn"] {
            sidebar.staticTexts[title].click()
            let selected = sidebar.cells.containing(.staticText, identifier: title).firstMatch
            XCTAssertTrue(selected.isSelected, title)
            XCTAssertTrue(window.toolbars.firstMatch.staticTexts[title].waitForExistence(timeout: 8), title)
            if title == "Reading" {
                capture(window, "reading-focused")
                window.coordinate(withNormalizedOffset: CGVector(dx: 0.98, dy: 0.38)).click()
                capture(window, "reading-unfocused")
                XCTAssertTrue(selected.isSelected, "Leaving keyboard focus must not navigate away.")
            }
            if title == "Lessons" { XCTAssertTrue(window.descendants(matching: .any)["New Lesson"].firstMatch.exists) }
            if title == "Cards" { XCTAssertTrue(window.buttons["Start Exam"].exists) }
            if title == "Learn" { XCTAssertTrue(window.buttons["Start Learning"].exists) }
        }
    }

    /// A word still extends a selection, but the empty margin returns to normal reading.
    func testReadingClickOutsideClearsSelection() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", UUID().uuidString, "-ApplePersistenceIgnoreState", "YES", "-AkaruiStartPage", "Reading",
                               "-AkaruiOpenReadingText", "akarui:hiragana-011", "-reading.textSize", "18"]
        app.launch()
        defer { app.terminate() }
        let window = app.windows.firstMatch
        let words = window.descendants(matching: .any)
        let milk = words["reading.word.62"].firstMatch
        let request = words["reading.word.71"].firstMatch
        XCTAssertTrue(milk.waitForExistence(timeout: 30))
        let point = milk.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.5))
        point.click(forDuration: 0.7, thenDragTo: point.withOffset(CGVector(dx: 1, dy: 0)))
        let clear = window.buttons["Clear Selection"].firstMatch
        XCTAssertTrue(clear.waitForExistence(timeout: 5))
        request.click()
        XCTAssertTrue(window.staticTexts["Some milk too, please."].firstMatch.waitForExistence(timeout: 5))
        let margin = window.coordinate(withNormalizedOffset: CGVector(dx: 0.98, dy: 0.4))
        margin.click()
        XCTAssertTrue(clear.waitForNonExistence(timeout: 5))
        request.click()
        let details = app.staticTexts["kudasai"].firstMatch
        XCTAssertTrue(details.waitForExistence(timeout: 5))
        margin.click()
        XCTAssertTrue(details.waitForNonExistence(timeout: 5))
        capture(window, "reading-after-outside-click")
    }

    func testWordPopoverFitsTheLoadedMeaning() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", UUID().uuidString, "-ApplePersistenceIgnoreState", "YES",
                               "-AkaruiStartPage", "Reading", "-AkaruiOpenReadingText", "aozora:048061"]
        app.launch()
        defer { app.terminate() }
        let window = app.windows.firstMatch
        let word = window.buttons["reading.word.3"].firstMatch
        XCTAssertTrue(word.waitForExistence(timeout: 30))
        word.click()
        let meaning = app.staticTexts["time; season; period"].firstMatch
        XCTAssertTrue(meaning.waitForExistence(timeout: 8))
        let popover = app.popovers.firstMatch
        XCTAssertTrue(popover.waitForExistence(timeout: 3))
        let lastLine = app.staticTexts["Noun"].firstMatch
        XCTAssertTrue(lastLine.waitForExistence(timeout: 3))
        XCTAssertGreaterThanOrEqual(popover.frame.maxY - lastLine.frame.maxY, 12)
        capture(popover, "reading-word-bottom-inset")
        window.coordinate(withNormalizedOffset: CGVector(dx: 0.98, dy: 0.4)).click()
        XCTAssertTrue(popover.waitForNonExistence(timeout: 3))
        window.typeKey("1", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Start Learning"].waitForExistence(timeout: 5))
        XCTAssertTrue(word.waitForNonExistence(timeout: 3))
        window.typeKey("3", modifierFlags: .command)
        XCTAssertTrue(word.waitForExistence(timeout: 5))
        XCTAssertTrue(word.isHittable)
        capture(window, "reading-return-to-document")
        window.typeKey("[", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Find a Text"].waitForExistence(timeout: 5))
    }

    func testChangingScriptsBetweenCardsAndLessons() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "library-\(UUID().uuidString)"]
        app.launch()
        defer { app.terminate() }

        let window = app.windows.firstMatch
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 40))
        window.typeKey("4", modifierFlags: .command)
        XCTAssertTrue(window.buttons["あ, not studied yet"].waitForExistence(timeout: 15))
        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["日, not studied yet"].waitForExistence(timeout: 15))
        window.buttons["Hiragana"].click()
        verifyFirstRows(in: window, vowels: "あいうえお", next: "か")
        capture(window, "hiragana-cards")

        window.typeKey("2", modifierFlags: .command)
        let firstRow = window.links.matching(NSPredicate(format: "label CONTAINS %@", "あ い う え お")).firstMatch
        XCTAssertTrue(firstRow.waitForExistence(timeout: 10))
        XCTAssertTrue(firstRow.label.contains("0 of 5 learned"))
        XCTAssertTrue(window.descendants(matching: .any)["New Lesson"].firstMatch.isEnabled)
        let ka = window.links.matching(NSPredicate(format: "label BEGINSWITH %@", "Ka + Ga,")).firstMatch
        XCTAssertTrue(ka.label.contains("0 of 10 learned"))
        capture(window, "hiragana-lessons")

        window.buttons["Katakana"].click()
        let katakana = window.links.matching(NSPredicate(format: "label CONTAINS %@", "ア イ ウ エ オ")).firstMatch
        XCTAssertTrue(katakana.waitForExistence(timeout: 5))
        XCTAssertTrue(window.descendants(matching: .any)["New Lesson"].firstMatch.isEnabled)
        window.buttons["path.stage.6"].click()
        let combination = window.links.matching(NSPredicate(format: "label CONTAINS %@", "キャ キュ キョ")).firstMatch
        XCTAssertTrue(combination.waitForExistence(timeout: 5))
        capture(window, "katakana-lessons")

        window.typeKey("4", modifierFlags: .command)
        XCTAssertTrue(window.buttons["あ, not studied yet"].waitForExistence(timeout: 8))
        XCTAssertTrue(window.buttons["Hiragana"].isSelected)
        XCTAssertFalse(window.buttons["My Path"].exists)
        window.buttons["Katakana"].click()
        verifyFirstRows(in: window, vowels: "アイウエオ", next: "カ")
        capture(window, "katakana-cards")
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Kanji"].waitForExistence(timeout: 5))
        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["path.stage.5"].waitForExistence(timeout: 5))
        XCTAssertTrue(window.descendants(matching: .any)["New Lesson"].firstMatch.exists)
        capture(window, "kanji-lessons")
    }

    /// The five categories stay centred below the fixed title, with no second filter row.
    func testStableLessonHeaderWithAndWithoutAnimations() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "script-switch-\(UUID().uuidString)"]
        app.launch()
        defer { app.terminate() }
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 40))
        let originalAnimations = setAnimations(true, in: app)
        defer { if originalAnimations { setAnimations(true, in: app) } }
        let window = app.windows.firstMatch
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Kanji"].waitForExistence(timeout: 10))
        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["path.stage.5"].waitForExistence(timeout: 10))
        let title = window.toolbars.firstMatch.staticTexts["Lessons"]
        let titlePosition = title.frame
        let initialTop = window.buttons["Kanji"].frame.minY

        for animated in [true, false] {
            if !animated { setAnimations(false, in: app) }
            let route = [("Hiragana", "か き く け こ"), ("Kanji", "Count 1 to 5"),
                         ("Katakana", "カ キ ク ケ コ"), ("Hiragana", "か き く け こ")]
            for (script, content) in route {
                window.buttons[script].click()
                let lesson = window.links.matching(NSPredicate(format: "label CONTAINS %@", content)).firstMatch
                XCTAssertTrue(lesson.waitForExistence(timeout: 5))
                let first = window.buttons["My Path"].frame
                let last = window.buttons["Words"].frame
                XCTAssertEqual(title.frame.midX, titlePosition.midX, accuracy: 1)
                XCTAssertEqual(title.frame.midY, titlePosition.midY, accuracy: 1)
                XCTAssertEqual(first.midY, last.midY, accuracy: 1)
                XCTAssertEqual((first.minX + last.maxX) / 2, title.frame.midX, accuracy: 2, script)
                XCTAssertEqual(first.minY, initialTop, accuracy: 1)
                XCTAssertFalse(window.buttons["Kana group"].exists)
                XCTAssertFalse(window.buttons["JLPT level"].exists)
            }
            capture(window, animated ? "animated-hiragana" : "instant-hiragana")
            window.buttons["Kanji"].click()
            XCTAssertTrue(window.buttons["path.stage.5"].waitForExistence(timeout: 5))
        }

        window.buttons["Hiragana"].click()
        let family = window.links.matching(NSPredicate(format: "label BEGINSWITH %@", "Ha + Ba + Pa,")).firstMatch
        XCTAssertTrue(family.waitForExistence(timeout: 5))
        family.click()
        XCTAssertTrue(window.buttons["Start Lesson"].waitForExistence(timeout: 5))
        let starts = ["は", "ば", "ぱ"].map { symbol in
            window.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", symbol + ",")).firstMatch.frame
        }
        XCTAssertEqual(starts[0].minX, starts[1].minX, accuracy: 1)
        XCTAssertEqual(starts[0].minX, starts[2].minX, accuracy: 1)
        XCTAssertLessThan(starts[0].maxY, starts[1].minY)
        XCTAssertLessThan(starts[1].maxY, starts[2].minY)
        capture(window, "ha-ba-pa-lesson")
    }

    /// Resizing the actual window exercises AppKit's toolbar overflow behaviour.
    func testNarrowSidebarLayout() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "narrow-library-\(UUID().uuidString)", "-AppleInterfaceStyle", "Light"]
        app.launch()
        defer { app.terminate() }
        let window = app.windows.firstMatch
        XCTAssertTrue(window.buttons["Start Learning"].waitForExistence(timeout: 30))

        func resize(to width: CGFloat) {
            let edge = window.coordinate(withNormalizedOffset: CGVector(dx: 1, dy: 0.5))
                .withOffset(CGVector(dx: -1, dy: 0))
            edge.click(forDuration: 0.12, thenDragTo: edge.withOffset(CGVector(dx: width - window.frame.width, dy: 0)))
        }

        let originalWidth = window.frame.width
        defer { resize(to: originalWidth) }
        setAnimations(false, in: app)
        if originalWidth < 832 { resize(to: 960) }
        if window.toolbars.buttons["Show Sidebar"].exists { window.toolbars.buttons["Show Sidebar"].click() }
        resize(to: 720)
        XCTAssertLessThan(window.frame.width, 740)
        XCTAssertTrue(window.toolbars.buttons["Show Sidebar"].waitForExistence(timeout: 4))
        capture(window, "narrow-learn")
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["My Path"].waitForExistence(timeout: 5))
        capture(window, "narrow-lessons")
        window.typeKey("4", modifierFlags: .command)
        XCTAssertTrue(window.buttons["あ, not studied yet"].waitForExistence(timeout: 5))
        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["N5"].waitForExistence(timeout: 8))
        capture(window, "narrow-cards")
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        XCTAssertTrue(window.textFields.firstMatch.waitForExistence(timeout: 5))
        let toolbar = window.toolbars.firstMatch
        let title = toolbar.staticTexts["Cards"]
        XCTAssertLessThan(toolbar.buttons["Start Exam"].frame.maxX, title.frame.minX)
        XCTAssertGreaterThan(window.textFields.firstMatch.frame.minX, title.frame.maxX)
        capture(window, "narrow-search")
    }

    /// The search itself is global. Its results are not necessarily eligible for
    /// an exam in the current alphabet or level, even when there are visible tiles.
    func testExamInTheTitleBarTracksTheVisibleSelection() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "exam-header-\(UUID().uuidString)", "-AkaruiStartPage", "Cards"]
        app.launch()
        defer { app.terminate() }

        let window = app.windows.firstMatch
        XCTAssertTrue(window.buttons["あ, not studied yet"].waitForExistence(timeout: 30))
        let toolbar = window.toolbars.firstMatch
        let start = toolbar.buttons["Start Exam"].firstMatch
        let title = toolbar.staticTexts["Cards"]
        let search = toolbar.buttons["Search"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 5))
        XCTAssertEqual(window.buttons.matching(identifier: "Start Exam").count, 1)
        XCTAssertTrue(start.isEnabled)
        XCTAssertLessThan(start.frame.maxX, title.frame.minX)
        XCTAssertLessThan(title.frame.maxX, search.frame.minX)
        XCTAssertEqual(start.frame.midY, search.frame.midY, accuracy: 2)
        let middle = title.frame.midX
        let first = window.buttons["Kanji"].frame
        let last = window.buttons["Show Saved"].frame
        if abs(first.midY - last.midY) < 1 {
            // The selected segment is inset 4pt from the glass; the icon includes its surround.
            XCTAssertEqual(middle, (first.minX - 4 + last.maxX) / 2, accuracy: 2)
        } else {
            XCTAssertEqual(middle, (first.minX + window.buttons["Words"].frame.maxX) / 2, accuracy: 2)
            XCTAssertEqual(middle, (window.buttons["All"].frame.minX - 4 + last.maxX) / 2, accuracy: 2)
        }
        capture(window, "cards-header")

        window.buttons["Strong"].click()
        XCTAssertTrue(window.buttons["あ, not studied yet"].waitForNonExistence(timeout: 5))
        XCTAssertFalse(start.isEnabled)
        window.buttons["All"].click()
        XCTAssertTrue(window.buttons["あ, not studied yet"].waitForExistence(timeout: 5))

        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let field = window.textFields.firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        field.typeText("水")
        XCTAssertTrue(window.buttons["水, not studied yet"].waitForExistence(timeout: 10))
        XCTAssertFalse(start.isEnabled)
        XCTAssertEqual(title.frame.midX, middle, accuracy: 2)
        XCTAssertGreaterThan(field.frame.minX, title.frame.maxX)
        capture(window, "cards-search-other-alphabet")

        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["N4"].waitForExistence(timeout: 5))
        window.buttons["N4"].click()
        // A category change keeps the active search. Clear it to examine the whole level.
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        XCTAssertEqual(field.value as? String, "水")
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(field.waitForNonExistence(timeout: 5))
        let ready = NSPredicate(format: "enabled == true")
        wait(for: [expectation(for: ready, evaluatedWith: start)], timeout: 5)
        start.click()
        let sheet = app.sheets.firstMatch
        XCTAssertTrue(sheet.staticTexts["Kanji · N4"].waitForExistence(timeout: 5))
        sheet.buttons["Cancel"].click()
        window.buttons["Katakana"].click()
        XCTAssertTrue(window.buttons["ア, not studied yet"].waitForExistence(timeout: 5))
        start.click()
        XCTAssertTrue(sheet.staticTexts["Katakana"].waitForExistence(timeout: 5))
    }

    /// The settings change crosses the engine bridge. Wait for the actual value, not just the click.
    @discardableResult
    private func setAnimations(_ enabled: Bool, in app: XCUIApplication) -> Bool {
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_Comma))
        let appearance = app.outlines.staticTexts["Appearance"].firstMatch
        XCTAssertTrue(appearance.waitForExistence(timeout: 5))
        appearance.click()
        let animations = app.switches["setting.appearance.usesAnimations"]
        XCTAssertTrue(animations.waitForExistence(timeout: 5))
        let previous = String(describing: animations.value ?? "") == "1"
        if previous != enabled {
            animations.click()
            let expectedValue = enabled ? "1" : "0"
            let changed = NSPredicate { element, _ in
                guard let toggle = element as? XCUIElement else { return false }
                return String(describing: toggle.value ?? "") == expectedValue
            }
            wait(for: [expectation(for: changed, evaluatedWith: animations)], timeout: 5)
        }
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_W))
        XCTAssertTrue(animations.waitForNonExistence(timeout: 5))
        return previous
    }

    private func verifyFirstRows(in window: XCUIElement, vowels: String, next: String) {
        let nextRow = window.buttons["\(next), not studied yet"]
        XCTAssertTrue(nextRow.waitForExistence(timeout: 10))
        XCTAssertTrue(window.staticTexts["A"].exists)
        XCTAssertTrue(window.staticTexts["Ka"].exists)
        let first = vowels.map { window.buttons["\($0), not studied yet"].frame }
        let origin = first[0]
        XCTAssertGreaterThan(origin.width, 40)
        for tile in first {
            XCTAssertEqual(tile.minY, origin.minY, accuracy: 1)
        }
        XCTAssertGreaterThan(nextRow.frame.minY, origin.maxY)
        XCTAssertEqual(nextRow.frame.minX, origin.minX, accuracy: 1)
    }

    private func capture(_ window: XCUIElement, _ name: String) {
        let screenshot = XCTAttachment(screenshot: window.screenshot())
        screenshot.name = name
        screenshot.lifetime = .keepAlways
        add(screenshot)
    }
}
