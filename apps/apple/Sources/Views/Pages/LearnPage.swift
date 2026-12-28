import SwiftUI

/// Continue the course or start a favourite exercise without changing the study plan.
struct LearnPage: View {
    @Environment(AppState.self) private var state
    @State private var home: Loaded<HomeState> = .loading
    @State private var lastLoad = PageFreshness()

    init(initial: HomeState? = nil) {
        if let initial { _home = State(initialValue: .ready(initial)) }
    }

    var body: some View {
        LoadedView(loaded: home) { shownHome in
            HomeContent(home: shownHome, didSavePractice: updatePractice)
                .task(id: reloadKey, priority: .background) { await prepareFirstVisits() }
        }
        #if os(iOS)
        .toolbar {
            if let activity = home.value?.activity {
                ToolbarItem(placement: .topBarLeading) {
                    StudyStreakButton(activity: activity)
                }
            }
        }
        #endif
        .task(id: reloadKey) {
            let requested = reloadKey
            guard !lastLoad.contains(requested) else { return }
            let updated = await Loaded.run { try await state.home() }
            guard !Task.isCancelled, requested == reloadKey else { return }
            if updated.value != nil { lastLoad.confirm(requested) }
            home = updated
        }
    }

    /// Only after Learn is on screen, make the usual first visits ready. Normal requests
    /// join these reads on the engine queue. A cancelled warm-up never assigns UI state;
    /// a failed one is retried with error reporting when the page is actually visited.
    private func prepareFirstVisits() async {
        let engine = state.engine
        let cards = CardQuery().browseRequest(script: state.libraryScript)
        if !Task.isCancelled, engine.libraryPages.preparedCards(cards) == nil {
            _ = try? await engine.cards(cards)
        }
        if !Task.isCancelled, engine.libraryPages.preparedLessons(["script": "path", "search": ""]) == nil {
            _ = try? await engine.lessons(script: "path")
        }
        let chart = StatisticsChoices().engineRequest
        if !Task.isCancelled, engine.libraryPages.preparedStatistics(chart) == nil {
            _ = try? await engine.statistics(chart)
        }
    }

    /// Saving shortcuts already returns the new tiles. Do not reload the course,
    /// exercise settings and session types just to redraw these four buttons.
    private func updatePractice(_ menu: PracticeMenu) {
        guard var refreshed = home.value else { return }
        refreshed.quickPractice = menu.pinned
        refreshed.quickPracticeLibrary = menu
        home = .ready(refreshed)
    }

    /// The home reloads when progress or settings change.
    private var reloadKey: String {
        let settingsKey = state.settings.map { "\($0.study)" } ?? ""
        return "\(state.progressVersion)|\(state.sessionTypesVersion)|\(state.marks.revision)|\(settingsKey)"
    }
}

#if os(iOS)
/// Keep the detailed history in Progress, with a direct way to reach it from Learn.
private struct StudyStreakButton: View {
    @Environment(Navigator.self) private var navigator
    let activity: ActivitySquares

    var body: some View {
        Button(action: navigator.showStudyDays) {
            HStack(spacing: 4) {
                Image(systemName: "flame.fill")
                    .foregroundStyle(activity.streakDays == 0 ? Color.secondary : Color.orange)
                Text(activity.streakDays.formatted())
                    .foregroundStyle(.primary)
                    .monospacedDigit()
            }
            .font(.callout.weight(.semibold))
            .lineLimit(1)
            .minimumScaleFactor(0.75)
            .frame(minWidth: 44, minHeight: 44)
            .contentShape(Rectangle())
        }
        .accessibilityIdentifier("Study streak")
        .accessibilityLabel(activity.streakText)
        .accessibilityHint("Show the study calendar in Progress")
    }
}
#endif

/// Keep the course and personal practice independent, even on opposite sides of a fold.
private struct HomeContent: View {
    @Environment(\.akarui) private var akarui
    let home: HomeState
    let didSavePractice: (PracticeMenu) -> Void
    @State private var editing = false

    var body: some View {
        FoldReader { fold in
            if let fold {
                FoldSplit(fold: fold) {
                    Page { course(compact: false) }
                } secondary: {
                    Page { practice(compact: false) }
                }
            } else {
                GeometryReader { geometry in
                    let sideBySide = geometry.size.width > 680 && geometry.size.height < 525
                    // Keep the daily goal above the tab bar on short phones. Larger
                    // Dynamic Type or long exercise names can still scroll naturally.
                    let compact = geometry.size.height < (sideBySide ? 400 : 590)
                    ScrollView {
                        let layout = sideBySide ? AnyLayout(HStackLayout(alignment: .top, spacing: 30)) : AnyLayout(VStackLayout(spacing: compact ? 14 : 22))
                        layout {
                            course(compact: compact)
                            practice(compact: compact)
                        }
                        .padding(.horizontal, 20)
                        .padding(.vertical, compact ? 6 : 14)
                        .frame(maxWidth: sideBySide ? 900 : 554)
                        .frame(maxWidth: .infinity, minHeight: geometry.size.height, alignment: .center)
                    }
                    .scrollBounceBehavior(.basedOnSize)
                }
            }
        }
        .background(akarui.colors.page)
        .toolbarHaze()
        .sheet(isPresented: $editing) { QuickPracticeEditor(menu: home.quickPracticeLibrary, didSave: didSavePractice) }
    }

    private func course(compact: Bool) -> some View {
        VStack(spacing: compact ? 5 : 9) {
            if !home.nextSymbol.isEmpty {
                JapaneseText(home.nextSymbol, size: compact ? 44 : 70, color: akarui.colors.ink)
                    .minimumScaleFactor(0.4)
                    .fixedSize(horizontal: false, vertical: true)
                    .contentTransition(.opacity)
            }
            Text(home.lessonName).font(.headline)
            if !home.lessonPreview.isEmpty {
                JapaneseText(home.lessonPreview, size: 21, color: akarui.colors.muted)
                    .multilineTextAlignment(.center)
            }
            ProgressView(value: home.lessonProgress).frame(maxWidth: 228)
                .accessibilityLabel("Lesson progress")
            MutedText(home.sessionText).monospacedDigit().multilineTextAlignment(.center)
            if home.hasReachedLimit {
                MutedText(home.limitText, size: 13).multilineTextAlignment(.center)
            }
            if home.canStartSession {
                LearningButton(hasStarted: home.hasStarted, practiceOnly: home.practiceOnly)
                    .padding(.top, 4)
            }
            if let kana = home.kanaToConfirm {
                KnownAlphabetButton(kana: kana)
            }
        }
        .frame(maxWidth: .infinity)
    }

    private func practice(compact: Bool) -> some View {
        VStack(alignment: .leading, spacing: compact ? 8 : 12) {
            HStack {
                Text("Quick Practice").font(.headline)
                Spacer()
                Button("Edit") { editing = true }.buttonStyle(.textAction)
                    .accessibilityIdentifier("Edit Quick Practice")
            }
            QuickPracticeGrid(pins: home.quickPractice)
            VStack(alignment: .leading, spacing: 7) {
                HStack(alignment: .firstTextBaseline) {
                    Text("Today").font(.headline)
                    Spacer()
                    Text(home.goalText).monospacedDigit().foregroundStyle(.secondary).multilineTextAlignment(.trailing)
                }
                ProgressView(value: home.goalProgress).accessibilityLabel("Today's goal")
                #if os(macOS)
                MutedText(home.today.text + " · " + home.activity.streakText, size: 13)
                #endif
            }
            .padding(.top, compact ? 2 : 8)
        }
    }
}

/// "I already know hiragana": marks the whole alphabet as known, once the learner has confirmed it.
private struct KnownAlphabetButton: View {
    @Environment(AppState.self) private var state
    let kana: KanaToConfirm
    @State private var isAsking = false

    var body: some View {
        Button(kana.buttonLabel) { isAsking = true }
            .multilineTextAlignment(.center)
            .buttonStyle(.plain)
            .foregroundStyle(.secondary)
            .alert(kana.title, isPresented: $isAsking) {
                Button(kana.confirmLabel) { Task { await markAlphabetAsKnown() } }
                Button("Cancel", role: .cancel) {}
            } message: {
                Text(kana.question)
            }
    }

    private func markAlphabetAsKnown() async {
        await state.attempt("Marking the alphabet as known") {
            _ = try await state.engine.send("kana.mark-known", ["script": .string(kana.script)])
            try await state.reloadAfterProgressChange()
        }
    }
}

/// Start the saved profile directly. Only Exercise Settings changes that preference.
private struct LearningButton: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var hovered = false
    let hasStarted: Bool
    let practiceOnly: Bool

    var body: some View {
        Button(practiceOnly ? "Extra Practice" : (hasStarted ? "Continue Learning" : "Start Learning")) {
            navigator.startSession(focus: practiceOnly ? SessionFocus(extraPractice: true) : nil)
        }
        .buttonStyle(.primary)
        .multilineTextAlignment(.center)
        .fixedSize(horizontal: false, vertical: true)
        .overlay {
            Capsule().fill(akarui.colors.onPrimaryFill.opacity(hovered ? 0.09 : 0))
                .allowsHitTesting(false)
        }
        .onHover { hovered = $0 }
        .animation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.12)), value: hovered)
        .keyboardShortcut(.defaultAction)
    }
}
