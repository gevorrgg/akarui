import SwiftUI

/// A drawing that helps to remember a kanji, with the strokes of the kanji on top of it.
struct KanjiPictureView: View {
    @Environment(\.akarui) private var akarui
    let symbol: String
    let picture: PicturePresentation
    let size: CGFloat

    private static let outlineWidth: CGFloat = 1.4

    var body: some View {
        Canvas { context, canvasSize in
            let unit = canvasSize.width / DrawingMetrics.modelBox
            context.scaleBy(x: unit, y: unit)
            drawShapes(in: &context)
            drawKanji(in: &context)
        }
        .frame(width: size, height: size)
        .accessibilityElement()
        .accessibilityLabel("\(symbol). Picture: \(picture.hint)")
    }

    private func drawShapes(in context: inout GraphicsContext) {
        for shape in picture.shapes {
            let path = SvgPath.parse(shape.path)

            if shape.isFilled {
                context.fill(path, with: .color(akarui.colors.accentSoft))
            }

            context.stroke(path, with: .color(akarui.colors.accent), style: Self.roundPen(width: Self.outlineWidth))
        }
    }

    private func drawKanji(in context: inout GraphicsContext) {
        for stroke in picture.strokes {
            let pen = Self.roundPen(width: DrawingMetrics.modelStrokeWidth)
            context.stroke(SvgPath.parse(stroke), with: .color(akarui.colors.ink), style: pen)
        }
    }

    private static func roundPen(width: CGFloat) -> StrokeStyle {
        StrokeStyle(lineWidth: width, lineCap: .round, lineJoin: .round)
    }
}
