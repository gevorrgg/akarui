import SwiftUI

/// What a question view needs: the app, the step with the cards, words and strokes it refers to,
/// the feedback once judged, and a way to answer once.
struct QuestionContext {
    let state: AppState
    let step: SessionStep
    let feedback: Feedback?
    let submit: (JSONValue) -> Void

    var isAnswered: Bool { feedback != nil }

    /// The answer was judged right: it turns green, and nothing else appears.
    var isRight: Bool { feedback?.isPassed ?? false }

    /// The answer was judged wrong: only then does the question explain itself.
    var isMissed: Bool { isAnswered && !isRight }

    func answer(_ answer: JSONValue) {
        if !isAnswered {
            submit(answer)
        }
    }

    func findCard(_ symbol: String) -> CardPresentation? { step.resources?.cards[symbol] }

    func findWord(_ text: String) -> WordPresentation? { step.resources?.words[text] }

    func findStrokes(_ symbol: String) -> StrokePresentation? { step.resources?.strokes[symbol] }

    func findComponentName(_ component: String) -> String { step.resources?.componentNames[component] ?? "" }

    @MainActor
    var speak: ((String) -> Void)? { state.speakIfAvailable }
}

/// Shows the question in the view for its kind.
struct QuestionHost: View {
    @Environment(AppState.self) private var state
    let step: SessionStep
    let session: SessionController

    var body: some View {
        if let question = step.question {
            questionView(question)
                .task(id: step) { speakIfItOpensWithSpeech(question) }
        }
    }

    private var context: QuestionContext {
        QuestionContext(state: state, step: step, feedback: session.feedback) { answer in
            Task { await session.answer(answer) }
        }
    }

    @ViewBuilder
    private func questionView(_ question: Question) -> some View {
        switch question.kind {
        case .choice(let choice): ChoiceQuestionView(context: context, question: choice)
        case .selection(let selection): SelectionQuestionView(context: context, question: selection)
        case .typing(let typing): TypingQuestionView(context: context, question: typing)
        case .wordSprint(let sprint): WordSprintView(context: context, question: sprint)
        case .drawing(let drawing): DrawingQuestionView(context: context, question: drawing)
        case .wordDrawing(let wordDrawing): WordDrawingView(context: context, question: wordDrawing)
        case .strokeOrder(let strokeOrder): StrokeOrderQuestionView(context: context, basics: question.basics, question: strokeOrder)
        case .cardRecall(let recall): CardRecallView(context: context, basics: question.basics, question: recall)
        case .proofreading(let proofreading): ProofreadingView(context: context, question: proofreading)
        case .pairing(let pairing): PairingView(context: context, question: pairing)
        case .tiles(let tiles): TilesView(context: context, question: tiles)
        case .passage(let passage): PassageView(context: context, question: passage)
        }
    }

    private func speakIfItOpensWithSpeech(_ question: Question) {
        let opensWithSpeech = question.basics.opensWithSpeech ?? false

        guard opensWithSpeech, let speech = question.basics.speech else {
            return
        }

        state.speak(speech)
    }
}
