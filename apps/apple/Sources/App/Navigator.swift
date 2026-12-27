import Observation
import SwiftUI

/// Page identity is independent of a page's position in the sidebar or compact tab bar.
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
    static let shownPages: [AppPage] = {
        let mainPages: [AppPage] = [.learn, .decks, .cards, .exercises, .reading, .progress]
        #if os(macOS)
        return mainPages
        #else
        return mainPages + [.settings]
        #endif
    }()

    /// The tabs of a narrow screen (iPhone, iPhone Duo folded), which has room for five. Reading and
    /// Exercises open from Learn there; the sidebar of a wide screen has every page.
    static let compactPages: [AppPage] = [.learn, .cards, .decks, .progress, .settings]

    /// The pages that a narrow screen opens from Learn, over it, instead of as tabs.
    static let pagesOpenedFromLearn: [AppPage] = [.reading, .exercises]

    var title: String {
        switch self {
        case .learn: return "Learn"
        case .cards: return "Cards"
        case .decks: return "Lessons"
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
    var quickId: String?
    var search: String?
    var words: [String]?
    var compare: [String]?
    var exam: [String: JSONValue]?
    var retake = false
    var examMistakes = false
    var profileId: String?
    var category: String?
    var exerciseId: String?
    /// 5 to 1: only the kanji of that JLPT level, new and known.
    var level: Int?

    var request: [String: JSONValue] {
        var request: [String: JSONValue] = [:]
        if let quickId { request["quickId"] = .string(quickId) }
        if let search, !search.isEmpty { request["search"] = .string(search) }
        if let words { request["words"] = JSONValue(words) }
        if let compare { request["compare"] = JSONValue(compare) }
        if let exam { request["exam"] = .object(exam) }
        if retake { request["retake"] = .bool(true) }
        if examMistakes { request["examMistakes"] = .bool(true) }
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

    var study: StudyRequest? = Navigator.startsWithSession ? StudyRequest(onlySymbols: nil) : nil
    var openCharacter: String? = Navigator.startCharacter

    /// In Debug builds, `-AkaruiStartSession YES` starts a session at once, so that a session can be
    /// looked at (and its screenshots taken) without clicking.
    private static var startsWithSession: Bool {
        #if DEBUG
        return UserDefaults.standard.bool(forKey: "AkaruiStartSession")
        #else
        return false
        #endif
    }

    /// In Debug builds, `-AkaruiOpenCharacter 水` opens that character's card at once.
    private static var startCharacter: String? {
        #if DEBUG
        return UserDefaults.standard.string(forKey: "AkaruiOpenCharacter")
        #else
        return nil
        #endif
    }

    /// Reading or Exercises opened from Learn, on a screen too narrow for them to be tabs.
    var pageOverLearn: AppPage?

    /// Fits the page shown to the pages there are. When the screen becomes narrow (iPhone Duo folded)
    /// on a page that is not a tab there, Learn is shown with that page over it, as it is opened on a
    /// narrow screen; when it becomes wide again, the page over Learn becomes the page shown.
    func fitPages(_ pages: [AppPage]) {
        visiblePages = pages
        if let pageOverLearn, pages.contains(pageOverLearn) {
            page = pageOverLearn
            self.pageOverLearn = nil
            return
        }

        guard !pages.contains(page) else { return }

        let hiddenPage = page
        page = .learn
        if AppPage.pagesOpenedFromLearn.contains(hiddenPage) {
            pageOverLearn = hiddenPage
        }
    }

    /// Phone tabs and sidebar rows have different orders; transitions follow the visible one.
    private var visiblePages = AppPage.shownPages

    /// Which way the last page change went, so the new page slides in from that side.
    private(set) var movedForward = true

    /// Whether the learner has gone to another page since launch: the first page shown is not slid in.
    private(set) var hasChangedPage = false

    func showLearn() {
        study = nil
        page = .learn
    }

    #if os(iOS)
    /// A direct visit from the streak should scroll only once, after statistics have loaded.
    var pendingStudyDays = false

    func showStudyDays() {
        pendingStudyDays = true
        page = .progress
    }
    #endif

    func startSession(onlySymbols: [String]? = nil, focus: SessionFocus? = nil) {
        openCharacter = nil
        // The session covers the whole screen; a page over Learn would stay above it.
        pageOverLearn = nil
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
        #if os(iOS)
        if page != .progress { pendingStudyDays = false }
        #endif
        movedForward = (visiblePages.firstIndex(of: page) ?? 0) >= (visiblePages.firstIndex(of: previousPage) ?? 0)
        hasChangedPage = hasChangedPage || page != previousPage
    }
}

/// Slides a page in from the side the learner moved towards whenever it becomes the shown page.
struct SlidesInWhenShown: ViewModifier {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let page: AppPage
    @State private var offset: CGFloat = 0
    @State private var opacity: Double = 1
    @State private var hasAppeared = false
    @State private var isLoading = false
    /// A page shown for the first time waits for its content before it slides in, or it would
    /// slide in empty and its content would then pop up in place.
    @State private var isWaitingForContent = false

    func body(content: Content) -> some View {
        #if os(macOS)
        // The sidebar already switches the active pane. A second slide used to hide mounted
        // content and sometimes waited a whole second for a loading event that never came.
        content
        #else
        sliding(content)
        #endif
    }

    private func sliding(_ content: Content) -> some View {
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
        guard akarui.usesAnimations, !reduceMotion else {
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
    /// Whether the page is shown over Learn (on a narrow screen), and so has a close button.
    @Entry var isOverLearn = false
    /// Whether a study session covers the pages: then their toolbar controls (the Mac's sidebar
    /// button and page title) are taken away, as they would have nothing to act on.
    @Entry var isCoveredBySession = false
}

extension View {
    /// A close button at the top of a page shown over Learn; elsewhere nothing.
    func closesOverLearn() -> some View {
        modifier(ClosesOverLearn())
    }
}

private struct ClosesOverLearn: ViewModifier {
    @Environment(\.isOverLearn) private var isOverLearn
    @Environment(Navigator.self) private var navigator

    func body(content: Content) -> some View {
        #if os(iOS)
        content.toolbar {
            if isOverLearn {
                ToolbarItem(placement: .topBarLeading) {
                    CloseButton { navigator.pageOverLearn = nil }
                }
            }
        }
        #else
        content
        #endif
    }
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

