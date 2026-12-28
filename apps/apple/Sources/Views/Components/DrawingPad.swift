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

    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var playback = StrokeOrderAnimation()
    @State private var replaying = false
    @State private var practisingAgain = false
    @State private var rejected: [StrokePoint] = []
    @State private var accepted: [Bool] = []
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
                    .accessibilityElement(children: .ignore)
                    .accessibilityIdentifier("Writing pad")
                    .accessibilityLabel("Writing pad")
                    .accessibilityHint(drawing.isFreehand ? "Write the character, then check it." : "Write each stroke in order.")
            }

            if !message.isEmpty, !isLocked {
                MutedText(message).multilineTextAlignment(.center)
            }

            if !isLocked {
                tools.disabled(isBusy)
            } else {
                HStack(spacing: 14) {
                    Button("Replay Strokes", systemImage: "play.circle") {
                        replaying = true
                        playback.play(paths, animates: akarui.usesAnimations && !reduceMotion)
                    }
                    Button("Try Again") { practisingAgain = true }
                }.buttonStyle(.textAction)
                if replaying {
                    Button("Show My Writing") { playback.stop(); replaying = false }.buttonStyle(.textAction)
                }
            }
        }
        .onDisappear { playback.stop() }
        .sheet(isPresented: $practisingAgain) {
            // Practice in a separate pad. The submitted grade (including an exam miss) stays final.
            NavigationStack {
                ScrollView {
                    PracticePad(symbol: drawing.symbol)
                        .padding()
                        .frame(maxWidth: .infinity)
                }
                    .scrollBounceBehavior(.basedOnSize)
                    .navigationTitle("Writing practice")
                    .toolbar {
                        ToolbarItem(placement: .confirmationAction) {
                            Button("Done") { practisingAgain = false }.keyboardShortcut(.cancelAction)
                        }
                    }
            }
            #if os(macOS)
            .frame(minWidth: 320, idealWidth: 420, maxWidth: 510, minHeight: 300, idealHeight: 460, maxHeight: 500)
            #endif
        }
    }

    // Writing

    /// Every point the finger passes, in the 109-unit box; a stroke ends when the finger lifts.
    private func writingGesture(side: CGFloat) -> some Gesture {
        DragGesture(minimumDistance: 0, coordinateSpace: .local)
            .onChanged { gesture in
                let point = toModelPoint(gesture.location, side: side)
                if liveStroke.isEmpty { rejected = [] }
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
            hintIndex = nil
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
        guard !isDisabled else { return }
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
            withAnimation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.14))) {
                drawnCount = verdict.drawnCount
                nextStrokeIndex = verdict.nextStrokeIndex
            }
        } else {
            rejected = points
        }

        if let finishedDrawing = verdict.finishedDrawing {
            await finish(finishedDrawing)
        }
    }

    private func checkFreehand() async {
        guard !isDisabled, !freehandStrokes.isEmpty else { return }
        isBusy = true
        defer { isBusy = false }

        let strokes = JSONValue.array(freehandStrokes.map(Self.pointsToJson))

        let result = await state.attempt("Checking the character") {
            try await state.engine.send("drawing.check", ["strokes": strokes], as: FreehandResult.self)
        }

        guard let result else {
            return
        }

        accepted = result.acceptedStrokes
        await finish(result.drawing)
    }

    private func showHint() async {
        guard !isDisabled, drawing.allowsHints else { return }
        isBusy = true
        defer { isBusy = false }
        let arguments: [String: JSONValue] = ["freehandStrokeCount": JSONValue(freehandStrokes.count)]
        let hint = await state.attempt("Showing a hint") { try await state.engine.send("drawing.hint", arguments, as: HintResult.self) }
        hintIndex = hint?.hintStrokeIndex
    }

    private func undoGuidedStroke() async {
        guard !isDisabled, drawnCount > 0 else { return }
        isBusy = true
        defer { isBusy = false }
        guard let result = await state.attempt("Undoing stroke", {
            try await state.engine.send("drawing.undo", as: RestartResult.self)
        }) else { return }
        nextStrokeIndex = result.nextStrokeIndex
        drawnCount = max(0, drawnCount - 1)
        hintIndex = nil
        rejected = []
        message = ""
    }

    private func startOver() async {
        guard !isBusy, !isLocked else { return }
        // Freehand ink lives here, not in the judge. Clearing it must not erase
        // the cost of a hint the learner deliberately requested.
        if drawing.isFreehand {
            freehandStrokes = []
            hintIndex = nil
            return
        }
        isBusy = true
        defer { isBusy = false }
        let restarted = await state.attempt("Starting over") { try await state.engine.send("drawing.restart", as: RestartResult.self) }

        guard let result = restarted else {
            return
        }

        accepted = []
        rejected = []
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
        let hasInk = drawing.isFreehand ? !freehandStrokes.isEmpty : drawnCount > 0
        let canClear = hasInk || hintIndex != nil || !rejected.isEmpty

        return VStack(spacing: 8) {
            if !isFinished {
                WrappingRow(spacing: 8, lineSpacing: 4) {
                    Button("Undo", action: undoStroke)
                        .disabled(!hasInk)
                        .opacity(hasInk ? 1 : 0.4)
                        .keyboardShortcut("z", modifiers: .command)
                    Button("Clear") { Task { await startOver() } }
                        .disabled(!canClear)
                        .opacity(canClear ? 1 : 0.4)
                    if drawing.allowsHints {
                        Button("Hint") { Task { await showHint() } }
                    }
                }
                .buttonStyle(.textAction)
            } else if drawing.isPractice {
                Button("Again") { Task { await startOver() } }
                    .buttonStyle(.textAction)
            }

            if drawing.isFreehand && !isFinished {
                Button("Check") { Task { await checkFreehand() } }
                    .buttonStyle(.primary)
                    .disabled(!hasInk || isBusy)
            }
        }
    }

    private func undoStroke() {
        if drawing.isFreehand {
            _ = freehandStrokes.popLast()
            hintIndex = nil
        } else {
            Task { await undoGuidedStroke() }
        }
    }

    // What the pad shows

    /// Ghosts to trace, what was written, a hint, and the model once judged.
    private func createScene() -> StrokeScene {
        if replaying {
            let animated = playback.progress.enumerated().map { index, progress in
                ModelStroke(index: index, color: akarui.colors.accent, progress: progress)
            }
            return StrokeScene(showsGrid: false, strokes: animated)
        }
        // In a multi-part exam, checking one drawing is not feedback on the
        // entire answer. Do not flash its model or colour mistakes on dismissal.
        let isRevealed = isLocked || (isFinished && drawing.allowsHints)
        let inkColor = isRight ? akarui.colors.good : akarui.colors.ink
        let ghost = akarui.colors.ink.opacity(DrawingMetrics.ghostOpacity)
        var strokes: [ModelStroke] = []

        for (position, strokeIndex) in drawing.strokesToDraw.enumerated() {
            let isDrawn = !drawing.isFreehand && position < drawnCount

            if isDrawn {
                strokes.append(ModelStroke(index: strokeIndex, color: inkColor, width: DrawingMetrics.inkWidth))
            } else if isRevealed {
                strokes.append(ModelStroke(index: strokeIndex, color: akarui.colors.accent.opacity(0.34)))
            } else if drawing.isTraced {
                let next = strokeIndex == nextStrokeIndex
                strokes.append(ModelStroke(index: strokeIndex, color: next ? akarui.colors.accent.opacity(0.37) : ghost))
            }
        }

        if let hintIndex {
            strokes.append(ModelStroke(index: hintIndex, color: akarui.colors.accent, width: DrawingMetrics.inkWidth))
        }

        let ink = drawing.isFreehand ? freehandStrokes + [liveStroke] : [rejected, liveStroke]
        let visibleVerdicts = isRevealed ? accepted : []
        let colors = drawing.isFreehand ? visibleVerdicts.map { $0 ? inkColor : Color.red } : [Color.red.opacity(0.75), inkColor]

        return StrokeScene(
            showsGrid: drawing.showsGrid,
            strokes: strokes,
            ink: ink,
            inkColor: inkColor, lineColors: colors,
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
