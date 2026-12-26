import SwiftUI

/// Type the answer. For readings, romaji become kana as they are typed (the engine converts them,
/// the same way on every platform), so a keyboard without Japanese input works too.
struct TypingQuestionView: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.revealInSession) private var revealInSession
    let context: QuestionContext
    let question: Question.Typing
    @State private var typed = ""
    @State private var kanaPreview = ""
    @FocusState private var isFocused: Bool

    private var wantsKana: Bool { question.input == "kana" || question.input == "reading" }

    var body: some View {
        PromptView(context: context, prompt: question.prompt)

        VStack(spacing: 10) {
            if !kanaPreview.isEmpty {
                JapaneseText(kanaPreview, size: 28)
            }

            AnswerField(placeholder: placeholder, text: $typed, isEnabled: !context.isAnswered, isRight: context.isRight, submit: submit)
                .focused($isFocused)

            if !context.isAnswered {
                Button("Check", action: submit)
                    .buttonStyle(.primary)
                    .disabled(typed.trimmingCharacters(in: .whitespaces).isEmpty)
            }
        }
        .frame(maxWidth: .infinity)
        .id(Self.answerArea)
        .onAppear { isFocused = true }
        .onChange(of: isFocused) { _, isNowFocused in
            if isNowFocused {
                revealAnswerArea()
            }
        }
        .onChange(of: context.isAnswered) { _, isAnswered in
            // The feedback appears below; the keyboard would hide it.
            if isAnswered {
                isFocused = false
            }
        }
        .task(id: typed) {
            await previewKana()
        }
    }

    private static let answerArea = "typing-answer"

    /// After the keyboard has come up, so that the field and Check stand above it.
    private func revealAnswerArea() {
        Task {
            try? await Task.sleep(for: .milliseconds(350))
            revealInSession(Self.answerArea)
        }
    }

    private var placeholder: String {
        wantsKana ? "Type the reading in romaji or kana" : "Type the answer"
    }

    private func previewKana() async {
        guard wantsKana, !typed.isEmpty else {
            kanaPreview = ""
            return
        }

        let request: [String: JSONValue] = ["text": .string(typed), "isFinished": .bool(false)]
        let converted = try? await context.state.engine.send("text.to-kana", request, as: TypedText.self)
        kanaPreview = converted?.kana ?? ""
    }

    private func submit() {
        let trimmed = typed.trimmingCharacters(in: .whitespaces)

        guard !trimmed.isEmpty else {
            return
        }

        Task {
            let answer = wantsKana ? await Self.finishedKana(trimmed, context: context) : trimmed
            context.answer(Answers.typing(answer))
        }
    }

    static func finishedKana(_ text: String, context: QuestionContext) async -> String {
        let request: [String: JSONValue] = ["text": .string(text), "isFinished": .bool(true)]
        let converted = try? await context.state.engine.send("text.to-kana", request, as: TypedText.self)

        return converted?.kana ?? text
    }
}

/// A large, centred text field in the app's own look, green once the answer in it was judged right.
struct AnswerField: View {
    @Environment(\.akarui) private var akarui
    let placeholder: String
    @Binding var text: String
    let isEnabled: Bool
    var isRight = false
    let submit: () -> Void

    var body: some View {
        TextField(placeholder, text: $text)
            .textFieldStyle(.plain)
            .scaledFont(22)
            .multilineTextAlignment(.center)
            .autocorrectionDisabled()
            #if os(iOS)
            .textInputAutocapitalization(.never)
            #endif
            .submitLabel(.done)
            .onSubmit(submit)
            .disabled(!isEnabled)
            .padding(.vertical, 12)
            .padding(.horizontal, 16)
            .background(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).fill(isRight ? akarui.colors.goodSoft : akarui.colors.surface))
            .overlay(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).strokeBorder(isRight ? akarui.colors.good : akarui.colors.ghost, lineWidth: 1))
    }
}

/// Quick Practice has a word goal but never runs a countdown.
struct WordSprintView: View {
    let context: QuestionContext
    let question: Question.WordSprint
    @State private var typed = ""
    @State private var found: [String] = []
    @State private var secondsLeft: Int?

    private var symbol: String { context.step.question?.symbol ?? "" }

    var body: some View {
        BigCharacter(symbol: symbol)
        let countdown = (secondsLeft ?? question.timeLimitSeconds).map { " · \($0)s" } ?? ""
        MutedText("\(found.count) of \(question.goalCount)\(countdown)")
            .monospacedDigit()

        AnswerField(placeholder: "A word with \(symbol), in kana or romaji", text: $typed, isEnabled: !context.isAnswered, submit: tryWord)

        WrappingRow(spacing: 12, lineSpacing: 8) {
            ForEach(found, id: \.self) { word in
                JapaneseText(word, size: 22)
            }
        }

        if !context.isAnswered {
            Button("That is all I know", action: finish).buttonStyle(.quiet)
        }

        Color.clear.frame(height: 0)
            .task(id: context.isAnswered) {
                await countDown()
            }
    }

    private func countDown() async {
        guard question.timeLimitSeconds != nil else { return }
        if secondsLeft == nil {
            secondsLeft = question.timeLimitSeconds
        }

        while (secondsLeft ?? 0) > 0, !context.isAnswered {
            try? await Task.sleep(for: .seconds(1))

            if Task.isCancelled {
                return
            }

            secondsLeft = (secondsLeft ?? 1) - 1
        }

        if !context.isAnswered {
            finish()
        }
    }

    private func tryWord() {
        let trimmed = typed.trimmingCharacters(in: .whitespaces)

        Task {
            let kana = await TypingQuestionView.finishedKana(trimmed, context: context)
            let match = question.acceptedWords.first { word in word.text == trimmed || word.reading == kana }
            let isNewWord = match.map { !found.contains($0.text) } ?? false

            if let match, isNewWord {
                found.append(match.text)
            }

            typed = ""

            if found.count >= question.goalCount {
                finish()
            }
        }
    }

    private func finish() {
        context.answer(Answers.wordSprint(found))
    }
}
