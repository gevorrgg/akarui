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
        app.launchArguments = ["-AkaruiTestProgress", "sidebar-\(UUID().uuidString)"]
        app.launch()
        defer { app.terminate() }
        let window = app.windows.firstMatch
        XCTAssertTrue(window.buttons["Start Learning"].waitForExistence(timeout: 30))
        let sidebar = window.outlines.firstMatch
        let showSidebar = window.toolbars.buttons["Show Sidebar"]
        if showSidebar.exists { showSidebar.click() }
        XCTAssertTrue(sidebar.staticTexts["Learn"].waitForExistence(timeout: 5))
        let titles = ["Learn", "Lessons", "Cards", "Exercises", "Reading", "Progress"]
        let rows = titles.map { sidebar.staticTexts[$0].frame.midY }
        XCTAssertEqual(rows, rows.sorted())
        XCTAssertEqual(Set(rows).count, titles.count)

        for title in titles.dropFirst() + ["Learn"] {
            sidebar.staticTexts[title].click()
            let selected = sidebar.cells.containing(.staticText, identifier: title).firstMatch
            XCTAssertTrue(selected.isSelected, title)
            XCTAssertTrue(window.toolbars.firstMatch.staticTexts[title].waitForExistence(timeout: 8), title)
            if title == "Lessons" { XCTAssertTrue(window.buttons["New Lesson"].exists) }
            if title == "Cards" { XCTAssertTrue(window.buttons["Start Exam"].exists) }
            if title == "Learn" { XCTAssertTrue(window.buttons["Start Learning"].exists) }
        }
    }

    func testChangingScriptsBetweenCardsAndLessons() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiTestProgress", "library-\(UUID().uuidString)"]
        app.launch()
        defer { app.terminate() }

        let window = app.windows.firstMatch
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 40))
        window.typeKey("3", modifierFlags: .command)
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
        XCTAssertTrue(window.buttons["New Lesson"].isEnabled)
        let ka = window.links.matching(NSPredicate(format: "label BEGINSWITH %@", "Ka + Ga,")).firstMatch
        XCTAssertTrue(ka.label.contains("0 of 10 learned"))
        capture(window, "hiragana-lessons")

        window.buttons["Katakana"].click()
        let katakana = window.links.matching(NSPredicate(format: "label CONTAINS %@", "ア イ ウ エ オ")).firstMatch
        XCTAssertTrue(katakana.waitForExistence(timeout: 5))
        XCTAssertTrue(window.buttons["New Lesson"].isEnabled)
        window.buttons["Combined"].click()
        let combination = window.links.matching(NSPredicate(format: "label CONTAINS %@", "キャ キュ キョ")).firstMatch
        XCTAssertTrue(combination.waitForExistence(timeout: 5))
        capture(window, "katakana-lessons")

        window.typeKey("3", modifierFlags: .command)
        verifyFirstRows(in: window, vowels: "アイウエオ", next: "カ")
        capture(window, "katakana-cards")
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Kanji"].waitForExistence(timeout: 5))
        window.buttons["Kanji"].click()
        XCTAssertTrue(window.buttons["N5"].waitForExistence(timeout: 5))
        XCTAssertTrue(window.buttons["New Lesson"].exists)
        capture(window, "kanji-lessons")
    }

    /// A shorter kana group changes the horizontal position of the first control,
    /// but the entire visible group stays centred below the fixed title.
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
        XCTAssertTrue(window.buttons["N5"].waitForExistence(timeout: 10))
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
                let first = window.buttons["Kanji"].frame
                let last = window.buttons[script == "Kanji" ? "Advanced" : "Combined"].frame
                XCTAssertEqual(title.frame.midX, titlePosition.midX, accuracy: 1)
                XCTAssertEqual(title.frame.midY, titlePosition.midY, accuracy: 1)
                if abs(first.midY - last.midY) < 1 {
                    XCTAssertEqual((first.minX + last.maxX) / 2, title.frame.midX, accuracy: 2, script)
                    XCTAssertEqual(first.minY, initialTop, accuracy: 1)
                } else {
                    let scriptEnd = window.buttons["Katakana"].frame
                    let levelStart = window.buttons[script == "Kanji" ? "N5" : "Basic"].frame
                    XCTAssertEqual((first.minX + scriptEnd.maxX) / 2, title.frame.midX, accuracy: 2)
                    XCTAssertEqual((levelStart.minX + last.maxX) / 2, title.frame.midX, accuracy: 2)
                }
            }
            capture(window, animated ? "animated-hiragana" : "instant-hiragana")
            window.buttons["Kanji"].click()
            XCTAssertTrue(window.buttons["N5"].waitForExistence(timeout: 5))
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
        XCTAssertTrue(window.buttons["Basic"].waitForExistence(timeout: 5))
        capture(window, "narrow-lessons")
        window.typeKey("3", modifierFlags: .command)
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
        let filters = (window.buttons["Kanji"].frame.minX + window.buttons["Not started"].frame.maxX) / 2
        XCTAssertEqual(middle, filters, accuracy: 2)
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
        window.buttons["N4"].click()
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
