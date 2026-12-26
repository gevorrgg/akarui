import SwiftUI

/// How an option looks: as it is, chosen, right, wrong, or of no further interest.
enum OptionLook {
    case plain
    case chosen
    case right
    case wrong
    case dimmed

    /// How an option looks once the answer is judged: the solution green, a wrong choice red.
    static func after(isAnswered: Bool, value: String, chosen: Set<String>, solutions: Set<String>) -> OptionLook {
        let isChosen = chosen.contains(value)
        let isSolution = solutions.contains(value)

        if !isAnswered {
            return isChosen ? .chosen : .plain
        }

        if isSolution {
            return .right
        }

        if isChosen {
            return .wrong
        }

        return .dimmed
    }
}

/// One answer to tap. Japanese options are shown in the character typeface, larger. What each option
/// stands for appears only after a miss, to compare them.
struct OptionButton: View {
    @Environment(\.akarui) private var akarui
    @State private var isHovered = false
    let option: AnswerOption
    let look: OptionLook
    let isEnabled: Bool
    var fillsWidth = true
    var showsExplanation = false
    let choose: () -> Void

    private static let japaneseStyles: Set<String> = ["japanese", "kanji", "kana", "character", "word"]

    var body: some View {
        let shape = RoundedRectangle(cornerRadius: Radius.option, style: .continuous)
        let colors = lookColors

        Button(action: choose) {
            VStack(alignment: .leading, spacing: 4) {
                label

                if showsExplanation, let explanation = option.explanation {
                    MutedText(explanation, size: 13)
                }
            }
            .padding(.horizontal, 18)
            .padding(.vertical, 12)
            .frame(maxWidth: fillsWidth ? .infinity : nil, minHeight: akarui.isCompact ? 48 : 56, alignment: .leading)
            .background(shape.fill(colors.background))
            .overlay(shape.strokeBorder(colors.edge, lineWidth: 1.5))
            .contentShape(shape)
        }
        .buttonStyle(.plain)
        .disabled(!isEnabled)
        .opacity(look == .dimmed ? 0.55 : 1)
        .onHover { isInside in isHovered = isInside }
        .animation(akarui.animation(.easeOut(duration: 0.15)), value: isHovered)
        .animation(akarui.animation(.easeOut(duration: 0.2)), value: look)
    }

    @ViewBuilder private var label: some View {
        let isJapanese = Self.japaneseStyles.contains(option.style)

        if isJapanese {
            Text(option.label).font(akarui.characterFont(size: 26)).foregroundStyle(akarui.colors.ink)
        } else {
            Text(option.label).scaledFont(16).foregroundStyle(akarui.colors.ink)
        }
    }

    private var lookColors: (background: Color, edge: Color) {
        switch look {
        case .plain, .dimmed:
            let hoverTint = isHovered && isEnabled ? 0.07 : 0
            return (akarui.colors.surfaceTinted(by: hoverTint), akarui.colors.ghost)
        case .chosen:
            return (akarui.colors.accentSoft, akarui.colors.accent)
        case .right:
            return (akarui.colors.goodSoft, akarui.colors.good)
        case .wrong:
            return (akarui.colors.missedSoft, akarui.colors.missed)
        }
    }
}

/// Options in a list, or in a grid when they are short (single characters, kana).
struct OptionLayout<Content: View>: View {
    @Environment(\.dynamicTypeSize) private var typeSize
    let isGrid: Bool
    @ViewBuilder let content: Content

    var body: some View {
        if isGrid && !typeSize.isAccessibilitySize {
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 10), count: 2), spacing: 10) {
                content
            }
        } else {
            VStack(spacing: 10) {
                content
            }
        }
    }
}

struct ChoiceQuestionView: View {
    let context: QuestionContext
    let question: Question.Choice
    @State private var chosen: String?

    var body: some View {
        PromptView(context: context, prompt: shownPrompt)

        if let seconds = question.timeLimitSeconds {
            TimeBar(seconds: seconds, isRunning: !context.isAnswered) {
                context.answer(Answers.choice(nil))
            }
        }

        OptionLayout(isGrid: question.layout == "grid") {
            ForEach(Array(question.options.enumerated()), id: \.element.value) { position, option in
                OptionButton(option: option, look: look(of: option), isEnabled: !context.isAnswered, showsExplanation: context.isMissed) {
                    choose(option)
                }
                .keyboardShortcut(Self.shortcut(for: position), modifiers: [])
            }
        }
    }

    /// Once answered, some questions show more than they asked with (the word, its reading).
    private var shownPrompt: Prompt {
        guard context.isAnswered, let revealedPrompt = question.revealedPrompt else {
            return question.prompt
        }

        return revealedPrompt
    }

    private func look(of option: AnswerOption) -> OptionLook {
        let chosenValues: Set<String> = chosen.map { [$0] } ?? []
        return OptionLook.after(isAnswered: context.isAnswered, value: option.value, chosen: chosenValues, solutions: [question.solution])
    }

    private func choose(_ option: AnswerOption) {
        chosen = option.value
        context.answer(Answers.choice(option.value))
    }

    /// Keys 1 to 9 choose the options in order, for answering without the mouse.
    static func shortcut(for position: Int) -> KeyEquivalent {
        let digit = Character(String(min(position + 1, 9)))
        return KeyEquivalent(digit)
    }
}

/// A thin line that empties over the time allowed; when it is empty, the question counts as unanswered.
struct TimeBar: View {
    @Environment(\.akarui) private var akarui
    let seconds: Int
    let isRunning: Bool
    let timeUp: () -> Void
    @State private var remaining: Double = 1

    var body: some View {
        GeometryReader { geometry in
            ZStack(alignment: .leading) {
                Capsule().fill(akarui.colors.ghost)
                Capsule().fill(akarui.colors.accent).frame(width: geometry.size.width * remaining)
            }
        }
        .frame(height: 3)
        .task(id: isRunning) {
            await run()
        }
    }

    private func run() async {
        guard isRunning else {
            return
        }

        remaining = 1

        withAnimation(.linear(duration: Double(seconds))) {
            remaining = 0
        }

        try? await Task.sleep(for: .seconds(seconds))

        if !Task.isCancelled {
            timeUp()
        }
    }
}

/// Choose every answer that fits, then check.
struct SelectionQuestionView: View {
    let context: QuestionContext
    let question: Question.Selection
    @State private var selected: Set<String> = []

    var body: some View {
        PromptView(context: context, prompt: question.prompt)

        OptionLayout(isGrid: true) {
            ForEach(question.options) { option in
                let look = OptionLook.after(isAnswered: context.isAnswered, value: option.value, chosen: selected, solutions: Set(question.solutions))

                OptionButton(option: option, look: look, isEnabled: !context.isAnswered, showsExplanation: context.isMissed) {
                    toggle(option.value)
                }
            }
        }

        if !context.isAnswered {
            Button("Check") { context.answer(Answers.selection(Array(selected))) }
                .buttonStyle(.primary)
                .disabled(selected.isEmpty)
                .keyboardShortcut(.defaultAction)
        }
    }

    private func toggle(_ value: String) {
        if selected.contains(value) {
            selected.remove(value)
        } else {
            selected.insert(value)
        }
    }
}
