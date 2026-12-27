import SwiftUI

/// Write the character. The engine sets the mode (guided or free) from the settings and the card.
struct DrawingQuestionView: View {
    let context: QuestionContext
    let question: Question.Drawing
    @State private var drawing: DrawingState?
    @State private var isStudying = false

    var body: some View {
        PromptView(context: context, prompt: question.prompt)

        // A stack, not a Group: a Group passes its modifiers on to its children, and before the
        // drawing has arrived there is none, so the task that asks for it would never start.
        VStack {
            if let drawing {
                if isStudying {
                    BigCharacter(symbol: drawing.symbol)
                } else {
                    DrawingPad(drawing: drawing, isLocked: context.isAnswered, isRight: context.isRight) { judgedDrawing in
                        context.answer(Answers.drawing(judgedDrawing))
                    }
                }
            } else if question.studyMilliseconds == nil {
                WritingPaper()
            }
        }
        .frame(maxWidth: .infinity)
        .task(id: question) {
            await prepare()
        }
    }

    /// Some questions show the character for a moment first, then ask for it from memory.
    private func prepare() async {
        isStudying = question.studyMilliseconds != nil
        drawing = await context.state.attempt("Opening the writing pad") { try await context.state.engine.send("drawing.start", as: DrawingState.self) }

        guard let studyMilliseconds = question.studyMilliseconds else {
            return
        }

        try? await Task.sleep(for: .milliseconds(studyMilliseconds))
        isStudying = false
    }
}

/// The strokes play in an order with one mistake in it; tap the stroke that is out of place.
struct StrokeOrderQuestionView: View {
    let context: QuestionContext
    let basics: QuestionBasics
    let question: Question.StrokeOrder

    var body: some View {
        if let strokes = context.findStrokes(basics.symbol) {
            StrokeOrderBoard(context: context, strokes: strokes, question: question)
        }
    }
}

private struct StrokeOrderBoard: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let strokes: StrokePresentation
    let question: Question.StrokeOrder
    @State private var animation = StrokeOrderAnimation()
    @State private var paths: StrokePaths
    @State private var pathsInPlayOrder: StrokePaths

    init(context: QuestionContext, strokes: StrokePresentation, question: Question.StrokeOrder) {
        self.context = context
        self.strokes = strokes
        self.question = question

        let pathsInPlayOrder = question.shownOrder.map { strokes.paths[$0] }
        _paths = State(initialValue: StrokePaths(strokes.paths))
        _pathsInPlayOrder = State(initialValue: StrokePaths(pathsInPlayOrder))
    }

    var body: some View {
        VStack(spacing: 8) {
            FittingCanvas(preferredSize: akarui.canvasSize) { side in
                StrokeCanvas(paths: paths, scene: scene(), size: side)
                    .gesture(tapGesture(side: side), including: context.isAnswered ? .none : .all)
            }

            Button("Play again") { animation.play(pathsInPlayOrder, animates: akarui.usesAnimations) }
                .buttonStyle(.textAction)
        }
        .frame(maxWidth: .infinity)
        .onAppear { animation.play(pathsInPlayOrder, animates: akarui.usesAnimations) }
        .onDisappear { animation.stop() }
    }

    /// Once answered, the strokes that were swapped turn green when they were found, and red otherwise.
    private func scene() -> StrokeScene {
        let swappedStrokes = Set(question.swappedStrokes)
        let swappedColor = context.isRight ? akarui.colors.good : akarui.colors.missed

        let shownStrokes = question.shownOrder.enumerated().map { position, strokeIndex in
            let isSwapped = context.isAnswered && swappedStrokes.contains(strokeIndex)
            let color = isSwapped ? swappedColor : akarui.colors.ink
            let progress = position < animation.progress.count ? animation.progress[position] : 1

            return ModelStroke(index: strokeIndex, color: color, width: DrawingMetrics.inkWidth, progress: progress)
        }

        return StrokeScene(strokes: shownStrokes)
    }

    private func tapGesture(side: CGFloat) -> some Gesture {
        SpatialTapGesture().onEnded { tap in
            let unit = DrawingMetrics.modelBox / side
            let nearest = Self.findNearestStroke(strokes, x: tap.location.x * unit, y: tap.location.y * unit)

            if let nearest {
                context.answer(Answers.strokeOrder(nearest))
            }
        }
    }

    /// The stroke whose line passes closest to the tap, if any is near enough to mean it.
    private static func findNearestStroke(_ strokes: StrokePresentation, x: Double, y: Double) -> Int? {
        var nearestIndex: Int?
        var nearestDistance = Double.greatestFiniteMagnitude

        for (index, points) in strokes.points.enumerated() {
            for point in points {
                let distance = hypot(point.x - x, point.y - y)

                if distance < nearestDistance {
                    nearestDistance = distance
                    nearestIndex = index
                }
            }
        }

        let isNearEnough = nearestDistance < 9
        return isNearEnough ? nearestIndex : nil
    }
}

/// Recall the card, then say honestly which rows you remembered.
struct CardRecallView: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let basics: QuestionBasics
    let question: Question.CardRecall
    @State private var isRevealed = false
    @State private var remembered: Set<String> = []

    var body: some View {
        if isRevealed {
            revealedCard
        } else {
            BigCharacter(symbol: basics.symbol)
            Button("Show the card") { reveal() }
                .buttonStyle(.primary)
                .keyboardShortcut(.space, modifiers: [])
        }
    }

    @ViewBuilder private var revealedCard: some View {
        if let card = context.findCard(basics.symbol) {
            CharacterCard(card: card, speak: context.speak)
        } else {
            BigCharacter(symbol: basics.symbol)
        }

        MutedText("Which did you remember?")

        WrappingRow(spacing: 8, lineSpacing: 8) {
            ForEach(question.rows, id: \.self) { row in
                rowChip(row)
            }
        }

        if !context.isAnswered {
            Button("Done", action: finish)
                .buttonStyle(.primary)
                .keyboardShortcut(.defaultAction)
        }
    }

    private func rowChip(_ row: String) -> some View {
        let isRemembered = remembered.contains(row)

        return Button {
            toggle(row)
        } label: {
            Label(row, systemImage: isRemembered ? "checkmark" : "circle")
                .scaledFont(15, weight: isRemembered ? .semibold : .regular)
                .foregroundStyle(akarui.colors.ink)
                .padding(.horizontal, 14)
                .padding(.vertical, 8)
                .hoverHighlight(radius: Radius.control, isChosen: isRemembered)
                .overlay(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
        }
        .buttonStyle(.plain)
        .disabled(context.isAnswered)
    }

    private func reveal() {
        withAnimation(akarui.animation()) { isRevealed = true }
    }

    private func toggle(_ row: String) {
        if remembered.contains(row) {
            remembered.remove(row)
        } else {
            remembered.insert(row)
        }
    }

    private func finish() {
        var answer: [String: Bool] = [:]

        for row in question.rows {
            answer[row] = remembered.contains(row)
        }

        context.answer(Answers.cardRecall(answer))
    }
}

/// One line of the card may be false: find it, or say that all are right.
struct ProofreadingView: View {
    @Environment(\.akarui) private var akarui
    let context: QuestionContext
    let question: Question.Proofreading
    @State private var chosen: String?

    private static let none = "none"

    var body: some View {
        BigCharacter(symbol: context.step.question?.symbol ?? "")

        VStack(spacing: 10) {
            ForEach(question.rows, id: \.row) { row in
                let option = AnswerOption(value: row.row, label: row.text, style: "japanese")
                OptionButton(option: option, look: look(of: row.row), isEnabled: !context.isAnswered) { choose(row.row) }
            }

            let allRight = AnswerOption(value: Self.none, label: "All of it is right")
            OptionButton(option: allRight, look: look(of: Self.none), isEnabled: !context.isAnswered) { choose(Self.none) }
        }

        if context.isMissed, question.falseRow != nil {
            MutedText("Right: \(question.correctText)")
        }
    }

    private func look(of value: String) -> OptionLook {
        let chosenValues: Set<String> = chosen.map { [$0] } ?? []
        let solution = question.falseRow ?? Self.none

        return OptionLook.after(isAnswered: context.isAnswered, value: value, chosen: chosenValues, solutions: [solution])
    }

    private func choose(_ value: String) {
        chosen = value
        context.answer(Answers.proofreading(value))
    }
}

extension AnswerOption {
    /// An option made by the app itself rather than by the engine.
    init(value: String, label: String, style: String = "text") {
        self.init(value: value, label: label, explanation: nil, style: style, symbol: nil, trap: nil)
    }
}
