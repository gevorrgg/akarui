import SwiftUI
import XCTest
@testable import Akarui_macOS

/// Measure the same SwiftUI tiles used by both Apple apps, at the width of a small phone.
@MainActor
final class PairingLayoutTests: XCTestCase {
    func testBothTilesFitTheLongerLabelAtEqualWidths() {
        let meaning = "a place where many different kinds of trees grow"
        let left = NSView()
        let right = NSView()
        let row = PairingRow {
            BoardTile(fillsCell: true, tap: {}) { JapaneseText("森", size: 26) }
                .background(FrameProbe(view: left))
            BoardTile(fillsCell: true, tap: {}) { Text(meaning) }
                .background(FrameProbe(view: right))
        }
        .multilineTextAlignment(.center)
        .frame(width: 280)
        .fixedSize(horizontal: false, vertical: true)
        let board = NSHostingView(rootView: row)
        board.setFrameSize(board.fittingSize)
        board.layoutSubtreeIfNeeded()

        let first = left.convert(left.bounds, to: board)
        let second = right.convert(right.bounds, to: board)
        XCTAssertEqual(first.width, 134, accuracy: 1)
        XCTAssertEqual(second.width, first.width, accuracy: 1)
        XCTAssertEqual(second.minX - first.maxX, 12, accuracy: 1)
        XCTAssertEqual(first.minY, second.minY, accuracy: 1)
        XCTAssertEqual(first.maxY, second.maxY, accuracy: 1)

        // The meaning must have the same space as an unconstrained multiline label, plus padding.
        let label = NSHostingView(rootView: Text(meaning).frame(width: 106).fixedSize(horizontal: false, vertical: true))
        XCTAssertGreaterThan(second.height, 52)
        XCTAssertGreaterThanOrEqual(second.height + 1, label.fittingSize.height + 20)
    }
}

/// A background takes its host tile's final frame without affecting the proposed size.
private struct FrameProbe: NSViewRepresentable {
    let view: NSView
    func makeNSView(context: Context) -> NSView { view }
    func updateNSView(_ view: NSView, context: Context) {}
}
