import XCTest

/// Every page on iPhone Duo in its three poses: closed (the outer display), open flat (the inner
/// display, as wide as a small iPad), and half open like a book, where the fold divides the screen.
/// The screenshots are kept with the results; with TEST_RUNNER_AKARUI_SHOTS set to a folder they are
/// also written there, to look at side by side. On a device without a hinge (or a simulator that
/// cannot turn it) every page is taken as the device is.
@MainActor
final class DuoLayoutUITests: XCTestCase {
    private var app: XCUIApplication!

    override func setUp() async throws {
        continueAfterFailure = true
        app = XCUIApplication()
        app.launchArguments = ["-AkaruiFreshProgress"]
    }

    func testEveryPageInEveryPose() throws {
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30), "The Learn page should open.")

        let hinge = XCUIDevice.shared.hinge
        // The simulator has a hinge but cannot turn it ("unsupported on this device").
        #if targetEnvironment(simulator)
        let canTurn = false
        #else
        let canTurn = hinge != nil
        #endif
        let poses: [(name: String, angle: CGFloat?)] = !canTurn ? [("as-is", nil)] : [("open", .pi), ("book", .pi * 0.6), ("closed", 0)]

        for pose in poses {
            if let angle = pose.angle {
                hinge?.angle = angle
                sleep(3)
            }

            // Upright and on its side: the closed phone is often held sideways to read.
            for orientation in [UIDeviceOrientation.portrait, .landscapeLeft] {
                XCUIDevice.shared.orientation = orientation
                sleep(2)
                let side = orientation == .portrait ? "portrait" : "landscape"

                for page in ["Learn", "Cards", "Lessons", "Reading", "Exercises", "Progress", "Settings"] {
                    guard show(page) else { continue }
                    sleep(3)
                    keep("\(pose.name)-\(side)-\(page.lowercased())")
                }
            }
        }

        XCUIDevice.shared.orientation = .portrait
    }

    /// The primary action stays visible without scrolling, even in a short window.
    func testLearnFitsWithoutScrolling() throws {
        app.launch()
        XCTAssertTrue(app.buttons["Start Learning"].waitForExistence(timeout: 30))
        defer { XCUIDevice.shared.orientation = .portrait }
        for orientation in [UIDeviceOrientation.portrait, .landscapeLeft] {
            XCUIDevice.shared.orientation = orientation
            XCTAssertTrue(app.staticTexts["Quick Practice"].firstMatch.waitForExistence(timeout: 5))
            let start = app.buttons["Start Learning"].firstMatch
            XCTAssertTrue(app.windows.firstMatch.frame.contains(start.frame))
            XCTAssertTrue(start.isHittable, "A floating tab bar must not cover the primary action.")
            XCTAssertTrue(app.buttons["Words"].firstMatch.exists)
            keep(orientation == .portrait ? "home-upright" : "home-landscape")
        }
    }

    /// Taps the page in the sidebar or the tab bar; on a narrow screen Reading and Exercises are
    /// buttons in Learn's bar instead, and open over it.
    private func show(_ page: String) -> Bool {
        let tab = app.tabBars.buttons[page].exists ? app.tabBars.buttons[page] : app.buttons[page].firstMatch
        if tab.exists && tab.isHittable {
            tab.tap()
            return true
        }

        if page == "Reading" || page == "Exercises" {
            let learn = app.buttons["Learn"].firstMatch
            if learn.exists { learn.tap() }
            let button = app.navigationBars.buttons[page]
            if button.waitForExistence(timeout: 2) {
                button.tap()
                return true
            }
        }

        return false
    }

    private func keep(_ name: String) {
        let screenshot = XCUIScreen.main.screenshot()
        let attachment = XCTAttachment(screenshot: screenshot)
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)

        if let folder = ProcessInfo.processInfo.environment["AKARUI_SHOTS"] {
            try? screenshot.pngRepresentation.write(to: URL(fileURLWithPath: folder).appendingPathComponent("\(name).png"))
        }

        // A page over Learn (Reading or Exercises on a narrow screen) is closed before the next page.
        let close = app.buttons["Close"].firstMatch
        if close.exists && close.isHittable {
            close.tap()
        }
    }
}
