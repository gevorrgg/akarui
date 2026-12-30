import SwiftUI

/// The window owns the profile's browsing state, independently of which page
/// currently occupies its navigation stack. The practice catalogue stays lazy.
@MainActor @Observable
final class ProfileBrowser {
    var statistics: Loaded<StatisticsState> = .loading
    var choices = StatisticsChoices()
    let viewport = PageViewport()
    var catalogue: Loaded<ExercisesState> = .loading
    var exercises: [ExerciseInfo] = []
    @ObservationIgnored fileprivate var lastCatalogue = PageFreshness<String>()
    @ObservationIgnored fileprivate var lastStatistics = PageFreshness<String>()

    init(initial: StatisticsState? = nil) {
        if let initial { statistics = .ready(initial) }
    }
}

struct ProfilePage: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var widthClass
    #endif
    @IsShownPage private var isShown: Bool
    @Bindable var browser: ProfileBrowser

    var body: some View {
        ScrollViewReader { scroller in
            profileSections
                .task(id: isShown && navigator.pendingStudyDays && browser.statistics.value != nil) {
                    guard isShown, navigator.pendingStudyDays, browser.statistics.value != nil else { return }
                    browser.choices.studyDaysYear = nil
                    scroller.scrollTo(StudyDaysSection.anchor, anchor: .top)
                    navigator.pendingStudyDays = false
                }
        }
        .modifier(TabBodyMotion())
        #if os(iOS)
        .pageTitle("Profile")
        .mobileRootTitle()
        .toolbar {
            ToolbarItem(placement: .topBarTrailing) {
                Button("Settings", systemImage: "gearshape") {
                    navigator.profilePath.append(.generalSettings)
                }
                .accessibilityIdentifier("profile.settings")
            }
        }
        #endif
        .task(id: isShown ? statisticsKey : nil) {
            if isShown { await loadStatistics() }
        }
    }

    private var contentWidth: CGFloat {
        #if os(iOS)
        widthClass == .regular ? 960 : 680
        #else
        680
        #endif
    }

    private var profileSections: some View {
        Page(maximumWidth: contentWidth) {
            ProfileHeader()
            Heading("Progress").accessibilityAddTraits(.isHeader)
            switch browser.statistics {
            case .loading:
                ProgressView().frame(maxWidth: .infinity)
            case .failed(let reason):
                Text(reason).foregroundStyle(.secondary)
            case .ready(let snapshot):
                StatisticsContent(statistics: snapshot, choices: $browser.choices)
            }
            DataSection()
            ExerciseSection(title: "Exercises") {
                ExerciseLink(route: .home) {
                    HStack(spacing: 10) {
                        ExerciseIcon(symbol: "checklist")
                        Text("Exercises").frame(maxWidth: .infinity, alignment: .leading)
                    }
                }
                .accessibilityIdentifier("profile.exercises")
            }
        }
        .accessibilityIdentifier("profile.sections")
        .pageViewport(browser.viewport, restore: !navigator.pendingStudyDays)
    }

    private var statisticsKey: String {
        let study = state.settings.map { String(describing: $0.study) } ?? ""
        return "\(state.progressVersion)|\(state.marks.difficultyRevision)|\(state.sessionTypesVersion)|\(study)|\(browser.choices.reloadKey)"
    }

    private func loadStatistics() async {
        let requested = statisticsKey
        guard !browser.lastStatistics.contains(requested) else { return }
        let request = browser.choices.engineRequest
        let loaded = await Loaded.run { try await state.engine.statistics(request) }
        if case .failed = loaded, browser.statistics.value != nil { return }
        guard !Task.isCancelled, requested == statisticsKey else { return }
        if loaded.value != nil { browser.lastStatistics.confirm(requested) }
        browser.statistics = loaded
    }
}

extension View {
    /// The stack remains present even when Exercises has replaced the Profile root.
    func exerciseCatalogue(browsers: PageBrowsers, active: Bool) -> some View {
        modifier(ExerciseCatalogueLoader(browsers: browsers, active: active))
    }
}

private struct ExerciseCatalogueLoader: ViewModifier {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    let browsers: PageBrowsers
    let active: Bool
    private var browser: ProfileBrowser { browsers.profile }

    func body(content: Content) -> some View {
        content.task(id: catalogueKey) { await loadExercisesIfNeeded() }
    }

    /// Browsing the calendar and editing an avatar do not load the practice library.
    private var catalogueKey: String? {
        guard active, navigator.profilePath.first == .practice(.home) else { return nil }
        let study = state.settings.map { String(describing: $0.study) } ?? ""
        return "\(state.progressVersion)|\(state.sessionTypesVersion)|\(study)"
    }

    private func loadExercisesIfNeeded() async {
        guard let requested = catalogueKey, !browser.lastCatalogue.contains(requested) else { return }
        let loaded = await Loaded.run { try await ExercisesState.load(from: state.engine, settings: state.settingsPage) }
        guard !Task.isCancelled, requested == catalogueKey else { return }
        if let snapshot = loaded.value {
            browser.lastCatalogue.confirm(requested)
            browser.exercises = snapshot.exercises
        } else if case .failed(let reason) = loaded, browser.catalogue.value != nil {
            state.report(EngineError(code: "load", message: reason), while: "Loading the exercises")
            return
        }
        browser.catalogue = loaded
    }
}
