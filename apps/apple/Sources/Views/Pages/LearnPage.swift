import SwiftUI

/// Retain the last valid home while the other sections are visible.
@MainActor @Observable
final class LearnBrowser {
    let viewport = PageViewport()
    var home: Loaded<HomeState>
    @ObservationIgnored var lastLoad = PageFreshness<String>()

    init(initial: HomeState?) {
        home = initial.map(Loaded.ready) ?? .loading
    }
}

/// Continue the course or start a favourite exercise without changing the study plan.
struct LearnPage: View {
    @Environment(AppState.self) private var state
    @IsShownPage private var isShown: Bool
    #if os(iOS)
    @Environment(\.verticalSizeClass) private var verticalSizeClass
    #endif
    let browser: LearnBrowser

    var body: some View {
        LoadedView(loaded: browser.home) { shownHome in
            HomeContent(home: shownHome, viewport: browser.viewport, didSavePractice: updatePractice)
                .task(id: isShown ? reloadKey : nil, priority: .background) {
                    if isShown { await prepareFirstVisits() }
                }
        }
        #if os(iOS)
        .toolbar {
            if let activity = browser.home.value?.activity {
                if #available(iOS 26, *) {
                    if verticalSizeClass == .compact || UIDevice.current.userInterfaceIdiom == .pad {
                        ToolbarItem(placement: .topBarTrailing) {
                            StudyStreakButton(activity: activity)
                        }
                        .sharedBackgroundVisibility(.hidden)
                    } else {
                        ToolbarItem(placement: .largeTitle) {
                            HStack {
                                Text("Learn").font(.largeTitle.bold()).accessibilityAddTraits(.isHeader)
                                Spacer(minLength: 12)
                                StudyStreakButton(activity: activity)
                            }
                            .frame(maxWidth: .infinity)
                        }
                    }
                } else {
                    ToolbarItem(placement: .topBarTrailing) {
                        StudyStreakButton(activity: activity)
                    }
                }
            }
        }
        #endif
        .task(id: isShown ? reloadKey : nil) {
            guard isShown else { return }
            let requested = reloadKey
            guard !browser.lastLoad.contains(requested) else { return }
            let updated = await Loaded.run { try await state.home() }
            guard !Task.isCancelled, requested == reloadKey else { return }
            if updated.value != nil { browser.lastLoad.confirm(requested) }
            browser.home = updated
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
        guard var refreshed = browser.home.value else { return }
        refreshed.quickPractice = menu.pinned
        refreshed.quickPracticeLibrary = menu
        browser.home = .ready(refreshed)
    }

    /// The home reloads when progress or settings change.
    private var reloadKey: String {
        let settingsKey = state.settings.map { "\($0.study)" } ?? ""
        return "\(state.progressVersion)|\(state.sessionTypesVersion)|\(state.marks.revision)|\(settingsKey)"
    }
}

/// Keep the course and personal practice independent, even on opposite sides of a fold.
private struct HomeContent: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    @Environment(\.dynamicTypeSize) private var typeSize
    let home: HomeState
    let viewport: PageViewport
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
                    ScrollView {
                        dashboard(in: geometry.size)
                    }
                    .pageViewport(viewport)
                    .scrollBounceBehavior(.basedOnSize)
                }
            }
        }
        #if os(iOS)
        .background(Color(uiColor: .systemGroupedBackground).ignoresSafeArea())
        #else
        .background(akarui.colors.page)
        .toolbarHaze()
        #endif
        .sheet(isPresented: $editing) { QuickPracticeEditor(menu: home.quickPracticeLibrary, didSave: didSavePractice) }
    }

    #if os(iOS)
    /// Measure the detail column, not the display. Resizing a window or opening the
    /// sidebar can leave room for one group even on a landscape iPad.
    private func dashboard(in size: CGSize) -> some View {
        let tablet = UIDevice.current.userInterfaceIdiom == .pad && size.width >= 600
        let shortWindow = size.width >= 610 && size.height < 500
        let wideWindow = tablet && size.width >= 780 && size.width > size.height && typeSize <= .xxLarge
        let sideBySide = (shortWindow || wideWindow) && !typeSize.isAccessibilitySize
        let compact = size.height < 560 || akarui.isCompact
        let inline = (shortWindow && sideBySide) || (size.height < 514 && size.width >= 310 && typeSize <= .xLarge)
        let maxWidth: CGFloat = tablet ? 640 : 554
        let width = min(size.width, sideBySide ? 960 : maxWidth)
        let margin: CGFloat = tablet ? 24 : 16
        let gap: CGFloat = tablet && !compact ? 44 : 24
        let gridWidth = max(0, width - 2 * margin)
        let column = sideBySide ? (gridWidth - gap) / 2 : gridWidth
        let verticalGap: CGFloat = compact ? 6 : (tablet ? 24 : 10)
        let layout = sideBySide ? AnyLayout(HStackLayout(spacing: gap)) : AnyLayout(VStackLayout(spacing: verticalGap))
        return layout {
            course(compact: compact, width: column, inline: inline)
                .frame(width: column)
            practice(compact: compact)
                .frame(width: column)
        }
        .padding(.horizontal, margin)
        .frame(maxWidth: width)
        .frame(maxWidth: .infinity, minHeight: size.height)
    }

    private func course(compact: Bool, width: CGFloat = 390, inline: Bool = false) -> some View {
        VStack(spacing: 0) {
            MobileLessonOverview(home: home, width: width, compact: compact, inline: inline)
            if home.canStartSession {
                LearningButton(hasStarted: home.hasStarted, practiceOnly: home.practiceOnly)
                    .padding(.top, compact ? 12 : 18)
            }
            if let kana = home.kanaToConfirm {
                KnownAlphabetButton(kana: kana)
            }
        }
        .frame(maxWidth: .infinity)
    }

    #else
    private func dashboard(in size: CGSize) -> some View {
        let sideBySide = size.width > 680 && size.height < 525
        let compact = size.height < (sideBySide ? 400 : 590)
        let layout = sideBySide ? AnyLayout(HStackLayout(alignment: .top, spacing: 30)) : AnyLayout(VStackLayout(spacing: compact ? 14 : 22))
        return layout {
            course(compact: compact)
            practice(compact: compact)
        }
        .padding(.horizontal, 20)
        .padding(.vertical, compact ? 6 : 14)
        .frame(maxWidth: sideBySide ? 900 : 554)
        .frame(maxWidth: .infinity, minHeight: size.height, alignment: .center)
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
    #endif

    private func practice(compact: Bool) -> some View {
        #if os(iOS)
        let spacing: CGFloat = 0
        #else
        let spacing: CGFloat = compact ? 8 : 12
        #endif
        return VStack(alignment: .leading, spacing: spacing) {
            practiceHeading
            QuickPracticeGrid(pins: home.quickPractice, compact: compact)
            #if os(iOS)
            dailyGoal.padding(.top, compact ? 12 : 20).padding(.bottom, compact ? 8 : 16)
            #else
            VStack(alignment: .leading, spacing: 7) {
                HStack(alignment: .firstTextBaseline) {
                    Text("Today").font(.studySection)
                    Spacer()
                    Text(home.goalText).foregroundStyle(.secondary)
                        .monospacedDigit()
                        .multilineTextAlignment(.trailing)
                }
                ProgressView(value: home.goalProgress).accessibilityLabel("Today's goal")
                Button(action: navigator.showStudyDays) {
                    MutedText(home.today.text + " · " + home.activity.streakText, size: 13)
                }
                .buttonStyle(.plain)
                .help("Show the study calendar in Profile")
                .accessibilityIdentifier("Study streak")
            }
            .padding(.top, compact ? 2 : 8)
            #endif
        }
    }

    private var practiceHeading: some View {
        HStack {
            Text("Quick Practice")
                #if os(iOS)
                .font(.title3.bold())
                #else
                .font(.studySection)
                #endif
                .accessibilityAddTraits(.isHeader)
            Spacer()
            Button { editing = true } label: {
                Text("Edit")
                    #if os(iOS)
                    .font(.subheadline)
                    .foregroundStyle(.blue)
                    .frame(minWidth: 44, minHeight: 44, alignment: .trailing)
                    .contentShape(Rectangle())
                    #endif
            }
            #if os(iOS)
            .buttonStyle(.plain)
            #else
            .buttonStyle(.textAction)
            #endif
            .accessibilityIdentifier("Edit Quick Practice")
        }
    }

    #if os(iOS)
    private var dailyGoal: some View {
        let title = Text("Today").font(.subheadline.weight(.medium))
        let count = Text(home.goalText).font(.footnote).foregroundStyle(.secondary).monospacedDigit()
        let line = ProgressView(value: home.goalProgress).progressViewStyle(.linear)
        return ViewThatFits(in: .horizontal) {
            HStack(spacing: 14) {
                title.fixedSize()
                line.frame(minWidth: 50)
                count.fixedSize()
            }
            VStack(alignment: .leading, spacing: 6) {
                title
                count
                line
            }
        }
        .accessibilityElement(children: .combine)
    }
    #endif
}

/// "I already know hiragana": marks the whole alphabet as known, once the learner has confirmed it.
private struct KnownAlphabetButton: View {
    @Environment(AppState.self) private var state
    let kana: KanaToConfirm
    @State private var isAsking = false

    var body: some View {
        Button { isAsking = true } label: {
            Text(kana.buttonLabel)
                .multilineTextAlignment(.center)
                #if os(iOS)
                .font(.subheadline.weight(.medium))
                .foregroundStyle(.tint)
                .frame(minHeight: 44)
                .contentShape(Rectangle())
                #endif
        }
        .buttonStyle(.plain)
        #if os(iOS)
        .tint(.accentColor)
        #else
        .foregroundStyle(.secondary)
        #endif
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
    @IsShownPage private var isShown: Bool
    #if os(macOS)
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var hovered = false
    #endif
    let hasStarted: Bool
    let practiceOnly: Bool

    private var title: String { practiceOnly ? "Extra Practice" : (hasStarted ? "Continue Learning" : "Start Learning") }

    var body: some View {
        #if os(iOS)
        Button(action: start) {
            Text(title)
                .font(.body.weight(.semibold))
                .multilineTextAlignment(.center)
                .frame(maxWidth: .infinity, minHeight: 22)
        }
        .modifier(LearningActionStyle())
        .keyboardShortcut(isShown ? .defaultAction : nil)
        #else
        Button(title, action: start)
            .buttonStyle(.primary)
            .multilineTextAlignment(.center)
            .fixedSize(horizontal: false, vertical: true)
            .overlay {
                Capsule().fill(akarui.colors.onPrimaryFill.opacity(hovered ? 0.09 : 0))
                    .allowsHitTesting(false)
            }
            .onHover { hovered = $0 }
            .animation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.12)), value: hovered)
            .keyboardShortcut(isShown ? .defaultAction : nil)
        #endif
    }

    private func start() {
        navigator.startSession(focus: practiceOnly ? SessionFocus(extraPractice: true) : nil)
    }
}
