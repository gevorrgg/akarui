import Observation
import SwiftUI

/// The pages, in the order of the tab bar. A later page slides in from the trailing side.
enum AppPage: Int, CaseIterable, Identifiable, Hashable {
    case learn
    case cards
    /// The deck library.
    case decks
    /// The reading library and Quick Reading.
    case reading
    case exercises
    case progress
    case settings

    var id: Int { rawValue }

    /// The pages in the app's navigation. On the Mac, Settings is a window of its own instead.
    static var shownPages: [AppPage] {
        #if os(macOS)
        allCases.filter { page in page != .settings }
        #else
        allCases
        #endif
    }

    /// The tabs of a narrow screen (iPhone, iPhone Duo folded), which has room for five: Progress
    /// opens from Learn there, and Settings as a sheet. The sidebar of a wide screen has every page.
    static let compactPages: [AppPage] = [.learn, .cards, .decks, .reading, .exercises]

    var title: String {
        switch self {
        case .learn: return "Learn"
        case .cards: return "Cards"
        case .decks: return "Decks"
        case .reading: return "Reading"
        case .exercises: return "Exercises"
        case .progress: return "Progress"
        case .settings: return "Settings"
        }
    }

    var systemImage: String? {
        switch self {
        case .learn: return "graduationcap"
        case .cards: return nil
        case .decks: return "rectangle.stack"
        case .reading: return "book"
        case .exercises: return "checklist"
        case .progress: return "chart.line.uptrend.xyaxis"
        case .settings: return "gearshape"
        }
    }
}

/// A study session over everything, optionally of chosen characters only.
struct StudyRequest: Identifiable, Equatable {
    let id = UUID()
    let onlySymbols: [String]?
    var focus: SessionFocus?
}

/// A session started for one thing rather than with the session type in use: another session type,
/// one JLPT level, one kind of exercise, or one exercise.
struct SessionFocus: Equatable, Sendable {
    var profileId: String?
    var category: String?
    var exerciseId: String?
    /// 5 to 1: only the kanji of that JLPT level, new and known.
    var level: Int?

    var request: [String: JSONValue] {
        var request: [String: JSONValue] = [:]
        if let level { request["level"] = JSONValue(level) }
        if let profileId { request["profileId"] = .string(profileId) }
        if let category { request["category"] = .string(category) }
        if let exerciseId { request["exerciseId"] = .string(exerciseId) }
        return request
    }
}

/// What views may ask of the app shell, the same on every platform (see INavigator on the desktop).
@MainActor
@Observable
final class Navigator {
    var page: AppPage = Navigator.startPage {
        didSet { remember(movingFrom: oldValue) }
    }

    /// Learn; in Debug builds the launch arguments `-AkaruiStartPage exercises` (or another page's
    /// title) open another page first, so that each page can be looked at in checks.
    private static var startPage: AppPage {
        #if DEBUG
        let defaults = UserDefaults.standard.string(forKey: "AkaruiStartPage")?.lowercased()
        return AppPage.allCases.first { page in page.title.lowercased() == defaults } ?? .learn
        #else
        return .learn
        #endif
    }

    var study: StudyRequest?
    var openCharacter: String?

    /// Progress opened from Learn, on a screen too narrow for it to be a tab.
    var isShowingProgressInLearn = false
    /// Settings as a sheet, on a screen too narrow for it to be a tab.
    var isShowingSettingsSheet = false

    /// When the screen becomes narrow (iPhone Duo folded) on a page that is not a tab there, Learn
    /// is shown, with that page opened from it as it is opened on a narrow screen.
    func fitPages(_ pages: [AppPage]) {
        guard !pages.contains(page) else { return }

        let hiddenPage = page
        page = .learn
        if hiddenPage == .progress {
            isShowingProgressInLearn = true
        } else if hiddenPage == .settings {
            isShowingSettingsSheet = true
        }
    }

    /// Which way the last page change went, so the new page slides in from that side.
    private(set) var movedForward = true

    /// Whether the learner has gone to another page since launch: the first page shown is not slid in.
    private(set) var hasChangedPage = false

    func showLearn() {
        study = nil
        page = .learn
    }

    func startSession(onlySymbols: [String]? = nil, focus: SessionFocus? = nil) {
        openCharacter = nil
        study = StudyRequest(onlySymbols: onlySymbols, focus: focus)
    }

    func closeSession() {
        study = nil
    }

    /// Goes up when a menu asks the running session to end; the session screen ends it the same way
    /// as its close button, so the engine can still sum it up.
    private(set) var endSessionRequests = 0

    func askToEndSession() {
        endSessionRequests += 1
    }

    func open(character symbol: String) {
        openCharacter = symbol
    }

    private func remember(movingFrom previousPage: AppPage) {
        movedForward = page.rawValue >= previousPage.rawValue
        hasChangedPage = hasChangedPage || page != previousPage
    }
}

/// Slides a page in from the side the learner moved towards whenever it becomes the shown page.
struct SlidesInWhenShown: ViewModifier {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let page: AppPage
    @State private var offset: CGFloat = 0
    @State private var opacity: Double = 1
    @State private var hasAppeared = false
    @State private var isLoading = false
    /// A page shown for the first time waits for its content before it slides in, or it would
    /// slide in empty and its content would then pop up in place.
    @State private var isWaitingForContent = false

    func body(content: Content) -> some View {
        content
            .offset(x: offset)
            .opacity(opacity)
            .onPreferenceChange(PageIsLoading.self) { loading in
                isLoading = loading
                if !loading, isWaitingForContent {
                    isWaitingForContent = false
                    DispatchQueue.main.async(execute: comeIn)
                }
            }
            .onChange(of: navigator.page) { _, shownPage in
                if shownPage == page {
                    slideIn()
                }
            }
            #if os(macOS)
            // The Mac's sidebar makes a page only when it is first shown, after the change above has
            // gone by: the first showing slides in here instead (not the page shown at launch).
            .onAppear {
                guard !hasAppeared else { return }
                hasAppeared = true

                if navigator.hasChangedPage && navigator.page == page {
                    // A page made just now has not been drawn yet: moving it aside and back in the
                    // same update would be one change, and it would not slide. It is drawn aside
                    // first, and slides in on the next turn.
                    slideIn(afterFirstDrawing: true)
                }
            }
            .task {
                // Never wait long: a page whose content does not come keeps its slide.
                try? await Task.sleep(for: .seconds(1))
                if isWaitingForContent {
                    isWaitingForContent = false
                    comeIn()
                }
            }
            #endif
    }

    private func slideIn(afterFirstDrawing: Bool = false) {
        guard akarui.usesAnimations else {
            return
        }

        offset = navigator.movedForward ? 48 : -48
        opacity = 0

        if afterFirstDrawing {
            // By the next turn the new page has said whether its content is still loading.
            DispatchQueue.main.async {
                if isLoading {
                    isWaitingForContent = true
                } else {
                    comeIn()
                }
            }
        } else {
            comeIn()
        }
    }

    private func comeIn() {
        withAnimation(.easeOut(duration: 0.24)) {
            offset = 0
            opacity = 1
        }
    }
}

/// Whether a page is still loading what it shows: see `SlidesInWhenShown`.
struct PageIsLoading: PreferenceKey {
    static let defaultValue = false

    static func reduce(value: inout Bool, nextValue: () -> Bool) {
        value = value || nextValue()
    }
}

extension View {
    func pageLoading(_ isLoading: Bool) -> some View {
        preference(key: PageIsLoading.self, value: isLoading)
    }

    func slidesInWhenShown(_ page: AppPage) -> some View {
        modifier(SlidesInWhenShown(page: page))
    }
}

extension EnvironmentValues {
    /// Whether the page is the one shown, rather than one kept in the sidebar's other tabs.
    @Entry var isShownPage = true
}

/// A page's navigation stack, there only while the page is shown. The Mac's sidebar keeps every page
/// it has shown, but its pages share one column for navigation: with a stack in each, a page pushed
/// in one was looked for among the destinations of another (it showed a warning sign or nothing),
/// and stacks of different kinds of routes crashed SwiftUI. The path is the page's own state, kept
/// above the stack, so what was open comes back when the page is shown again.
struct PageNavigationStack<Route: Hashable, Root: View>: View {
    @Environment(\.isShownPage) private var isShown
    @Binding var path: [Route]
    @ViewBuilder let root: () -> Root

    init(path: Binding<[Route]>, @ViewBuilder root: @escaping () -> Root) {
        _path = path
        self.root = root
    }

    @State private var visibility = Visibility()

    var body: some View {
        let _ = visibility.isShown = isShown

        Group {
            if isShown {
                NavigationStack(path: keptPath, root: root)
            } else {
                Color.clear
            }
        }
        .onChange(of: isShown) { _, isShown in
            guard isShown, !path.isEmpty else {
                return
            }

            // A new stack starts empty and says so: what was open is put back once it has.
            let kept = path
            DispatchQueue.main.async {
                var transaction = Transaction()
                transaction.disablesAnimations = true
                withTransaction(transaction) {
                    path = kept
                }
            }
        }
    }

    /// The stack empties its path as it is taken away; that is not the learner going back, so the
    /// path is kept for when the page is shown again.
    private var keptPath: Binding<[Route]> {
        let visibility = visibility
        let path = $path
        return Binding {
            path.wrappedValue
        } set: { newPath, transaction in
            if visibility.isShown {
                path.transaction(transaction).wrappedValue = newPath
            }
        }
    }

    private final class Visibility {
        var isShown = true
    }
}

