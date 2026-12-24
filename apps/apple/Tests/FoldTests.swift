import XCTest
@testable import Akarui_macOS

/// Which way a screen is split on iPhone Duo's inner display, from the fold the system reports.
final class FoldTests: XCTestCase {
    func testNoRegionMeansNoFold() {
        XCTAssertNil(Fold.across([]))
    }

    func testATallRegionIsAFoldFromTopToBottom() {
        let hinge = CGRect(x: 400, y: 0, width: 24, height: 900)

        XCTAssertEqual(Fold.across([hinge]), .vertical)
        XCTAssertEqual(Fold.vertical.splitAxes, .horizontal, "Parts go side by side.")
    }

    func testAWideRegionIsAFoldFromSideToSide() {
        let hinge = CGRect(x: 0, y: 500, width: 840, height: 24)

        XCTAssertEqual(Fold.across([hinge]), .horizontal)
        XCTAssertEqual(Fold.horizontal.splitAxes, .vertical, "Parts go one above the other.")
    }
}
