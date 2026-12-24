import SwiftUI

/// The Reading page.
///
/// - Quick Reading at the top: Find a Text chooses the text of the library that suits the learner
///   best now, with topic, difficulty and length as optional settings.
/// - Below it, the texts read lately, and the whole library with its filters.
/// - The search in the window's corner finds texts by title, author, word or kanji.
///
/// A text opens in the reader; a kanji in the reader opens its character page.
struct ReadingPage: View {
    @Environment(AppState.self) private var state
    @State private var reading = ReadingState()
    @State private var openedPages: [ReadingRoute] = []
    @State private var typedSearch = ""

    var body: some View {
        PageNavigationStack(path: $openedPages) {
            // Handed in here as well as below: the root too may be built where the stack's own
            // environment does not reach (the sidebar's pages share one column for navigation).
            ReadingLibraryList(search: typedSearch, openText: openText)
                .environment(reading)
                .pageTitle("Reading")
                .closesOverLearn()
                .pageHeader(title: "Reading", search: $typedSearch, prompt: "Titles, authors, words, kanji")
                .navigationDestination(for: ReadingRoute.self) { route in
                    // On the Mac, the stack's destinations do not inherit the environment set on
                    // the stack, so the reading state is handed to them here.
                    page(for: route)
                        .environment(reading)
                }
        }
        .environment(reading)
        .task {
            await reading.open()
            #if DEBUG
            openTextForChecks()
            #endif
        }
        .task(id: state.progressVersion) {
            await reading.reloadProfile(from: state)
        }
    }

    @ViewBuilder
    private func page(for route: ReadingRoute) -> some View {
        switch route {
        case .text(let uid):
            Reader(uid: uid) { symbol in openedPages.append(.character(symbol)) }
        case .character(let symbol):
            CharacterSheet(symbol: symbol, isPage: true)
        }
    }

    private func openText(_ uid: String) {
        openedPages.append(.text(uid))
    }

    #if DEBUG
    /// `-AkaruiOpenReadingText <uid>` opens a text in the reader at launch, so that it can be looked at in checks.
    private func openTextForChecks() {
        if let uid = UserDefaults.standard.string(forKey: "AkaruiOpenReadingText"), openedPages.isEmpty {
            openText(uid)
        }
    }
    #endif
}

/// The pages the Reading page can open.
enum ReadingRoute: Hashable {
    /// A text of the library, by its uid.
    case text(String)
    /// A kanji's character page.
    case character(String)
}

/// The sizes the Reading page's sections share.
enum ReadingPageLayout {
    /// The space between the page's sections (Quick Reading, Continue Reading, the library), less
    /// the list's own spacing where they sit in it.
    static let sectionSpacing: CGFloat = 32

    #if os(macOS)
    static let pageMargin: CGFloat = 24
    #else
    static let pageMargin: CGFloat = 16
    #endif
}
