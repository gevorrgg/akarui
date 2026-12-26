import XCTest

/// A narrow screen must still fit the whole matching board after the per-character checks.
@MainActor
final class KanaRowUITests: XCTestCase {
    /// At accessibility sizes exercise names need a full line. Enlarging the
    /// controls must not move the lesson heading off the centre of the phone.
    func testLargeTextPracticeAndLessonHeader() throws {
        try XCTSkipUnless(UIDevice.current.userInterfaceIdiom == .phone)
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiFreshProgress", "-UIPreferredContentSizeCategoryName",
                               UIContentSizeCategory.accessibilityLarge.rawValue]
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].firstMatch.waitForExistence(timeout: 25))
        let tiles = ["Characters", "Words", "Handwriting", "Listening"].map { app.buttons[$0].firstMatch }
        for tile in tiles {
            XCTAssertTrue(tile.exists)
            XCTAssertEqual(tile.frame.width, tiles[0].frame.width, accuracy: 1)
            XCTAssertEqual(tile.frame.height, tiles[0].frame.height, accuracy: 1)
        }
        XCTAssertGreaterThan(tiles[1].frame.minY, tiles[0].frame.maxY)
        app.swipeUp()
        let practice = XCTAttachment(screenshot: app.screenshot())
        practice.name = "large-practice"
        practice.lifetime = .keepAlways
        add(practice)

        // Scrolling down minimises the native tab bar; reveal it before switching.
        app.swipeDown()
        let lessons = app.buttons["Lessons"].firstMatch
        XCTAssertTrue(lessons.waitForExistence(timeout: 5))
        lessons.tap()
        let addLesson = app.buttons["New Lesson"].firstMatch
        XCTAssertTrue(addLesson.waitForExistence(timeout: 8))
        let title = app.staticTexts["Lessons"].firstMatch
        let search = app.buttons["Search"].firstMatch
        XCTAssertEqual(title.frame.midX, app.frame.midX, accuracy: 2)
        XCTAssertLessThan(title.frame.maxX, search.frame.minX)
        XCTAssertLessThan(search.frame.maxX, addLesson.frame.minX)
        let header = XCTAttachment(screenshot: app.screenshot())
        header.name = "large-lessons"
        header.lifetime = .keepAlways
        add(header)
    }

    /// The phone keeps both the search and add buttons on its compact title line.
    func testCreateAndLaunchACombinedKanaLesson() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiFreshProgress"]
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30))
        app.buttons["Lessons"].firstMatch.tap()
        let firstRow = app.descendants(matching: .any).matching(NSPredicate(format: "label CONTAINS %@", "あ い う え お")).firstMatch
        XCTAssertTrue(firstRow.waitForExistence(timeout: 10))
        app.buttons["New Lesson"].firstMatch.tap()
        let name = app.textFields["lesson-name"].firstMatch
        XCTAssertTrue(name.waitForExistence(timeout: 5))
        name.tap()
        name.typeText("Practice")
        let symbols = app.descendants(matching: .any)["lesson-symbols"].firstMatch
        symbols.tap()
        symbols.typeText("きゃキャきゅきゃ")
        app.buttons["Save"].firstMatch.tap()
        let start = app.buttons["Start Lesson"].firstMatch
        XCTAssertTrue(start.waitForExistence(timeout: 10))
        for symbol in ["きゃ", "きゅ", "キャ"] {
            let tile = app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", symbol + ",")).firstMatch
            XCTAssertEqual(tile.exists, symbol != "キャ")
        }
        start.tap()
        XCTAssertTrue(app.staticTexts["きゃ"].firstMatch.waitForExistence(timeout: 10))
    }

    /// A phone uses menus, a wide display uses segments. Both should browse without visiting Learn.
    func testKanaRowsInCardsAndLessons() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiFreshProgress"]
        app.launch()

        func select(_ script: String) {
            let menu = app.buttons["Script"].firstMatch
            if menu.exists { menu.tap() }
            let choice = app.buttons[script].firstMatch
            XCTAssertTrue(choice.waitForExistence(timeout: 5))
            choice.tap()
        }

        func capture(_ name: String) {
            let screenshot = XCTAttachment(screenshot: app.screenshot())
            screenshot.name = name
            screenshot.lifetime = .keepAlways
            add(screenshot)
        }

        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30))
        app.buttons["Cards"].firstMatch.tap()
        XCTAssertTrue(app.buttons["あ, not studied yet"].firstMatch.waitForExistence(timeout: 10))
        select("Kanji")
        XCTAssertTrue(app.buttons["日, not studied yet"].firstMatch.waitForExistence(timeout: 10))
        select("Hiragana")
        let nextRow = app.buttons["か, not studied yet"].firstMatch
        XCTAssertTrue(nextRow.waitForExistence(timeout: 10))
        let first = app.buttons["あ, not studied yet"].firstMatch.frame
        let fifth = app.buttons["お, not studied yet"].firstMatch.frame
        XCTAssertEqual(first.minY, fifth.minY, accuracy: 1)
        XCTAssertLessThanOrEqual(fifth.maxX, app.frame.maxX)
        XCTAssertGreaterThan(nextRow.frame.minY, first.maxY)
        capture("phone-cards")

        app.buttons["Lessons"].firstMatch.tap()
        let labels = app.descendants(matching: .any)
        XCTAssertTrue(labels.matching(NSPredicate(format: "label CONTAINS %@", "あ い う え お")).firstMatch.waitForExistence(timeout: 10))
        XCTAssertTrue(app.buttons["New Lesson"].firstMatch.isEnabled)
        capture("phone-lessons")
        select("Katakana")
        XCTAssertTrue(labels.matching(NSPredicate(format: "label CONTAINS %@", "ア イ ウ エ オ")).firstMatch.waitForExistence(timeout: 10))
        XCTAssertTrue(app.buttons["New Lesson"].firstMatch.isEnabled)
        let family = labels.matching(NSPredicate(format: "label BEGINSWITH %@", "Ka + Ga,")).firstMatch
        XCTAssertTrue(family.waitForExistence(timeout: 5))
        family.tap()
        XCTAssertTrue(app.buttons["Start Lesson"].firstMatch.waitForExistence(timeout: 5))
        let tiles = ["カ", "コ", "ガ", "ゴ"].map { symbol in
            app.buttons.matching(NSPredicate(format: "label BEGINSWITH %@", symbol + ",")).firstMatch.frame
        }
        XCTAssertEqual(tiles[0].minY, tiles[1].minY, accuracy: 1)
        XCTAssertEqual(tiles[2].minY, tiles[3].minY, accuracy: 1)
        XCTAssertGreaterThan(tiles[2].minY, tiles[0].maxY)
        XCTAssertLessThanOrEqual(tiles[3].maxX, app.frame.maxX)
        capture("phone-family")
    }

    func testHiraganaChecksAndMatchingRows() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-AkaruiFreshProgress"]
        app.launch()

        func tap(_ label: String) {
            let button = app.buttons[label].firstMatch
            XCTAssertTrue(button.waitForExistence(timeout: 10), "Missing button: \(label)")
            button.tap()
        }

        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30))
        XCTAssertFalse(app.buttons["Skip kana and study kanji"].exists)
        XCTAssertTrue(app.buttons["I already know hiragana"].waitForExistence(timeout: 10))
        tap("Start Learning")

        let sounds = ["a", "i", "u", "e", "o"]
        for sound in sounds {
            tap("Got it")
            XCTAssertTrue(app.buttons["Hint"].waitForExistence(timeout: 10))
            tap("I don't know")
            tap("Continue")
            XCTAssertTrue(app.buttons["Check"].waitForExistence(timeout: 10))
            XCTAssertFalse(app.buttons["Hint"].exists)
            tap("I don't know")
            tap("Continue")
            XCTAssertTrue(app.staticTexts["Which sound is this?"].waitForExistence(timeout: 10))
            let alternatives = app.buttons.matching(NSPredicate(format: "label MATCHES %@", "[a-z]+"))
            XCTAssertEqual(alternatives.count, 4)
            tap(sound)
            tap("Continue")
        }

        XCTAssertTrue(app.staticTexts["Match each kana with its sound."].waitForExistence(timeout: 10))
        let board = XCTAttachment(screenshot: app.screenshot())
        board.name = "hiragana-board"
        board.lifetime = .keepAlways
        add(board)

        let left = ["あ", "い", "う", "え", "お"].map { app.buttons[$0].frame }.sorted { $0.minY < $1.minY }
        let right = sounds.map { app.buttons[$0].frame }.sorted { $0.minY < $1.minY }
        for (symbol, sound) in zip(left, right) {
            XCTAssertGreaterThan(symbol.width, 80)
            XCTAssertEqual(symbol.width, sound.width, accuracy: 1)
            XCTAssertEqual(symbol.minY, sound.minY, accuracy: 1)
            XCTAssertEqual(symbol.maxY, sound.maxY, accuracy: 1)
            XCTAssertEqual(sound.minX - symbol.maxX, 12, accuracy: 1)
        }
    }
}
