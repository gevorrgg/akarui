import Observation
import SwiftUI

/// Page identity is independent of a page's position in the sidebar or compact tab bar.
enum AppPage: Int, CaseIterable, Identifiable, Hashable {
    // Preserve the original identifiers across changes to the visual order.
    case learn = 0
    case cards = 1
    case decks = 2
    case reading = 3
    case profile = 7

    var id: Int { rawValue }

    /// Keep the same five destinations when iPad changes presentation. Only the sidebar's
    /// visual order differs: its profile lives in the header above the four study rows.
    static let studyPages: [AppPage] = [.learn, .decks, .reading, .cards]
    static let shownPages = studyPages + [.profile]
    static let sidebarPages: [AppPage] = [.profile] + studyPages

    var title: String {
        switch self {
        case .learn: return "Learn"
        case .cards: return "Cards"
        case .decks: return "Lessons"
        case .reading: return "Reading"
        case .profile: return "Profile"
        }
    }

    var systemImage: String? {
        switch self {
        case .learn: return "graduationcap"
        case .cards: return nil
        case .decks: return "rectangle.stack"
        case .reading: return "book"
        case .profile: return "person.crop.circle"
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
    var wordId: String?
    var wordDeckId: String?
    var difficultOnly = false
    var compare: [String]?
    var exam: [String: JSONValue]?
    var retake = false
    var examMistakes = false
    var extraPractice = false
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
        if let wordId { request["wordId"] = .string(wordId) }
        if let wordDeckId { request["wordDeckId"] = .string(wordDeckId) }
        if difficultOnly { request["difficultOnly"] = .bool(true) }
        if let compare { request["compare"] = JSONValue(compare) }
        if let exam { request["exam"] = .object(exam) }
        if retake { request["retake"] = .bool(true) }
        if extraPractice { request["extraPractice"] = .bool(true) }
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
        if ["progress", "exercises", "settings"].contains(defaults ?? "") { return .profile }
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

    #if os(macOS)
    var openSearchFields: Set<AppPage> = []
    private(set) var sidebarContext = 0

    /// The rendered destination changes on Back as well as on a sidebar visit.
    /// Include the book itself, even though it is not a native stack entry.
    struct Location: Equatable {
        let section: AppPage
        let path: [PageRoute]
    }

    var location: Location {
        Location(section: page, path: history(for: page).wrappedValue)
    }
    #endif
    var cardsPath: [PageRoute] = []
    var lessonsPath: [PageRoute] = []
    var readingPath: [PageRoute] = []

    /// A disappearing stack can write its old path after selection changed.
    /// Capture the owner, and reject late writes rather than re-pushing views.
    func history(for owner: AppPage) -> Binding<[PageRoute]> {
        guard let key = historyKey(for: owner) else { return .constant([]) }
        return Binding(get: { self[keyPath: key] }, set: { routes, transaction in
            guard self.page == owner else { return }
            withTransaction(transaction) { self[keyPath: key] = routes }
        })
    }

    #if os(macOS)
    /// The library and its open text share one retained Mac root. Only pages
    /// above the book (such as a character detail) need a native stack entry.
    func detailPath(for owner: AppPage) -> Binding<[PageRoute]> {
        let history = history(for: owner)
        guard owner == .reading, let book = readingPath.first, case .text = book else { return history }
        return Binding(get: { Array(history.wrappedValue.dropFirst()) }, set: { routes, transaction in
            guard self.readingPath.first == book else { return }
            history.transaction(transaction).wrappedValue = [book] + routes
        })
    }
    #endif

    func push(_ route: PageRoute, in owner: AppPage) {
        guard page == owner, let key = historyKey(for: owner) else { return }
        self[keyPath: key].append(route)
    }

    func hasHistory(in page: AppPage) -> Bool {
        guard let key = historyKey(for: page) else { return false }
        return !self[keyPath: key].isEmpty
    }

    private func historyKey(for page: AppPage) -> ReferenceWritableKeyPath<Navigator, [PageRoute]>? {
        switch page {
        case .learn: nil
        case .cards: \.cardsPath
        case .decks: \.lessonsPath
        case .reading: \.readingPath
        case .profile: \.profilePath
        }
    }

    /// This path lives above both representations of the tab. A sidebar change must never
    /// pop exercise settings or turn an open reading page into a sheet over Learn.
    var profilePath: [PageRoute] = {
        #if DEBUG
        switch UserDefaults.standard.string(forKey: "AkaruiStartPage")?.lowercased() {
        case "exercises": return [.practice(.home)]
        #if os(iOS)
        case "settings": return [.generalSettings]
        #endif
        default: break
        }
        #endif
        return []
    }()

    /// Only a confirmed change of selection can start a transition. A tab may be mounted
    /// after selection or reused by the system, so observe a visit, not a view lifetime.
    private(set) var visit = 0
    private(set) var movedForward = true
    @ObservationIgnored private var pendingEntrance: AppPage?

    func takeEntrance(for destination: AppPage) -> Bool {
        guard page == destination, pendingEntrance == destination else { return false }
        pendingEntrance = nil
        return true
    }

    func showLearn() {
        study = nil
        page = .learn
    }

    /// A direct visit from the streak should scroll only once, after statistics have loaded.
    var pendingStudyDays = false

    func showStudyDays() {
        pendingStudyDays = true
        profilePath = []
        page = .profile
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
        if page != .profile { pendingStudyDays = false }
        guard page != previousPage else { return }
        #if os(macOS)
        if !detailPath(for: previousPage).wrappedValue.isEmpty || !detailPath(for: page).wrappedValue.isEmpty { sidebarContext += 1 }
        #endif
        pendingEntrance = nil
        guard study == nil,
              let origin = AppPage.shownPages.firstIndex(of: previousPage),
              let destination = AppPage.shownPages.firstIndex(of: page) else { return }

        movedForward = destination > origin
        pendingEntrance = page
        visit += 1
    }
}

extension EnvironmentValues {
    /// Whether a study session covers the pages: then their toolbar controls (the Mac's sidebar
    /// button and page title) are taken away, as they would have nothing to act on.
    @Entry var isCoveredBySession = false
}
