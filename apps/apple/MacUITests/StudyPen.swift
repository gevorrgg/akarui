import SwiftUI
import XCTest

/// Drive the real pad with XCTest drags. XCTest can only draw straight lines, so these are
/// approximations, not a test of handwriting accuracy. The protocol tests replay the curves.
@MainActor
struct StudyPen {
    private struct KanaFile: Decodable {
        let strokes: [String: [String]]
    }

    private let models: KanaFile

    init() throws {
        let bundle = Bundle(for: StudySessionWindowUITests.self)
        let file = try XCTUnwrap(bundle.url(forResource: "kana", withExtension: "json"))
        models = try JSONDecoder().decode(KanaFile.self, from: Data(contentsOf: file))
    }

    func write(_ symbol: String, on pad: XCUIElement, maximumStrokes: Int = .max) throws {
        func coordinate(_ point: CGPoint) -> XCUICoordinate {
            pad.coordinate(withNormalizedOffset: CGVector(dx: point.x / 109, dy: point.y / 109))
        }

        let strokes = try XCTUnwrap(models.strokes[symbol])
        for stroke in strokes.prefix(maximumStrokes) {
            let path = SvgPath.parse(stroke)
            let start = path.trimmedPath(from: 0, to: 0.01).cgPath.currentPoint
            let end = path.cgPath.currentPoint
            coordinate(start).click(forDuration: 0.1, thenDragTo: coordinate(end))
        }
    }
}
