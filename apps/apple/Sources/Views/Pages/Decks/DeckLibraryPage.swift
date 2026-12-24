import SwiftUI

/// The Decks page: the deck library, one JLPT level at a time (N5 to Advanced), its decks as rows,
/// with the learner's own decks above them.
///
/// The search in the top right corner finds decks by name, topic, related words, meaning or the
/// kanji itself. Opening a deck pushes its page; Back returns here as it was.
struct DeckLibraryPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @State private var openedPages: [DeckRoute] = []
    @State private var library: DeckLibrary?
    @State private var searchResults: DeckLibrary?
    @State private var typedSearch = ""
    @State private var slidesForward = true
    @State private var listScrollPosition = ScrollPosition(edge: .top)
    @State private var isMakingNewDeck = false
    /// Goes up whenever a deck of the learner's own is made, changed or deleted.
    @State private var ownDecksVersion = 0
    /// The level last shown, for the next time the page opens.
    @AppStorage("decks.level") private var savedLevel = 5
    /// The level shown. Kept in the view's own state rather than read from the defaults, so that
    /// choosing a level changes it inside the choice's animation, the first time as every time.
    @State private var shownLevel: Int?

    var body: some View {
        PageNavigationStack(path: $openedPages) {
            listWithControls
                .navigationTitle("Decks")
                .cornerSearch(title: "Decks", text: $typedSearch, prompt: "Search decks", onPhoneToo: true) {
                    NewDeckButton { isMakingNewDeck = true }
                }
                .navigationDestination(for: DeckRoute.self, destination: page(for:))
        }
        .pageLoading(library == nil)
        .task(id: "\(state.progressVersion)|\(state.sessionTypesVersion)|\(ownDecksVersion)") {
            await loadLibrary()
        }
        .task(id: "\(typedSearch)|\(state.progressVersion)|\(ownDecksVersion)") {
            await searchWhenTypingPauses()
        }
        .sheet(isPresented: $isMakingNewDeck) {
            DeckEditor(title: "New Deck", deck: DeckEditor.Fields(), save: makeDeck)
        }
    }

    @ViewBuilder
    private func page(for route: DeckRoute) -> some View {
        switch route {
        case .deck(let id):
            DeckPage(
                id: id,
                openCharacter: { symbol in openedPages.append(.character(symbol)) },
                whenChanged: { ownDecksVersion += 1 },
                whenDeleted: {
                    ownDecksVersion += 1
                    openedPages.removeAll { $0 == route }
                }
            )
        case .character(let symbol):
            CharacterSheet(symbol: symbol, isPage: true)
        }
    }

    /// The levels, centred under the centred title, with the decks scrolling softly away under them.
    private var listWithControls: some View {
        deckList
            .softTopBar {
                levelControls
                    .frame(maxWidth: .infinity)
                    .padding(.top, 8)
                    .padding(.bottom, 4)
                    #if os(iOS)
                    .background(PageHaze(color: akarui.colors.page))
                    #endif
            }
            .softWindowTop()
            .characterPeekHost()
    }

    // MARK: - Level controls

    /// The choice of level, disabled while searching (the search looks through every level), and
    /// how much of the level is learned. On iPhone the level is a small menu with the count beside
    /// it, in one short line.
    @ViewBuilder
    private var levelControls: some View {
        if isPhone {
            HStack(spacing: 12) {
                levelChoice?.asMenu
                    .disabled(isSearching)
                levelLearnedCount
                Spacer(minLength: 0)
            }
            .padding(.horizontal, 20)
        } else {
            VStack(spacing: 12) {
                levelChoice?.asGlassChoice
                    .disabled(isSearching)
                levelLearnedCount
            }
        }
    }

    private var levelChoice: PageChoice? {
        guard let levels = library?.levels else {
            return nil
        }
        let choices = levels.map { Choice(value: JSONValue($0.level), label: $0.name.replacingOccurrences(of: "JLPT ", with: "")) }
        return PageChoice(label: "JLPT level", choices: choices, chosenValue: String(chosenLevel)) { newValue in
            slidesForward = PageChoice.isMovingForward(in: choices, from: String(chosenLevel), to: newValue)
            let newLevel = Int(newValue) ?? 5
            shownLevel = newLevel
            savedLevel = newLevel
        }
    }

    /// The chosen level's count; another level's count slides in with its decks.
    private var levelLearnedCount: some View {
        ZStack {
            if !isSearching, let level = chosenLevelOfLibrary {
                LearnedCountLine(learned: level.learnedCount, total: level.totalCount)
                    .id(level.level)
                    .transition(slideTransition)
            }
        }
    }

    // MARK: - Lists

    @ViewBuilder
    private var deckList: some View {
        Group {
            if isSearching {
                searchResultList
            } else if let library {
                levelList(library)
            } else {
                LoadingIndicator()
            }
        }
        .frame(maxHeight: .infinity)
    }

    private func levelList(_ library: DeckLibrary) -> some View {
        Form {
            if let ownDecks = library.custom, !ownDecks.isEmpty {
                FormSection(title: "My Decks") {
                    ForEach(ownDecks) { deck in DeckRow(deck: deck, open: openDeck) }
                }
            }

            // Another level slides in like the next slide, as the cards do; the levels above and
            // the haze under them stay as they are.
            if let level = chosenLevelOfLibrary {
                FormSection(title: level.name, footer: level.description) {
                    ForEach(level.decks) { deck in DeckRow(deck: deck, open: openDeck) }
                }
                .id(level.level)
                .transition(slideTransition)
            }
        }
        .akaruiForm()
        .scrollPosition($listScrollPosition)
        .onChange(of: chosenLevel) {
            listScrollPosition.scrollTo(edge: .top)
        }
    }

    @ViewBuilder
    private var searchResultList: some View {
        // Results of an older search are not shown.
        let foundDecks = searchResults?.search == trimmedSearch ? searchResults?.results : nil

        if let foundDecks {
            if foundDecks.isEmpty {
                ContentUnavailableView.search(text: trimmedSearch)
            } else {
                Form {
                    FormSection(title: "Decks", footer: "Searched in deck names, topics and related words, and in what each kanji means.") {
                        ForEach(foundDecks) { deck in DeckRow(deck: deck, showsLevel: true, open: openDeck) }
                    }
                }
                .akaruiForm()
            }
        } else {
            LoadingIndicator()
        }
    }

    // MARK: - State

    /// iPhone, and the iPhone Duo folded: room for one short line above the decks.
    private var isPhone: Bool {
        #if os(iOS)
        sizeClass == .compact
        #else
        false
        #endif
    }

    private var chosenLevel: Int {
        shownLevel ?? savedLevel
    }

    private var chosenLevelOfLibrary: DeckLevel? {
        let levels = library?.levels ?? []
        return levels.first { $0.level == chosenLevel } ?? levels.first
    }

    private var trimmedSearch: String {
        typedSearch.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    private var isSearching: Bool { !trimmedSearch.isEmpty }

    private var slideTransition: AnyTransition {
        .nextSlide(movesForward: slidesForward, usesAnimations: akarui.usesAnimations)
    }

    private func openDeck(_ id: String) {
        openedPages.append(.deck(id))
    }

    // MARK: - Talking to the engine

    private func loadLibrary() async {
        library = await state.attempt("Loading the decks") {
            try await state.engine.send("decks", as: DeckLibrary.self)
        }
    }

    /// Searches when typing pauses, not on every key.
    private func searchWhenTypingPauses() async {
        let search = trimmedSearch
        guard !search.isEmpty else {
            searchResults = nil
            return
        }

        try? await Task.sleep(for: .milliseconds(200))
        guard !Task.isCancelled else {
            return
        }

        let found = await state.attempt("Searching the decks") {
            try await state.engine.send("decks", ["search": .string(search)], as: DeckLibrary.self)
        }
        if !Task.isCancelled, let found {
            searchResults = found
        }
    }

    /// Makes a deck of the learner's own and opens it.
    /// - Returns: Whether the deck was made, so the editor can close.
    private func makeDeck(_ fields: DeckEditor.Fields) async -> Bool {
        let created = await state.attempt("Making the deck") {
            try await state.engine.send("deck.create", fields.engineRequest, as: DeckDetail.self)
        }
        guard let created else {
            return false
        }
        ownDecksVersion += 1
        openedPages.append(.deck(created.id))
        return true
    }
}

/// The pages the Decks page can push.
enum DeckRoute: Hashable {
    /// A deck, by its id.
    case deck(String)
    /// A kanji of a deck, opened as a page of its own.
    case character(String)
}

/// New Deck: a round glass button right of the search in the window's corner.
private struct NewDeckButton: View {
    let action: () -> Void

    var body: some View {
        GlassCircleButton(systemImage: "plus", action: action)
            .keyboardShortcut("n", modifiers: [.command, .shift])
            .help("New Deck (⇧⌘N)")
            .accessibilityLabel("New Deck")
    }
}

/// A spinner filling the space it is given, while something loads.
struct LoadingIndicator: View {
    var body: some View {
        ProgressView()
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}
