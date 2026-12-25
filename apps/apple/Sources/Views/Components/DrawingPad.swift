import SwiftUI

/// Where the learner writes a character with a finger, a pencil or the mouse. In guided modes the
/// engine judges every stroke as it is written (its order, direction and shape, from real stroke
/// data); in free mode the whole character is judged at the end. The pad never judges by pixels.
struct DrawingPad: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui

    let drawing: DrawingState
    var isLocked = false
    /// Whether the drawing was judged right: it is then shown in green.
    var isRight = false
    var finished: ((JSONValue) async -> Void)?

    @State private var paths: StrokePaths
    @State private var drawnCount = 0
    @State private var nextStrokeIndex: Int?
    @State private var message = ""
    @State private var hintIndex: Int?
    @State private var isFinished = false
    @State private var isBusy = false
    @State private var freehandStrokes: [[StrokePoint]] = []
    @State private var liveStroke: [StrokePoint] = []

    init(drawing: DrawingState, isLocked: Bool = false, isRight: Bool = false, finished: ((JSONValue) async -> Void)? = nil) {
        self.drawing = drawing
        self.isLocked = isLocked
        self.isRight = isRight
        self.finished = finished
        _paths = State(initialValue: StrokePaths(drawing.strokes.paths))
        _nextStrokeIndex = State(initialValue: drawing.nextStrokeIndex)
    }

    private var isDisabled: Bool { isLocked || isFinished || isBusy }

    var body: some View {
        VStack(spacing: 10) {
            FittingCanvas(preferredSize: akarui.canvasSize) { side in
                StrokeCanvas(paths: paths, scene: createScene(), size: side)
                    .gesture(writingGesture(side: side), including: isDisabled ? .none : .all)
                    .accessibilityLabel("Writing pad")
                    .accessibilityHint(drawing.isFreehand ? "Write the character, then check it." : "Write each stroke in order.")
            }

            if !message.isEmpty, !isLocked {
                MutedText(message).multilineTextAlignment(.center)
            }

            if !isLocked {
                tools
            }
        }
    }

    // Writing

    /// Every point the finger passes, in the 109-unit box; a stroke ends when the finger lifts.
    private func writingGesture(side: CGFloat) -> some Gesture {
        DragGesture(minimumDistance: 0, coordinateSpace: .local)
            .onChanged { gesture in
                let point = toModelPoint(gesture.location, side: side)
                liveStroke.append(point)
            }
            .onEnded { _ in
                let points = liveStroke
                liveStroke = []
                finishStroke(points)
            }
    }

    private func finishStroke(_ points: [StrokePoint]) {
        guard points.count >= 2 else {
            return
        }

        if drawing.isFreehand {
            freehandStrokes.append(points)
            return
        }

        Task { await judgeStroke(points) }
    }

    private func toModelPoint(_ location: CGPoint, side: CGFloat) -> StrokePoint {
        let unit = DrawingMetrics.modelBox / side
        return StrokePoint(x: location.x * unit, y: location.y * unit)
    }

    // Asking the engine

    private func judgeStroke(_ points: [StrokePoint]) async {
        isBusy = true
        defer { isBusy = false }

        let verdict = await state.attempt("Checking the stroke") {
            try await state.engine.send("drawing.stroke", ["points": Self.pointsToJson(points)], as: StrokeVerdict.self)
        }

        guard let verdict else {
            return
        }

        message = verdict.message
        hintIndex = verdict.hintStrokeIndex

        if verdict.isAccepted {
            drawnCount = verdict.drawnCount
            nextStrokeIndex = verdict.nextStrokeIndex
        }

        if let finishedDrawing = verdict.finishedDrawing {
            await finish(finishedDrawing)
        }
    }

    private func checkFreehand() async {
        isBusy = true
        defer { isBusy = false }

        let strokes = JSONValue.array(freehandStrokes.map(Self.pointsToJson))

        let result = await state.attempt("Checking the character") {
            try await state.engine.send("drawing.check", ["strokes": strokes], as: FreehandResult.self)
        }

        guard let result else {
            return
        }

        await finish(result.drawing)
    }

    private func showHint() async {
        let arguments: [String: JSONValue] = ["freehandStrokeCount": JSONValue(freehandStrokes.count)]
        let hint = await state.attempt("Showing a hint") { try await state.engine.send("drawing.hint", arguments, as: HintResult.self) }
        hintIndex = hint?.hintStrokeIndex
    }

    private func startOver() async {
        let restarted = await state.attempt("Starting over") { try await state.engine.send("drawing.restart", as: RestartResult.self) }

        guard let result = restarted else {
            return
        }

        freehandStrokes = []
        drawnCount = 0
        hintIndex = nil
        message = ""
        isFinished = false
        nextStrokeIndex = result.nextStrokeIndex
    }

    private func finish(_ judgedDrawing: JSONValue) async {
        isFinished = true
        await finished?(judgedDrawing)
    }

    // Tools

    private var tools: some View {
        let isWritingFreely = drawing.isFreehand && !isFinished
        let canStartOver = drawing.isPractice || (drawing.isFreehand && isFinished)

        return HStack(spacing: 8) {
            if isWritingFreely {
                Button("Undo") { _ = freehandStrokes.popLast() }
                    .buttonStyle(.textAction)
                    .keyboardShortcut("z", modifiers: .command)
                Button("Clear") { freehandStrokes = [] }
                    .buttonStyle(.textAction)
            }

            if !isFinished {
                Button("Hint") { Task { await showHint() } }
                    .buttonStyle(.textAction)
            }

            if canStartOver {
                Button("Again") { Task { await startOver() } }
                    .buttonStyle(.textAction)
            }

            if isWritingFreely {
                Button("Check") { Task { await checkFreehand() } }
                    .buttonStyle(.primary)
                    .disabled(freehandStrokes.isEmpty || isBusy)
            }
        }
    }

    // What the pad shows

    /// Ghosts to trace, what was written, a hint, and the model once judged.
    private func createScene() -> StrokeScene {
        let isRevealed = isLocked || isFinished
        let inkColor = isRight ? akarui.colors.good : akarui.colors.ink
        let ghost = akarui.colors.ink.opacity(DrawingMetrics.ghostOpacity)
        var strokes: [ModelStroke] = []

        for (position, strokeIndex) in drawing.strokesToDraw.enumerated() {
            let isDrawn = !drawing.isFreehand && position < drawnCount

            if isDrawn {
                strokes.append(ModelStroke(index: strokeIndex, color: inkColor, width: DrawingMetrics.inkWidth))
            } else if isRevealed {
                strokes.append(ModelStroke(index: strokeIndex, color: akarui.colors.ink.opacity(0.55)))
            } else if drawing.isTraced {
                strokes.append(ModelStroke(index: strokeIndex, color: ghost))
            }
        }

        if let hintIndex {
            strokes.append(ModelStroke(index: hintIndex, color: akarui.colors.accent, width: DrawingMetrics.inkWidth))
        }

        let ink = drawing.isFreehand ? freehandStrokes + [liveStroke] : [liveStroke]

        return StrokeScene(
            showsGrid: drawing.showsGrid,
            strokes: strokes,
            ink: ink,
            inkColor: inkColor,
            directionOf: directionToShow(isRevealed: isRevealed),
            directionColor: akarui.colors.accent
        )
    }

    private func directionToShow(isRevealed: Bool) -> [StrokePoint]? {
        guard drawing.showsDirection, !isRevealed, let nextStrokeIndex else {
            return nil
        }

        guard drawing.strokes.points.indices.contains(nextStrokeIndex) else {
            return nil
        }

        return drawing.strokes.points[nextStrokeIndex]
    }

    private static func pointsToJson(_ points: [StrokePoint]) -> JSONValue {
        let jsonPoints = points.map { point -> JSONValue in
            .object(["x": .number(point.x), "y": .number(point.y)])
        }

        return .array(jsonPoints)
    }
}
