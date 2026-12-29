import SwiftUI

/// A single value type lets the Mac detail column change its entire history
/// without replacing its stack. A document retains its original text identity.
enum PageRoute: Hashable {
    case character(String)
    case word(String)
    case deck(String)
    case text(String, hiraganaOnly: Bool)
    case practice(ExercisesRoute)
    #if os(iOS)
    case generalSettings
    #endif
}

extension EnvironmentValues {
    /// Remains stable in a tab even while another tab is selected.
    @Entry var sectionOwner: AppPage = .learn
}

/// Read the selection only in page loaders, commands and toolbars. Rewriting
/// an environment flag at the top of the stack also invalidates every row's
/// layout and button style, even though its owner hasn't changed.
@propertyWrapper
struct IsShownPage: DynamicProperty {
    @Environment(\.sectionOwner) private var owner
    @Environment(Navigator.self) private var navigator

    @MainActor var wrappedValue: Bool { navigator.page == owner }
}

/// Window-owned models survive eviction of their views. Borrow prepared
/// responses on first use, after Learn has had a chance to warm them.
@MainActor
final class PageBrowsers {
    private let state: AppState

    init(state: AppState) {
        self.state = state
    }

    lazy var learn = LearnBrowser(initial: state.engine.libraryPages.preparedHome)
    lazy var lessons = LessonsBrowser(initialLibrary: state.engine.libraryPages.preparedLessons(["script": "path", "search": ""]))
    lazy var cards = CardsBrowser(initialCards: state.engine.libraryPages.preparedCards(
        CardQuery().browseRequest(script: state.libraryScript)))
    lazy var reading = ReadingBrowser()
    lazy var profile = ProfileBrowser(initial: state.engine.libraryPages.preparedStatistics(StatisticsChoices().engineRequest))
}

/// One permanent stack in the Mac detail column, one per native mobile tab.
/// Destinations are registered on the stack's root, never on a transient row.
struct PageNavigation: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var appearance
    let page: AppPage
    let browsers: PageBrowsers

    private var stackPath: Binding<[PageRoute]> {
        #if os(macOS)
        navigator.detailPath(for: page)
        #else
        navigator.history(for: page)
        #endif
    }

    #if os(macOS)
    private var documentTitle: String? {
        guard page == .reading, case let .text(uid, hiraganaOnly) = navigator.readingPath.first else { return nil }
        return browsers.reading.reading.retainedDocument(uid: uid, hiraganaOnly: hiraganaOnly)?.summary.title
    }
    #endif

    var body: some View {
        NavigationStack(path: stackPath) {
            #if os(macOS)
            MacPageRoots(page: page, browsers: browsers)
                .pageTitle(page.title, documentTitle: documentTitle)
                .navigationDestination(for: PageRoute.self, destination: destination)
            #else
            PageContent(page: page, browsers: browsers)
                .navigationDestination(for: PageRoute.self, destination: destination)
            #endif
        }
        #if os(iOS)
        .environment(\.sectionOwner, page)
        #endif
        .background(appearance.colors.page)
        .softWindowTop()
    }

    @ViewBuilder
    private func destination(_ route: PageRoute) -> some View {
        switch route {
        case .character(let symbol):
            CharacterSheet(symbol: symbol, isPage: true)
        case .word(let id):
            DictionaryWordPage(id: id) { symbol in
                if page == .profile {
                    navigator.open(character: symbol)
                } else {
                    navigator.push(.character(symbol), in: page)
                }
            }
        case .deck(let id):
            DeckPage(
                id: id,
                openCharacter: { navigator.lessonsPath.append(.character($0)) },
                openWord: { navigator.lessonsPath.append(.word($0)) },
                whenChanged: { browsers.lessons.ownDecksVersion += 1 },
                whenDeleted: {
                    browsers.lessons.ownDecksVersion += 1
                    navigator.lessonsPath.removeAll { $0 == route }
                }
            )
        case .text(let uid, let hiraganaOnly):
            Reader(uid: uid, hiraganaOnly: hiraganaOnly) { [navigator] in
                navigator.push(.character($0), in: .reading)
            }
                .environment(browsers.reading.reading)
        case .practice(let exercise):
            @Bindable var profile = browsers.profile
            LoadedView(loaded: profile.catalogue) { loaded in
                ExercisesHome(loaded: loaded, route: exercise, exercises: $profile.exercises)
            }
            .revealDestination(ready: profile.catalogue.value != nil)
            #if os(macOS)
            .softWindowTop()
            #endif
        #if os(iOS)
        case .generalSettings:
            SettingsPage()
        #endif
        }
    }
}

#if os(macOS)
/// Keep only visited roots during active browsing. The one native stack still owns
/// destinations; inactive roots must never publish commands or toolbar buttons.
private struct MacPageRoots: View {
    let page: AppPage
    let browsers: PageBrowsers
    @State private var visited = Set<AppPage>()
    @Environment(\.scenePhase) private var phase
    @Environment(\.isCoveredBySession) private var studying
    @Environment(AppState.self) private var state

    var body: some View {
        ZStack {
            ForEach(AppPage.shownPages) { section in
                if section == page || visited.contains(section) {
                    PageContent(page: section, browsers: browsers)
                        .environment(\.sectionOwner, section)
                        // Do not propagate a change of isEnabled to hundreds of
                        // controls. Shortcuts and toolbars opt in via IsShownPage.
                        .opacity(section == page ? 1 : 0)
                        .allowsHitTesting(section == page)
                        .accessibilityHidden(section != page)
                }
            }
        }
        .onChange(of: page, initial: true) {
            if !visited.contains(page) { visited.insert(page) }
        }
        .onChange(of: studying) { if studying { visited = [page] } }
        .onChange(of: phase) { if phase == .background { visited = [page] } }
        .onChange(of: state.progressVersion) { visited = [page] }
    }
}
#endif

private struct PageContent: View {
    let page: AppPage
    let browsers: PageBrowsers

    var body: some View {
        switch page {
        case .learn:
            LearnPage(browser: browsers.learn)
                #if os(iOS)
                .pageTitle("Learn")
                .modifier(TabBodyMotion())
                .toolbarTitleDisplayMode(.inline)
                #endif
        case .cards:
            CardsPage(browser: browsers.cards)
        case .decks:
            DeckLibraryPage(browser: browsers.lessons)
        case .reading:
            ReadingPage(browser: browsers.reading)
        case .profile:
            ProfilePage(browser: browsers.profile)
        }
    }
}
