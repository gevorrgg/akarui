import Carbon
import XCTest

/// Measure actual AppKit toolbar frames, not the free space between toolbar buttons.
@MainActor
final class WindowLayoutUITests: XCTestCase {
    private let app = XCUIApplication()
    private var window: XCUIElement { app.windows.firstMatch }
    private var sidebar: XCUIElement { window.outlines.firstMatch }
    private var initialWidth: CGFloat = 0
    private var sidebarWidth: CGFloat = 0

    override func setUp() async throws {
        continueAfterFailure = false
        app.launchArguments = ["-AkaruiTestProgress", "layout-\(UUID().uuidString)"]
        app.launch()
        let action = window.buttons["Start Learning"].firstMatch
        XCTAssertTrue(action.waitForExistence(timeout: 35))
        initialWidth = window.frame.width
        if initialWidth < 832 { resize(to: 960) }
        if !sidebar.staticTexts["Learn"].exists { toggleSidebar() }
        XCTAssertTrue(sidebar.staticTexts["Learn"].waitForExistence(timeout: 5))
        // Independently measure the content axis using a centred action in the body.
        sidebarWidth = 2 * (action.frame.midX - window.frame.midX)
        XCTAssertGreaterThan(sidebarWidth, 100)
    }

    override func tearDown() async throws {
        if app.state == .runningForeground {
            if !sidebar.staticTexts["Learn"].exists { toggleSidebar() }
            if initialWidth > 0 { resize(to: initialWidth) }
        }
        app.terminate()
    }

    /// Exercise both sides of the hysteresis band, including a deliberate reveal,
    /// a second manual hide and a fresh crossing after the window is wide again.
    func testSidebarFollowsWindowUntilTheLearnerOverridesIt() {
        for width: CGFloat in [800, 813, 800] {
            resize(to: width)
            assertSidebar(visible: true)
        }
        for width: CGFloat in [799, 816, 786, 831] {
            resize(to: width)
            assertSidebar(visible: false)
        }
        resize(to: 832)
        assertSidebar(visible: true)
        resize(to: 720)
        assertSidebar(visible: false)
        capture("automatic-hide")
        toggleSidebar()
        assertSidebar(visible: true)
        for page in ["Lessons", "Cards"] {
            sidebar.staticTexts[page].click()
            XCTAssertTrue(sidebar.cells.containing(.staticText, identifier: page).firstMatch.isSelected)
            resize(to: page == "Lessons" ? 772 : 720)
            assertSidebar(visible: true)
            assertCentred(page)
            capture("manual-" + page.lowercased())
        }
        resize(to: 860)
        assertSidebar(visible: true)
        resize(to: 750)
        assertSidebar(visible: false)
        toggleSidebar()
        assertSidebar(visible: true)
        toggleSidebar()
        assertSidebar(visible: false)
        resize(to: 920)
        assertSidebar(visible: false)
        toggleSidebar()
        assertSidebar(visible: true)
        toggleSidebar()
        for width: CGFloat in [745, 1000] {
            resize(to: width)
            assertSidebar(visible: false)
            assertCentred("Cards", withoutSidebar: true)
        }
    }

    /// AppKit must save the user's last choice, never our temporary compact state.
    func testLaunchAtTheSavedNarrowWidthAndRememberManualHiding() {
        resize(to: 744)
        assertSidebar(visible: false)
        relaunch()
        XCTAssertLessThan(window.frame.width, 800)
        assertSidebar(visible: false)
        capture("narrow-launch")
        resize(to: 990)
        assertSidebar(visible: true)
        toggleSidebar()
        assertSidebar(visible: false)
        relaunch()
        assertSidebar(visible: false)
        resize(to: 766)
        resize(to: 920)
        assertSidebar(visible: false)
    }

    /// With a collapsed sidebar, the native toggle must return to the toolbar
    /// itself, not to the overflow menu beside the centred page title.
    func testStudyRestoresTheCompactToolbar() {
        resize(to: 750)
        assertSidebar(visible: false)
        window.buttons["Start Learning"].firstMatch.click()
        let end = window.buttons["End the session"].firstMatch
        XCTAssertTrue(end.waitForExistence(timeout: 10))
        XCTAssertFalse(window.toolbars.buttons["Show Sidebar"].exists)
        end.click()
        assertSidebar(visible: false)
        assertCentred("Learn", withoutSidebar: true)
    }

    /// The session owns the entire window. Reconcile the final width only
    /// after leaving it, without making navigation controls available in study.
    func testResizingDuringStudyWaitsForThePagesToReturn() {
        window.buttons["Start Learning"].firstMatch.click()
        let end = window.buttons["End the session"].firstMatch
        XCTAssertTrue(end.waitForExistence(timeout: 10))
        for width: CGFloat in [740, 850, 760] {
            resize(to: width)
            XCTAssertFalse(window.toolbars.buttons["Show Sidebar"].exists)
            XCTAssertFalse(window.toolbars.buttons["Hide Sidebar"].exists)
            XCTAssertTrue(end.exists)
        }
        end.click()
        assertSidebar(visible: false)
        assertCentred("Learn", withoutSidebar: true)
        resize(to: 900)
        assertSidebar(visible: true)
    }

    /// Use the same live grid and navigation path while both edges of the
    /// window cross the compact threshold. The test also exercises actual ⌘F.
    func testCardsKeepSearchSelectionScrollAndOpenCharacter() {
        window.typeKey("4", modifierFlags: .command)
        XCTAssertTrue(tile("あ").waitForExistence(timeout: 10))
        window.buttons["Katakana"].click()
        XCTAssertTrue(tile("ア").waitForExistence(timeout: 8))
        window.buttons["Not started"].click()
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let field = window.textFields.firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        field.typeText("カ")
        for width: CGFloat in [770, 910] {
            resize(to: width)
            assertSidebar(visible: width > 800)
            assertCentred("Cards", withoutSidebar: width < 800)
            XCTAssertEqual(field.value as? String, "カ")
            let exam = window.toolbars.buttons["Start Exam"].firstMatch
            let title = window.toolbars.staticTexts["Cards"]
            let toggle = window.toolbars.buttons[width > 800 ? "Hide Sidebar" : "Show Sidebar"]
            XCTAssertLessThanOrEqual(toggle.frame.maxX, exam.frame.minX)
            XCTAssertLessThan(exam.frame.maxX, title.frame.minX)
            XCTAssertLessThan(title.frame.maxX, field.frame.minX)
            capture("cards-search-\(Int(width))")
        }
        app.typeText("キ")
        XCTAssertEqual(field.value as? String, "カキ")
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(field.waitForNonExistence(timeout: 5))
        XCTAssertTrue(tile("ア").waitForExistence(timeout: 8))
        scrollTo("ガ")
        let top = tile("ガ").frame.minY
        resize(to: 750)
        assertSidebar(visible: false)
        XCTAssertEqual(tile("ガ").frame.minY, top, accuracy: 3)
        XCTAssertTrue(window.buttons["Not started"].isSelected)
        tile("ガ").click()
        let study = window.buttons["Study it now"].firstMatch
        XCTAssertTrue(study.waitForExistence(timeout: 6))
        resize(to: 950)
        assertSidebar(visible: true)
        XCTAssertTrue(study.exists)
        capture("open-card")
    }

    private func relaunch() {
        app.terminate()
        app.launch()
        XCTAssertTrue(window.buttons["Start Learning"].firstMatch.waitForExistence(timeout: 30))
    }

    private func assertSidebar(visible: Bool) {
        let toggle = window.toolbars.buttons[visible ? "Hide Sidebar" : "Show Sidebar"]
        XCTAssertTrue(toggle.waitForExistence(timeout: 4), "Unexpected sidebar state at \(window.frame.width) pt")
        XCTAssertEqual(sidebar.staticTexts["Learn"].exists, visible)
        if visible {
            let divider = window.descendants(matching: .splitter).firstMatch.frame
            XCTAssertEqual(divider.midX - window.frame.minX, sidebarWidth, accuracy: 2)
        }
    }

    func testCentredLibraryAndMainTitlesDuringLiveResize() {
        setLightAppearance()
        resize(to: 720)
        assertSidebar(visible: false)
        for (position, name) in ["Learn", "Lessons", "Reading", "Cards", "Profile"].enumerated() {
            window.typeKey(String(position + 1), modifierFlags: .command)
            assertCentred(name, withoutSidebar: true)
            capture("minimum-" + name.lowercased())
            if ["Lessons", "Cards", "Reading"].contains(name) {
                let search = window.toolbars.buttons["Search"]
                XCTAssertTrue(search.waitForExistence(timeout: 5))
                // AppKit adds its own hit padding to the 38-point glass circle.
                XCTAssertLessThanOrEqual(search.frame.width, 52)
                if name == "Lessons" {
                    XCTAssertEqual(window.toolbars.buttons["New Lesson"].label, "New Lesson")
                }
                search.click()
                let field = window.textFields.firstMatch
                XCTAssertTrue(field.waitForExistence(timeout: 5))
                assertCentred(name, withoutSidebar: true)
                XCTAssertGreaterThan(field.frame.minX, window.toolbars.staticTexts[name].frame.maxX)
                capture("search-" + name.lowercased())
                app.typeKey(.escape, modifierFlags: [])
                XCTAssertTrue(field.waitForNonExistence(timeout: 5))
            }
        }
    }

    func testSearchKeepsItsTextAndFocusAndCanUseTheWholeColumn() {
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["My Path"].waitForExistence(timeout: 8))
        resize(to: 1100)
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let field = window.textFields.firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        let focused = NSPredicate(format: "hasKeyboardFocus == true")
        wait(for: [expectation(for: focused, evaluatedWith: field)], timeout: 4)
        field.typeText("か")
        capture("typed-search")
        var previousWidth = field.frame.width
        for width: CGFloat in [1100, 840, 800, 720] {
            resize(to: width)
            assertSidebar(visible: width >= 800)
            assertCentred("Lessons", withoutSidebar: width < 800)
            if width >= 800 {
                XCTAssertLessThanOrEqual(field.frame.width, previousWidth + 1)
            } else {
                XCTAssertGreaterThan(field.frame.width, previousWidth)
            }
            XCTAssertEqual(field.value as? String, "か")
            previousWidth = field.frame.width
            capture("resize-\(Int(width))")
        }
        // Typing via the app, not the element, must still reach the focused field.
        app.typeText("き")
        XCTAssertEqual(field.value as? String, "かき")
        app.typeKey(.escape, modifierFlags: [])
        XCTAssertTrue(field.waitForNonExistence(timeout: 5))

        assertSidebar(visible: false)
        for (shortcut, title) in [("2", "Lessons"), ("4", "Cards"), ("3", "Reading")] {
            window.typeKey(shortcut, modifierFlags: .command)
            assertCentred(title, withoutSidebar: true)
            app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
            XCTAssertTrue(field.waitForExistence(timeout: 6))
            assertCentred(title, withoutSidebar: true)
            capture("full-column-" + title.lowercased())
            app.typeKey(.escape, modifierFlags: [])
        }
    }

    /// A wider sidebar can leave too little room even for the short search prompt.
    /// Moving the editor to a second line must not turn a resize into a dismissal.
    func testSearchSurvivesDraggingTheSidebarDivider() {
        resize(to: 720)
        assertSidebar(visible: false)
        toggleSidebar()
        assertSidebar(visible: true)
        window.typeKey("2", modifierFlags: .command)
        XCTAssertTrue(window.buttons["My Path"].waitForExistence(timeout: 8))
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_F))
        let field = window.textFields.firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        field.typeText("か")
        let initial = sidebarWidth
        defer { dragDivider(to: initial) }
        dragDivider(to: 348)
        XCTAssertGreaterThan(sidebarWidth, initial + 12)
        assertCentred("Lessons")
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        let title = window.toolbars.staticTexts["Lessons"]
        XCTAssertTrue(field.frame.minX > title.frame.maxX || field.frame.minY > title.frame.maxY)
        capture("wide-sidebar")
        app.typeText("き")
        XCTAssertEqual(field.value as? String, "かき")
        dragDivider(to: initial)
        app.typeText("く")
        XCTAssertEqual(field.value as? String, "かきく")
    }

    private func dragDivider(to width: CGFloat) {
        let divider = window.descendants(matching: .splitter).firstMatch
        let offset = divider.frame.midX - window.frame.minX
        if abs(offset - width) > 2 {
            let point = window.coordinate(withNormalizedOffset: CGVector(dx: 0, dy: 0.5))
                .withOffset(CGVector(dx: offset, dy: 0))
            point.click(forDuration: 0.12, thenDragTo: point.withOffset(CGVector(dx: width - offset, dy: 0)))
        }
        sidebarWidth = divider.frame.midX - window.frame.minX
    }

    /// The middle of each visible row is the middle of the column, even for three sounds.
    func testKanaUsesTheSameTilesAsKanji() {
        resize(to: 1100)
        window.typeKey("4", modifierFlags: .command)
        XCTAssertTrue(window.buttons["Kanji"].waitForExistence(timeout: 10))
        window.buttons["Kanji"].click()
        let sun = tile("日")
        XCTAssertTrue(sun.waitForExistence(timeout: 8))
        XCTAssertEqual(sun.frame.width, 72, accuracy: 1)
        XCTAssertEqual(sun.frame.height, 72, accuracy: 1)
        capture("kanji")
        window.buttons["Hiragana"].click()
        XCTAssertTrue(tile("あ").waitForExistence(timeout: 8))
        assertRow("A", first: "あ", last: "お")
        capture("hiragana")
        scrollTo("や")
        assertRow("Ya", first: "や", last: "よ")
        capture("short-row")
        scrollTo("が")
        assertRow("Ga", first: "が", last: "ご")
        capture("voiced")
        scrollTo("きゃ")
        assertRow("Kya", first: "きゃ", last: "きょ")
        capture("combined")
        window.buttons["Katakana"].click()
        XCTAssertTrue(tile("ア").waitForExistence(timeout: 8))
        assertRow("A", first: "ア", last: "オ")
        capture("katakana")
    }

    private func tile(_ symbol: String) -> XCUIElement {
        window.buttons["\(symbol), not studied yet"].firstMatch
    }

    private func scrollTo(_ symbol: String) {
        let target = tile(symbol)
        let viewport = window.frame.insetBy(dx: 50, dy: 180)
        for _ in 0..<20 {
            if target.exists && viewport.contains(CGPoint(x: target.frame.midX, y: target.frame.midY)) { return }
            window.scrollViews["cards.grid"].firstMatch.scroll(byDeltaX: 0, deltaY: -260)
        }
        XCTFail("Did not reach \(symbol)")
    }

    private func assertRow(_ label: String, first: String, last: String) {
        let left = tile(first).frame
        let right = tile(last).frame
        let heading = window.staticTexts[label].firstMatch.frame
        XCTAssertLessThan(heading.maxY, left.minY)
        XCTAssertEqual(heading.minX, left.minX, accuracy: 1)
        XCTAssertEqual(left.width, 72, accuracy: 1)
        XCTAssertEqual(left.height, 72, accuracy: 1)
        XCTAssertEqual(right.minY, left.minY, accuracy: 1)
        XCTAssertEqual((left.minX + right.maxX) / 2, window.frame.midX + sidebarWidth / 2, accuracy: 2)
    }

    private func assertCentred(_ name: String, withoutSidebar: Bool = false) {
        // AppKit exposes the same name as a sidebar value and a toolbar label.
        let title = window.toolbars.staticTexts.matching(NSPredicate(format: "label == %@", name)).element(boundBy: 0)
        XCTAssertTrue(title.waitForExistence(timeout: 8), name)
        let expected = window.frame.midX + (withoutSidebar ? 0 : sidebarWidth / 2)
        print("Layout \(name) width=\(window.frame.width) expected=\(expected) actual=\(title.frame.midX)")
        XCTAssertEqual(title.frame.midX, expected, accuracy: 2, name)
    }

    private func toggleSidebar() {
        let toggle = NSPredicate(format: "label IN {'Hide Sidebar', 'Show Sidebar'}")
        window.toolbars.buttons.matching(toggle).element(boundBy: 0).click()
    }

    private func resize(to width: CGFloat) {
        guard abs(window.frame.width - width) > 0.5 else { return }
        let edge = window.coordinate(withNormalizedOffset: CGVector(dx: 1, dy: 0.5))
            .withOffset(CGVector(dx: -1, dy: 0))
        edge.click(forDuration: 0.12, thenDragTo: edge.withOffset(CGVector(dx: width - window.frame.width, dy: 0)))
        XCTAssertEqual(window.frame.width, width, accuracy: 1)
    }

    private func setLightAppearance() {
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_Comma))
        let appearance = app.outlines.staticTexts["Appearance"].firstMatch
        XCTAssertTrue(appearance.waitForExistence(timeout: 5))
        appearance.click()
        let picker = app.popUpButtons["setting.appearance.colorMode"].firstMatch
        XCTAssertTrue(picker.waitForExistence(timeout: 5))
        picker.click()
        picker.menuItems["Light"].click()
        app.pressCommand(withKeyCode: UInt16(kVK_ANSI_W))
        XCTAssertTrue(picker.waitForNonExistence(timeout: 5))
    }

    private func capture(_ name: String) {
        let shot = XCTAttachment(screenshot: window.screenshot())
        shot.name = name
        shot.lifetime = .keepAlways
        add(shot)
    }
}
