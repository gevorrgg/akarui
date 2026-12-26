import SwiftUI

/// Lessons for the current script, one JLPT level or kana group at a time.
/// Opening a lesson pushes its page; Back returns here as it was.
struct DeckLibraryPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @State private var openedPages: [DeckRoute] = []
    /// The visible script changes only when its complete library arrives. The selector may
    /// already be pointing at a different script while the engine is answering.
    @State private var library: DeckLibrary?
    @State private var searchResults: DeckLibrary?
    @State private var typedSearch = ""
    @State private var newLesson: DeckEditor.Fields?
    /// Goes up whenever a deck of the learner's own is made, changed or deleted.
    @State private var ownDecksVersion = 0
    /// The level last shown, for the next time the page opens.
    @AppStorage("decks.level") private var savedLevel = 5
    /// The level shown. Kept in the view's own state rather than read from the defaults, so that
    /// choosing a level changes it inside the choice's animation, the first time as every time.
    @State private var shownLevel: Int?
    /// Choosing a kana group must not replace the last JLPT level.
    @State private var shownKanaGroup: Int?
    @State private var lastScriptSwitch: ContinuousClock.Instant?
    private static let fadeSeconds = 0.14

    var body: some View {
        PageNavigationStack(path: $openedPages) {
            listWithControls
                .navigationTitle("Lessons")
                .pageHeader(title: "Lessons", search: $typedSearch, prompt: "Search lessons") {
                    NewDeckButton {
                        if let library { newLesson = DeckEditor.Fields(in: library) }
                    }
                    .disabled(library?.script != state.libraryScript)
                } controls: {
                    levelControls
                        .frame(maxWidth: .infinity)
                        .padding(.top, 8)
                        .padding(.bottom, 4)
                }
                .navigationDestination(for: DeckRoute.self, destination: page(for:))
        }
        .pageLoading(library == nil)
        .onChange(of: state.libraryScript) {
            openedPages = []
        }
        .sheet(item: $newLesson) { fields in
            DeckEditor(title: "New Lesson", deck: fields, save: makeDeck)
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

    /// The decks, scrolling softly away under the page's header.
    private var listWithControls: some View {
        deckList
            .softWindowTop()
            .characterPeekHost()
            .task(id: reloadKey) {
                await loadLibrary()
            }
            .task(id: "\(typedSearch)|\(reloadKey)") {
                await searchWhenTypingPauses()
            }
    }

    // MARK: - Level controls

    /// Fit the two visible groups as one unit. Keep the same script control when the
    /// second group changes width or wraps so the highlight can follow the selection.
    private var levelControls: some View {
        VStack(spacing: isPhone ? 6 : 12) {
            CenteredFlowLayout(spacing: 16, lineSpacing: isPhone ? 6 : 12) {
                selector(PageChoice.libraryScript(state))
                ZStack {
                    if let choice = levelChoice {
                        selector(choice)
                            .id(choice.id)
                            .transition(.opacity)
                    }
                }
                .disabled(isSearching)
                .allowsHitTesting(library?.script == state.libraryScript)
            }
            .padding(.horizontal, 16)
            levelLearnedCount
        }
        .animation(libraryFade, value: levelChoice?.id)
    }

    @ViewBuilder
    private func selector(_ choice: PageChoice) -> some View {
        if isPhone {
            choice.asMenu
        } else {
            choice.asGlassChoice
        }
    }

    private var levelChoice: PageChoice? {
        guard let library, let levels = library.levels else {
            return nil
        }
        let choices = levels.map { Choice(value: JSONValue($0.level), label: $0.name.replacingOccurrences(of: "JLPT ", with: "")) }
        let label = library.isKana ? "Kana group" : "JLPT level"
        return PageChoice(label: label, choices: choices, chosenValue: String(chosenLevel)) { newValue in
            guard let newLevel = Int(newValue) else { return }
            if library.isKana {
                shownKanaGroup = newLevel
            } else {
                shownLevel = newLevel
                savedLevel = newLevel
            }
        }
    }

    /// Reserve a line for progress so a search or a script switch cannot move the list.
    private var levelLearnedCount: some View {
        ZStack {
            if !isSearching, let level = chosenLevelOfLibrary {
                LearnedCountLine(learned: level.learnedCount, total: level.totalCount)
                    .id(listIdentity)
                    .transition(.opacity)
            }
        }
        .frame(minHeight: 16)
        .animation(libraryFade, value: listIdentity)
    }

    // MARK: - Lists

    @ViewBuilder
    private var deckList: some View {
        ZStack {
            // Keep the last complete list while input is being debounced. A spinner
            // here used to replace the whole list on every keystroke.
            if isSearching, let searchResults, let lessons = searchResults.results {
                searchResultList(lessons, for: searchResults)
            } else if let library, let level = chosenLevelOfLibrary {
                // Keep the header and the outer navigation stack in place.
                levelList(library, level: level)
                    .id(listIdentity)
                    .transition(.opacity)
            } else {
                LoadingIndicator()
            }
        }
        .animation(libraryFade, value: listIdentity)
        .allowsHitTesting(canOpenVisibleLessons)
        .frame(maxHeight: .infinity)
    }

    private func levelList(_ library: DeckLibrary, level: DeckLevel) -> some View {
        #if os(macOS)
        LessonList(custom: library.custom ?? [], level: level, open: openDeck)
        #else
        Form {
            if let ownDecks = library.custom, !ownDecks.isEmpty {
                FormSection(title: "My Lessons") {
                    ForEach(ownDecks) { deck in DeckRow(deck: deck, open: openDeck) }
                }
            }

            FormSection(title: level.name, footer: level.description) {
                ForEach(level.decks) { deck in DeckRow(deck: deck, open: openDeck) }
            }
        }
        .akaruiForm()
        #endif
    }

    @ViewBuilder
    private func searchResultList(_ lessons: [DeckSummary], for results: DeckLibrary) -> some View {
        if lessons.isEmpty {
            ContentUnavailableView.search(text: results.search)
        } else {
            Form {
                let footer = results.isKana ? "Searched in row names, kana and romaji."
                    : "Searched in lesson names, topics and related words, and in what each kanji means."
                FormSection(title: "Lessons", footer: footer) {
                    ForEach(lessons) { deck in DeckRow(deck: deck, showsLevel: true, open: openDeck) }
                }
            }
            .akaruiForm()
        }
    }

    // MARK: - State

    /// Compact displays use menus rather than long runs of segments.
    private var isPhone: Bool {
        #if os(iOS)
        sizeClass == .compact
        #else
        false
        #endif
    }

    private var chosenLevel: Int {
        if let library, library.isKana, let levels = library.levels {
            let next = levels.first { $0.decks.contains(where: \.isNext) }
            return shownKanaGroup ?? next?.level ?? levels.first?.level ?? savedLevel
        }
        return shownLevel ?? savedLevel
    }

    private var chosenLevelOfLibrary: DeckLevel? {
        let levels = library?.levels ?? []
        return levels.first { $0.level == chosenLevel } ?? levels.first
    }

    private var trimmedSearch: String {
        typedSearch.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    private var isSearching: Bool { !trimmedSearch.isEmpty }

    private var listIdentity: String {
        "\(library?.script ?? "")|\(chosenLevel)"
    }

    private var libraryFade: Animation? {
        reduceMotion ? nil : akarui.animation(.easeOut(duration: Self.fadeSeconds))
    }

    /// Stale results are kept for layout only, including during keyboard navigation.
    private var canOpenVisibleLessons: Bool {
        library?.script == state.libraryScript && (!isSearching || searchResults?.search == trimmedSearch)
    }

    private func openDeck(_ id: String) {
        guard canOpenVisibleLessons else { return }
        openedPages.append(.deck(id))
    }

    // MARK: - Talking to the engine

    /// Browsing a different script changes the list, not what the learner studies automatically.
    private var reloadKey: String {
        let script = state.libraryScript
        let groups = state.settings?.study.kanaGroups.joined(separator: ",") ?? ""
        return "\(state.progressVersion)|\(state.sessionTypesVersion)|\(ownDecksVersion)|\(script)|\(groups)"
    }

    private func loadLibrary() async {
        let script = state.libraryScript
        guard !Task.isCancelled else { return }
        let loaded = await state.attempt("Loading the lessons") {
            try await state.engine.lessons(script: script)
        }
        guard !Task.isCancelled, script == state.libraryScript, let loaded, loaded != library else { return }
        guard let previous = library, previous.script != loaded.script else {
            library = loaded
            return
        }

        // A second click can arrive before the previous cross-fade ends. Applying that
        // choice immediately avoids overlaying three sets of text or delaying the input.
        let now = ContinuousClock.now
        var transition = Transaction()
        if let lastScriptSwitch, lastScriptSwitch.duration(to: now) < .seconds(Self.fadeSeconds) {
            transition.disablesAnimations = true
        }
        withTransaction(transition) {
            lastScriptSwitch = now
            typedSearch = ""
            searchResults = nil
            shownKanaGroup = nil
            library = loaded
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

        let script = state.libraryScript
        let found = await state.attempt("Searching the lessons") {
            try await state.engine.lessons(script: script, search: search)
        }
        if !Task.isCancelled, script == state.libraryScript, let found {
            searchResults = found
        }
    }

    /// Makes a deck of the learner's own and opens it.
    /// - Returns: Whether the deck was made, so the editor can close.
    private func makeDeck(_ fields: DeckEditor.Fields) async -> Bool {
        let created = await state.attempt("Making the lesson") {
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
            .help("New Lesson (⇧⌘N)")
            .accessibilityElement(children: .ignore)
            .accessibilityAddTraits(.isButton)
            .accessibilityIdentifier("New Lesson")
            .accessibilityLabel("New Lesson")
    }
}

/// A spinner filling the space it is given, while something loads.
struct LoadingIndicator: View {
    var body: some View {
        ProgressView()
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}
