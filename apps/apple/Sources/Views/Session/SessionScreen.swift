import SwiftUI

/// The most important screen: one step at a time, nothing else competing with it. The card or
/// question scrolls; the answer buttons and the feedback stay in reach at the bottom.
struct SessionScreen: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let request: StudyRequest
    @State private var session: SessionController?
    @Environment(\.scenePhase) private var scenePhase

    private static let contentWidth: CGFloat = 680

    var body: some View {
        VStack(spacing: 0) {
            SessionTopBar(
                progress: session?.feedback?.progress ?? session?.step?.progress,
                mark: session?.feedback?.mark ?? session?.step?.mark,
                close: close
            )

            if let session, let step = session.step {
                // Capture feedback with its step. A departing view remains alive during
                // the slide; observing the next step's cleared feedback there would
                // recreate a writing pad after the engine has closed that question.
                let feedback = session.feedback
                FoldReader { fold in
                    if let fold {
                        // On a folding display the question keeps one side and the answers and
                        // feedback the other, so the question stays in view while reading feedback.
                        FoldSplit(fold: fold) {
                            stepArea(session: session, step: step, feedback: feedback)
                        } secondary: {
                            ScrollView {
                                answerArea(session: session, step: step)
                                    .frame(maxWidth: .infinity, minHeight: 200)
                            }
                            .defaultScrollAnchor(.center)
                        }
                    } else {
                        VStack(spacing: 0) {
                            stepArea(session: session, step: step, feedback: feedback)
                            answerArea(session: session, step: step)
                        }
                    }
                }
            } else {
                CenteredMessage(text: "Getting ready…")
            }
        }
        .background(akarui.colors.page)
        .task(id: request.id) {
            let controller = SessionController(state: state)
            session = controller
            await controller.start(onlySymbols: request.onlySymbols, focus: request.focus)
        }
        .onDisappear { session?.stop() }
        .onChange(of: scenePhase) { if scenePhase == .background { session?.stop() } }
        .accessibilityAction(.escape, close)
        .onChange(of: navigator.endSessionRequests) { close() }
    }

    private func stepArea(session: SessionController, step: SessionStep, feedback: Feedback?) -> some View {
        ScrollViewReader { scroller in
            ScrollView {
                VStack(spacing: akarui.spacing) {
                    StepContent(session: session, step: step, feedback: feedback)
                }
            .frame(maxWidth: Self.contentWidth)
            .padding(.horizontal, 20)
            .padding(.vertical, 12)
            .frame(maxWidth: .infinity)
            .id(stepIdentity(step))
            .transition(stepTransition)
            }
            .scrollIndicators(.hidden)
            .scrollDismissesKeyboard(.interactively)
            .animation(akarui.animation(.easeOut(duration: 0.22)), value: stepIdentity(step))
            .environment(\.revealInSession, RevealInSession { id in
                withAnimation(akarui.animation(.easeOut(duration: 0.25))) {
                    scroller.scrollTo(id, anchor: .bottom)
                }
            })
        }
    }

    private func answerArea(session: SessionController, step: SessionStep) -> some View {
        AnswerBar(session: session, step: step)
            .frame(maxWidth: Self.contentWidth)
            .padding(.horizontal, 16)
            .padding(.vertical, 8)
            .frame(maxWidth: .infinity)
            .animation(akarui.animation(.easeOut(duration: 0.2)), value: session.feedback)
    }

    /// Every new step gets a fresh identity, so it slides in even when it looks like the last one.
    private func stepIdentity(_ step: SessionStep) -> String {
        let answeredCount = step.progress?.answeredCount ?? 0
        let questionTarget = step.question?.basics.wordText ?? step.question?.symbol
        let subject = questionTarget ?? step.card?.symbol ?? step.word?.text ?? ""
        return "\(step.kind)|\(step.introductionCheck ?? "")|\(answeredCount)|\(subject)|\(step.isRetry)"
    }

    private var stepTransition: AnyTransition {
        guard akarui.usesAnimations else {
            return .identity
        }

        let entering = AnyTransition.offset(x: 40).combined(with: .opacity)
        return .asymmetric(insertion: entering, removal: .opacity)
    }

    private func close() {
        session?.stop()
        Task {
            let summary = await session?.close()

            if summary == nil {
                navigator.closeSession()
            }
        }
    }
}

private struct SessionTopBar: View {
    @Environment(\.akarui) private var akarui
    let progress: StepProgress?
    let mark: CardMark?
    let close: () -> Void

    var body: some View {
        HStack(spacing: 8) {
            Button(action: close) {
                Image(systemName: "xmark")
                    .scaledFont(15, weight: .medium)
                    .foregroundStyle(akarui.colors.ink)
                    .frame(width: 40, height: 40)
                    .hoverHighlight(radius: 20)
            }
            .buttonStyle(.plain)
            .keyboardShortcut(.cancelAction)
            .accessibilityLabel("End the session")
            .help("End the session (Esc)")

            if let progress {
                ProgressLine(share: progress.share).frame(minWidth: 24)
                MutedText(progress.label, size: 13).monospacedDigit()
                    .lineLimit(1)
                    .dynamicTypeSize(...DynamicTypeSize.xxxLarge)
                    .minimumScaleFactor(0.55)
                    .layoutPriority(1)
                    .accessibilityIdentifier("Session progress")
            } else {
                Spacer()
            }
            if let mark { CardMarkButtons(mark: mark) }
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 6)
    }
}

/// A thin line that grows with the session.
private struct ProgressLine: View {
    @Environment(\.akarui) private var akarui
    let share: Double

    var body: some View {
        GeometryReader { geometry in
            let boundedShare = min(1, max(0, share))

            ZStack(alignment: .leading) {
                Capsule().fill(akarui.colors.ghost)
                Capsule().fill(akarui.colors.accent).frame(width: geometry.size.width * boundedShare)
            }
        }
        .frame(height: 3)
        .animation(akarui.animation(.easeOut(duration: 0.3)), value: share)
    }
}

private struct StepContent: View {
    @Environment(Navigator.self) private var navigator
    let session: SessionController
    let step: SessionStep
    let feedback: Feedback?

    var body: some View {
        if let label = step.label, !label.isEmpty {
            MutedText(label, size: 13).frame(maxWidth: .infinity)
        }

        if let title = step.title, !title.isEmpty {
            PageTitle(title).multilineTextAlignment(.center).frame(maxWidth: .infinity)
        }

        content
    }

    @ViewBuilder private var content: some View {
        if step.isIntroduction, let card = step.card {
            CharacterCard(card: card, speak: session.replayIntroduction)
                .task(id: step) { await session.introductionAppeared(step) }
        } else if step.isWordIntroduction, let word = step.word {
            WordCard(word: word, speak: session.replayIntroduction)
                .task(id: step) { await session.introductionAppeared(step) }
        } else if step.isQuestion {
            QuestionHost(step: step, session: session, feedback: feedback)
            if let feedback, !feedback.hidesMarkedTargets, !feedback.markedTargets.isEmpty {
                ReviewedTargets(targets: feedback.markedTargets)
            }
        } else if step.isSummary, let summary = step.summary {
            SummaryView(summary: summary)
        } else {
            Color.clear.onAppear { navigator.closeSession() }
        }
    }
}

/// The buttons under the step: they change with it, and give way to the feedback after an answer.
private struct AnswerBar: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let session: SessionController
    let step: SessionStep

    var body: some View {
        if let feedback = session.feedback {
            FeedbackPanel(feedback: feedback, speak: state.speakIfAvailable) { wasRight in
                Task { await session.goOn(wasRight: wasRight) }
            }
            .disabled(session.isBusy)
            .transition(.move(edge: .bottom).combined(with: .opacity))
        } else if step.isIntroduction || step.isWordIntroduction {
            CenteredFlowLayout(spacing: 12, lineSpacing: 8) {
                knownButton.buttonStyle(.quiet)
                Button("Got it") { Task { await session.goOn() } }
                    .buttonStyle(.primary)
                    .keyboardShortcut(.defaultAction)
            }
            .disabled(session.isBusy)
        } else if step.isQuestion {
            CenteredFlowLayout(spacing: 12, lineSpacing: 4) {
                if step.canMarkKnown { knownButton }
                Button("I don't know") { Task { await session.giveUp(step) } }
            }
            .buttonStyle(.textAction)
            .disabled(session.isBusy)
        } else if step.isSummary {
            Button("Done") { navigator.closeSession() }
                .buttonStyle(.primary)
                .keyboardShortcut(.defaultAction)
        }

        if let failure = session.failure {
            MutedText(failure, size: 13)
        }
    }

    private var knownButton: some View {
        Button("I know this already") { Task { await session.markAsKnown(step) } }
            .help("Mark this as known and skip it for the rest of this session")
    }
}

private struct SummaryView: View {
    @Environment(Navigator.self) private var navigator
    let summary: SessionSummary

    var body: some View {
        VStack(spacing: 14) {
            PageTitle(summary.exam == nil && !summary.isEmpty ? "Session Complete" : summary.title).multilineTextAlignment(.center)
            if let exam = summary.exam {
                ExamResults(exam: exam, duration: summary.durationText)
            } else if !summary.isEmpty && !summary.accuracyText.isEmpty {
                Text(summary.accuracyText).font(.largeTitle.bold()).monospacedDigit()
                Text(summary.title + " · " + summary.durationText).font(.headline)
            } else if !summary.isEmpty && !summary.durationText.isEmpty {
                MutedText(summary.durationText)
            }
            MutedText(summary.emptyText ?? summary.text).multilineTextAlignment(.center)

            SymbolGroup(title: "New", symbols: summary.newSymbols)
            WordGroup(title: "New words", words: summary.newWords)
            if summary.exam == nil {
                if summary.readableWordCount > 0 {
                    Text("\(summary.readableWordCount) more words you can now read")
                }
                SymbolGroup(title: "Needs more practice", symbols: summary.missedSymbols)
                WordGroup(title: "Words to revisit", words: summary.missedWords)
                if !summary.missedSymbols.isEmpty {
                    Button("Review Mistakes") { navigator.startSession(onlySymbols: summary.missedSymbols) }
                        .buttonStyle(.bordered)
                }
                if !summary.missedWords.isEmpty {
                    Button("Review Missed Words") { navigator.startSession(focus: SessionFocus(words: summary.missedWords)) }
                        .buttonStyle(.bordered)
                }
                if !summary.isEmpty {
                    if summary.canContinue {
                        Button("Continue Learning") { navigator.startSession() }
                            .buttonStyle(.bordered)
                            #if os(iOS)
                            .controlSize(.extraLarge)
                            #endif
                    }
                    ReadingSuggestion(summary: summary)
                }
            }

            if !summary.isQuick && !summary.categories.isEmpty {
                Heading("By kind of question")

                ForEach(summary.categories, id: \.category) { category in
                    MutedText("\(category.name): \(category.rightCount) of \(category.answerCount)")
                }
            }
        }
        .frame(maxWidth: .infinity)
        .padding(.top, 24)
    }
}

private struct SymbolGroup: View {
    @Environment(Navigator.self) private var navigator
    let title: String
    let symbols: [String]

    var body: some View {
        if !symbols.isEmpty {
            Heading(title)

            WrappingRow(spacing: 12, lineSpacing: 12) {
                ForEach(symbols, id: \.self) { symbol in
                    Button {
                        navigator.open(character: symbol)
                    } label: {
                        JapaneseText(symbol, size: 36).padding(6).hoverHighlight(radius: 12)
                    }
                    .buttonStyle(.plain)
                }
            }
        }
    }
}

/// Words under a heading. Nothing when there are none.
private struct WordGroup: View {
    let title: String
    let words: [String]

    var body: some View {
        if !words.isEmpty {
            Heading(title)

            WrappingRow(spacing: 18, lineSpacing: 12) {
                ForEach(words, id: \.self) { word in
                    JapaneseText(word, size: 24)
                }
            }
        }
    }
}

/// Lets a question bring its answer controls into view, for example above the keyboard.
struct RevealInSession {
    let reveal: (String) -> Void

    func callAsFunction(_ id: String) {
        reveal(id)
    }
}

extension EnvironmentValues {
    @Entry var revealInSession = RevealInSession { _ in }
}
