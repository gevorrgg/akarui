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

/// Own the small presentation models, not a pile of invisible screens. Read
/// prepared answers on first use, after Learn has had a chance to warm them.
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

    var body: some View {
        NavigationStack(path: navigator.history(for: page)) {
            PageContent(page: page, browsers: browsers)
                .navigationDestination(for: PageRoute.self, destination: destination)
        }
        .environment(\.sectionOwner, page)
        .environment(\.isShownPage, navigator.page == page)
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
            Reader(uid: uid, hiraganaOnly: hiraganaOnly) { navigator.readingPath.append(.character($0)) }
                .environment(browsers.reading.reading)
        case .practice(let exercise):
            @Bindable var profile = browsers.profile
            LoadedView(loaded: profile.catalogue) { loaded in
                ExercisesHome(loaded: loaded, route: exercise, exercises: $profile.exercises)
            }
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

private struct PageContent: View {
    let page: AppPage
    let browsers: PageBrowsers

    var body: some View {
        switch page {
        case .learn:
            LearnPage(browser: browsers.learn)
                .pageTitle("Learn")
                #if os(iOS)
                .modifier(TabBodyMotion())
                .toolbarTitleDisplayMode(.inline)
                #endif
        case .cards:
            CardsPage(browser: browsers.cards)
                #if os(macOS)
                .pageTitle("Cards")
                #endif
        case .decks:
            DeckLibraryPage(browser: browsers.lessons)
                #if os(macOS)
                .pageTitle("Lessons")
                #endif
        case .reading:
            ReadingPage(browser: browsers.reading)
        case .profile:
            ProfilePage(browser: browsers.profile)
        }
    }
}
