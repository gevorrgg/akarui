import XCTest

/// Exercise the actual system bar. A drag is a UIKit gesture, not five sequential tab selections.
@MainActor
final class TabNavigationUITests: XCTestCase {
    private let application = XCUIApplication()
    private var tabs: XCUIElementQuery { application.tabBars.buttons }

    override func setUp() async throws {
        continueAfterFailure = false
        application.launchArguments = ["-AkaruiFreshProgress", "-AkaruiTestProgress", UUID().uuidString]
        application.launch()
        XCTAssertTrue(application.buttons["Start Learning"].waitForExistence(timeout: 20))
    }

    func testConfirmedSelectionsAndRepeatedVisits() throws {
        try requireCompactBar()
        let labels = ["Learn", "Lessons", "Reading", "Cards", "Profile"]
        for removed in ["Settings", "Progress", "Exercises"] { XCTAssertFalse(tabs[removed].exists) }
        let frames = labels.map { tabs[$0].firstMatch.frame.midX }
        XCTAssertEqual(frames.sorted(), frames)
        XCTAssertEqual(Set(frames).count, labels.count)
        for page in ["Profile", "Cards", "Lessons", "Learn", "Profile", "Cards", "Cards", "Reading", "Learn"] {
            tabs[page].firstMatch.tap()
            let selected = tabs[page].firstMatch
            XCTAssertTrue(selected.isSelected, page)
            switch page {
            case "Learn": XCTAssertTrue(application.buttons["Start Learning"].waitForExistence(timeout: 8))
            case "Profile": XCTAssertTrue(application.navigationBars["Profile"].waitForExistence(timeout: 8))
            case "Reading": XCTAssertTrue(application.buttons["Find a Text"].firstMatch.waitForExistence(timeout: 12))
            case "Cards": XCTAssertTrue(application.buttons["Show Saved"].firstMatch.waitForExistence(timeout: 8))
            case "Lessons": XCTAssertTrue(application.buttons["New Lesson"].firstMatch.waitForExistence(timeout: 8))
            default: XCTAssertTrue(application.navigationBars[page].firstMatch.waitForExistence(timeout: 8))
            }
        }
    }

    /// Record the intermediate colours from the simulator video, not just the state after lift.
    func testScrubbingLiquidGlass() throws {
        guard #available(iOS 26, *) else { throw XCTSkip("Requires Liquid Glass") }
        try requireCompactBar()
        try XCTSkipUnless(ProcessInfo.processInfo.environment["AKARUI_SCRUB"] == "1",
                          "Run this gesture audit with a simulator screen recording.")
        let learn = center("Learn")
        let lessons = center("Lessons")
        let cards = center("Cards")
        let profile = center("Profile")
        drag(from: learn, to: lessons)
        drag(from: lessons, to: cards)
        drag(from: cards, to: learn)
        drag(from: learn, to: profile)
        drag(from: profile, to: learn)
        drag(from: learn, to: learn.withOffset(CGVector(dx: (lessons.screenPoint.x - learn.screenPoint.x) / 2, dy: 0)))
        learn.tap()
        drag(from: learn, to: learn.withOffset(CGVector(dx: 100, dy: -225)))
        learn.tap()
        for destination in [lessons, center("Reading"), cards, profile, learn] {
            destination.tap()
        }
        XCTAssertTrue(tabs["Learn"].firstMatch.isSelected)
        cards.tap()
        application.swipeUp()
        application.swipeDown()
    }

    /// Real native presses: once lifted, neither a preview nor a full page may remain.
    /// This also exercises restoration of the selected category and the Cards query.
    func testWordHoldAcrossLibraryVisits() throws {
        try requireCompactBar()
        tabs["Cards"].firstMatch.tap()
        selectWords()
        let search = application.buttons["Search"].firstMatch
        XCTAssertTrue(search.waitForExistence(timeout: 8))
        search.tap()
        let field = application.textFields["Writing, reading or meaning"].firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 8))
        field.typeText("utsukushii\n")
        let row = application.buttons["word.entry.美しい"].firstMatch
        try checkHoldAndRelease(row)
        tabs["Lessons"].firstMatch.tap()
        selectWords()
        let lesson = application.descendants(matching: .any)["lesson.topic-words-greetings"].firstMatch
        XCTAssertTrue(lesson.waitForExistence(timeout: 10))
        lesson.tap()
        let greeting = application.buttons.matching(NSPredicate(format: "identifier BEGINSWITH 'lesson.word.'")).firstMatch
        try checkHoldAndRelease(greeting)
        greeting.tap()
        XCTAssertTrue(application.buttons["Practise Word"].firstMatch.waitForExistence(timeout: 8))
        tabs["Cards"].firstMatch.tap()
        XCTAssertTrue(row.waitForExistence(timeout: 8))
        if !field.exists { search.tap() }
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        XCTAssertEqual(field.value as? String, "utsukushii")
        row.tap()
        XCTAssertTrue(application.buttons["Practise Word"].firstMatch.waitForExistence(timeout: 8))
    }

    private func selectWords() {
        let menu = application.buttons["Script"].firstMatch
        if menu.waitForExistence(timeout: 4) { menu.tap() }
        let words = application.buttons["Words"].firstMatch
        XCTAssertTrue(words.waitForExistence(timeout: 8))
        words.tap()
    }

    private func checkHoldAndRelease(_ button: XCUIElement) throws {
        XCTAssertTrue(button.waitForExistence(timeout: 10))
        let center = button.coordinate(withNormalizedOffset: CGVector(dx: 0.35, dy: 0.5))
        let originalY = button.frame.midY
        center.press(forDuration: 1.1)
        XCTAssertTrue(button.isHittable)
        XCTAssertFalse(application.buttons["Open Card"].exists)
        XCTAssertFalse(application.buttons["Practise Word"].exists)
        XCTAssertEqual(button.frame.midY, originalY, accuracy: 1)
        center.press(forDuration: 0.7, thenDragTo: center.withOffset(CGVector(dx: 170, dy: 0)))
        XCTAssertFalse(application.buttons["Practise Word"].exists)
    }

    private func requireCompactBar() throws {
        try XCTSkipUnless(UIDevice.current.userInterfaceIdiom == .phone && application.frame.width < 600,
                          "This test covers the compact bottom bar.")
    }

    private func center(_ name: String) -> XCUICoordinate {
        let frame = tabs[name].firstMatch.frame
        return application.coordinate(withNormalizedOffset: .zero)
            .withOffset(CGVector(dx: frame.midX, dy: frame.midY))
    }

    private func drag(from start: XCUICoordinate, to finish: XCUICoordinate) {
        start.press(forDuration: 0.42, thenDragTo: finish,
                    withVelocity: XCUIGestureVelocity(rawValue: 145), thenHoldForDuration: 0.35)
    }
}
