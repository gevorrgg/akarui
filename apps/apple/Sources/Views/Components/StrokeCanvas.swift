import SwiftUI

/// One stroke of the reference drawing, as far as it is drawn (0 to 1).
struct ModelStroke: Equatable {
    let index: Int
    let color: Color
    var width: CGFloat = DrawingMetrics.modelStrokeWidth
    var progress: CGFloat = 1
}

/// Everything a stroke canvas shows, in the 109-unit box of KanjiVG.
struct StrokeScene {
    var showsGrid = true
    var strokes: [ModelStroke] = []
    var ink: [[StrokePoint]] = []
    var inkColor: Color = .primary
    var lineColors: [Color] = []
    var directionOf: [StrokePoint]?
    var directionColor: Color = .accentColor
    var numbers: [StrokeNumber] = []
    var numberColor: Color = .accentColor
}

/// The number of a stroke, written where KanjiVG places it.
struct StrokeNumber {
    let position: StrokePoint
    let label: String
}

/// The parsed strokes of one character, made once and kept while it is on screen.
struct StrokePaths {
    let paths: [Path]
    let lengths: [CGFloat]

    init(_ pathData: [String]) {
        paths = pathData.map(SvgPath.parse)
        lengths = paths.map(SvgPath.length)
    }

    /// The first part of a stroke, for drawing it as it is being written.
    func partOf(_ index: Int, progress: CGFloat) -> Path {
        guard paths.indices.contains(index) else {
            return Path()
        }

        if progress >= 1 {
            return paths[index]
        }

        return paths[index].trimmedPath(from: 0, to: progress)
    }
}

/// A square of writing paper with strokes on it, drawn from real stroke data. The rounded surface is
/// its frame; inside there is only the faint cross of writing paper.
struct StrokeCanvas: View {
    @Environment(\.akarui) private var akarui
    let paths: StrokePaths
    let scene: StrokeScene
    let size: CGFloat

    var body: some View {
        let shape = RoundedRectangle(cornerRadius: Radius.option, style: .continuous)

        Canvas { context, canvasSize in
            let unit = canvasSize.width / DrawingMetrics.modelBox
            context.scaleBy(x: unit, y: unit)
            draw(in: &context)
        }
        .frame(width: size, height: size)
        .background(shape.fill(akarui.colors.surface))
        .clipShape(shape)
        .overlay(shape.strokeBorder(akarui.colors.ghost, lineWidth: 1))
        .contentShape(shape)
    }

    private func draw(in context: inout GraphicsContext) {
        if scene.showsGrid {
            drawPaperCross(in: &context)
        }

        for stroke in scene.strokes {
            let part = paths.partOf(stroke.index, progress: stroke.progress)
            context.stroke(part, with: .color(stroke.color), style: Self.roundStroke(width: stroke.width))
        }

        for (index, line) in scene.ink.enumerated() {
            let color = scene.lineColors.indices.contains(index) ? scene.lineColors[index] : scene.inkColor
            Self.drawInk(line, color: color, in: &context)
        }

        if let direction = scene.directionOf {
            drawDirection(direction, in: &context)
        }

        for number in scene.numbers {
            // In the 109-unit model space, so it grows with the canvas rather than with the text size.
            let label = Text(number.label).font(.system(size: 7)).foregroundStyle(scene.numberColor)
            let position = CGPoint(x: number.position.x, y: number.position.y)
            context.draw(label, at: position, anchor: .bottomLeading)
        }
    }

    private func drawPaperCross(in context: inout GraphicsContext) {
        var cross = Path()
        cross.move(to: CGPoint(x: 54.5, y: 4))
        cross.addLine(to: CGPoint(x: 54.5, y: 105))
        cross.move(to: CGPoint(x: 4, y: 54.5))
        cross.addLine(to: CGPoint(x: 105, y: 54.5))

        context.stroke(cross, with: .color(akarui.colors.ghost), style: StrokeStyle(lineWidth: 0.5, dash: [4, 4]))
    }

    static func drawInk(_ points: [StrokePoint], color: Color, in context: inout GraphicsContext) {
        guard points.count >= 2 else {
            return
        }

        var path = Path()
        path.move(to: CGPoint(x: points[0].x, y: points[0].y))

        // A quadratic through neighbouring midpoints softens jitter. Judge the untouched samples.
        for index in 1..<(points.count - 1) {
            let point = points[index]
            let next = points[index + 1]
            let middle = CGPoint(x: (point.x + next.x) / 2, y: (point.y + next.y) / 2)
            path.addQuadCurve(to: middle, control: CGPoint(x: point.x, y: point.y))
        }
        if let last = points.last { path.addLine(to: CGPoint(x: last.x, y: last.y)) }

        context.stroke(path, with: .color(color), style: roundStroke(width: DrawingMetrics.inkWidth))
    }

    /// A dot where the next stroke starts and a small arrow the way it goes.
    private func drawDirection(_ points: [StrokePoint], in context: inout GraphicsContext) {
        guard let start = points.first else {
            return
        }

        let aheadIndex = min(points.count - 1, (points.count + 2) / 3)
        let ahead = points[aheadIndex]
        let angle = atan2(ahead.y - start.y, ahead.x - start.x)
        let startPoint = CGPoint(x: start.x, y: start.y)
        let color = GraphicsContext.Shading.color(scene.directionColor)

        let dot = Path(ellipseIn: CGRect(x: start.x - 3.2, y: start.y - 3.2, width: 6.4, height: 6.4))
        context.fill(dot, with: color)

        let tip = CGPoint(x: start.x + cos(angle) * 12, y: start.y + sin(angle) * 12)
        let wingAngle = 0.5
        let leftWing = CGPoint(x: tip.x - cos(angle - wingAngle) * 4, y: tip.y - sin(angle - wingAngle) * 4)
        let rightWing = CGPoint(x: tip.x - cos(angle + wingAngle) * 4, y: tip.y - sin(angle + wingAngle) * 4)

        var arrow = Path()
        arrow.move(to: startPoint)
        arrow.addLine(to: tip)
        arrow.move(to: leftWing)
        arrow.addLine(to: tip)
        arrow.addLine(to: rightWing)

        context.stroke(arrow, with: color, style: Self.roundStroke(width: 1.4))
    }

    private static func roundStroke(width: CGFloat) -> StrokeStyle {
        StrokeStyle(lineWidth: width, lineCap: .round, lineJoin: .round)
    }
}

/// Plays the strokes one after another at a calm, even speed, restarting whenever its key changes.
/// Without animations, all strokes are drawn at once.
@MainActor
@Observable
final class StrokeOrderAnimation {
    private(set) var progress: [CGFloat] = []
    @ObservationIgnored private var playing: Task<Void, Never>?

    func play(_ paths: StrokePaths, animates: Bool) {
        playing?.cancel()
        let strokeCount = paths.paths.count

        guard animates else {
            progress = Array(repeating: 1, count: strokeCount)
            return
        }

        progress = Array(repeating: 0, count: strokeCount)

        playing = Task { [weak self] in
            for index in 0..<strokeCount {
                let seconds = max(0.12, Double(paths.lengths[index]) * DrawingMetrics.strokeSecondsPerUnit)
                await self?.drawStroke(index, over: seconds)

                if Task.isCancelled {
                    return
                }
            }
        }
    }

    private func drawStroke(_ index: Int, over seconds: Double) async {
        let start = Date()

        while !Task.isCancelled {
            let elapsed = Date().timeIntervalSince(start)
            let share = min(1, elapsed / seconds)
            progress[index] = CGFloat(share)

            if share >= 1 {
                return
            }

            try? await Task.sleep(for: .milliseconds(16))
        }
    }

    func stop() {
        playing?.cancel()
    }
}

/// Gives a canvas the learner's chosen size, or less when there is less room: a narrow window,
/// Split View, a small iPhone or one half of iPhone Duo's inner display. Strokes are judged in the
/// 109-unit model box, so a smaller canvas changes nothing about how they are judged.
struct FittingCanvas<Content: View>: View {
    let preferredSize: CGFloat
    @ViewBuilder let content: (CGFloat) -> Content

    var body: some View {
        // Resolve the square before laying out the ink, so a large preferred size
        // cannot overflow a narrow screen or shrink after the first frame.
        Color.clear
            .aspectRatio(1, contentMode: .fit)
            .frame(maxWidth: preferredSize)
            .overlay {
                GeometryReader { bounds in
                    content(bounds.size.width)
                }
            }
            .frame(maxWidth: .infinity)
    }
}

/// Reserve the same sheet of paper while the engine prepares a drawing or the next kanji of a word.
struct WritingPaper: View {
    @Environment(\.akarui) private var akarui
    @Environment(AppState.self) private var state

    var body: some View {
        FittingCanvas(preferredSize: akarui.canvasSize) { side in
            let scene = StrokeScene(showsGrid: state.settings?.drawing.showsGrid ?? true)
            StrokeCanvas(paths: StrokePaths([]), scene: scene, size: side)
                .accessibilityHidden(true)
                .allowsHitTesting(false)
        }
    }
}
