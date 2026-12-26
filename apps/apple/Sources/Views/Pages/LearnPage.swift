import SwiftUI

/// Continue the course or start a favourite exercise without changing the study plan.
struct LearnPage: View {
    @Environment(AppState.self) private var state
    @State private var home: Loaded<HomeState> = .loading

    var body: some View {
        LoadedView(loaded: home) { shownHome in
            HomeContent(home: shownHome, didSavePractice: updatePractice)
        }
        .task(id: reloadKey) {
            let updated = await Loaded.run { try await state.home() }
            if !Task.isCancelled { home = updated }
        }
    }

    /// Saving shortcuts already returns the new tiles. Do not reload the course,
    /// exercise settings and session types just to redraw these four buttons.
    private func updatePractice(_ pins: [PracticePin]) {
        guard var refreshed = home.value else { return }
        refreshed.quickPractice = pins
        home = .ready(refreshed)
    }

    /// The home reloads when progress or settings change.
    private var reloadKey: String {
        let settingsKey = state.settings.map { "\($0.study)" } ?? ""
        return "\(state.progressVersion)|\(state.sessionTypesVersion)|\(settingsKey)"
    }
}

/// Keep the course and personal practice independent, even on opposite sides of a fold.
private struct HomeContent: View {
    @Environment(\.akarui) private var akarui
    let home: HomeState
    let didSavePractice: ([PracticePin]) -> Void
    @State private var editing = false

    var body: some View {
        FoldReader { fold in
            if let fold {
                FoldSplit(fold: fold) {
                    Page { course(compact: false) }
                } secondary: {
                    Page { practice }
                }
            } else {
                GeometryReader { geometry in
                    let sideBySide = geometry.size.width > 680 && geometry.size.height < 525
                    // Leave room for the floating tab bar in landscape.
                    let compact = geometry.size.height < 400
                    ScrollView {
                        let layout = sideBySide ? AnyLayout(HStackLayout(alignment: .top, spacing: 30)) : AnyLayout(VStackLayout(spacing: 22))
                        layout {
                            course(compact: compact)
                            practice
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
        .sheet(isPresented: $editing) { QuickPracticeEditor(didSave: didSavePractice) }
    }

    private func course(compact: Bool) -> some View {
        VStack(spacing: compact ? 5 : 9) {
            if !home.nextSymbol.isEmpty {
                JapaneseText(home.nextSymbol, size: compact ? 44 : 70, color: akarui.colors.ink)
                    .contentTransition(.opacity)
            }
            Text(home.lessonName).font(.headline)
            if !home.lessonPreview.isEmpty {
                JapaneseText(home.lessonPreview, size: 21, color: akarui.colors.muted)
                    .multilineTextAlignment(.center)
            }
            ProgressView(value: home.lessonProgress).frame(maxWidth: 228)
                .accessibilityLabel("Lesson progress")
            MutedText(home.sessionText).monospacedDigit()
            if home.hasReachedLimit {
                MutedText(home.limitText, size: 13).multilineTextAlignment(.center)
            }
            LearningButton(hasStarted: home.hasStarted)
                .padding(.top, 4)
            if let kana = home.kanaToConfirm {
                KnownAlphabetButton(kana: kana)
            }
        }
        .frame(maxWidth: .infinity)
    }

    private var practice: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("Quick Practice").font(.headline)
                Spacer()
                Button("Edit") { editing = true }.buttonStyle(.textAction)
                    .accessibilityIdentifier("Edit Quick Practice")
            }
            QuickPracticeGrid(pins: home.quickPractice)
            VStack(alignment: .leading, spacing: 7) {
                HStack {
                    Text("Today").font(.headline)
                    Spacer()
                    Text(home.goalText).monospacedDigit().foregroundStyle(.secondary)
                }
                ProgressView(value: home.goalProgress).accessibilityLabel("Today's goal")
                MutedText(home.today.text, size: 13)
                MutedText(home.streakText, size: 13)
            }
            .padding(.top, 10)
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

    var body: some View {
        Button(hasStarted ? "Continue Learning" : "Start Learning") {
            navigator.startSession()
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
