import SwiftUI

/// The four library categories share navigation, search, filters and one exam scope.
/// Word identities never double as character routes, even for single-kanji words.
struct CardsPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @State private var query = CardQuery()
    @State private var typedSearch = ""
    @State private var cards: BrowseState?
    @State private var loadedKey: String?
    @State private var searchOptions: ExamOptions?
    @State private var examSelection: ExamSelection?
    @State private var slidesForward = true
    /// The level and filter choices, kept from the last cards shown, so that the controls stay as
    /// they are while other cards load: only the chosen one moves.
    @State private var kanjiLevelChoices: [Choice] = []
    @State private var filterChoices: [Choice] = []
    @State private var path: [Route] = []
    @State private var wordPosition = ScrollPosition(edge: .top)
    @State private var characterPosition = ScrollPosition(edge: .top)
    #if os(iOS)
    @State private var inspectedCharacter: String?
    #endif

    /// Construct the controls and the first grid from the very same engine response.
    init(initialCards: BrowseState? = nil) {
        _cards = State(initialValue: initialCards)
        _filterChoices = State(initialValue: initialCards?.filters ?? [])
        if let initialCards, initialCards.script == "kanji" {
            _kanjiLevelChoices = State(initialValue: initialCards.levels)
        }
    }

    private enum Route: Hashable {
        case word(String)
        case character(String)
    }

    var body: some View {
        PageNavigationStack(path: $path) {
            cardsWithControls
                #if os(iOS)
                .navigationTitle("Cards")
                .inspector(isPresented: isInspectorShown) {
                    if let inspectedCharacter {
                        CharacterSheet(symbol: inspectedCharacter, isInInspector: true)
                            .inspectorColumnWidth(min: 320, ideal: 400, max: 560)
                    }
                }
                #endif
                .navigationDestination(for: Route.self) { route in
                    switch route {
                    case .word(let id):
                        DictionaryWordPage(id: id) { symbol in path.append(.character(symbol)) }
                    case .character(let symbol):
                        CharacterSheet(symbol: symbol, isPage: true)
                    }
                }
        }
        .onChange(of: state.libraryScript) { previous, current in
            slidesForward = PageChoice.isMovingForward(in: PageChoice.libraryScript(state).choices, from: previous, to: current)
            resetPaging()
            path = []
            #if os(iOS)
            inspectedCharacter = nil
            #endif
        }
    }

    /// The cards scroll away under the page's header (title, search and controls) into a haze of
    /// the page's colour, as the decks do under theirs.
    private var cardsWithControls: some View {
        cardGrid
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            .balancedPageHeader(title: "Cards", search: $typedSearch, prompt: state.libraryScript == "words" ? "Writing, reading or meaning" : "Meaning, reading or kanji") {
                ExamLauncher(open: showExam).disabled(!canOpenExam)
            } controls: {
                CardsControls(
                    pageChoices: pageChoices,
                    savedOnly: Binding(get: { query.savedOnly }, set: {
                        query.savedOnly = $0
                        resetPaging()
                    }),
                    cards: cards,
                    isCurrent: isCurrent,
                    slideTransition: slideTransition,
                    hasRoomForGlassChoices: hasRoomForGlassChoices
                )
                .padding(.horizontal, 16)
                .padding(.top, controlsTopPadding)
                .padding(.bottom, 10)
            }
            .sheet(item: $examSelection) { selection in
                ExamSetup(selection: selection)
            }
            .softWindowTop()
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            .background(akarui.colors.page)
            .task(id: reloadKey) {
                await loadCards()
            }
            .task(id: typedSearch) {
                await searchWhenTypingPauses()
            }
    }

    @ViewBuilder
    private var cardGrid: some View {
        if let cards, cards.script == state.libraryScript {
            if cards.script == "words" {
                WordCatalogue(cards: cards, offset: $query.offset, position: $wordPosition) { id in
                    path.append(.word(id))
                }
                .disabled(!isCurrent)
            } else {
                CharacterTileGrid(tiles: cards.tiles, kanaRows: cards.kanaRows, emptyText: cards.emptyText,
                                  groupKey: groupKey(of: cards), transition: slideTransition,
                                  chosenSymbol: chosenCharacter, open: openCharacter, scrollPosition: $characterPosition)
                    .disabled(!isCurrent)
            }
        } else {
            ProgressView().frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    // MARK: - Layout

    /// The Mac, and iPad at full or half width: room for the choices side by side.
    private var hasRoomForGlassChoices: Bool {
        #if os(macOS)
        true
        #else
        sizeClass == .regular
        #endif
    }

    private var controlsTopPadding: CGFloat {
        #if os(macOS)
        16
        #else
        hasRoomForGlassChoices ? 4 : 8
        #endif
    }

    /// A new level or filter slides in like the next slide; a search only replaces the tiles.
    private func groupKey(of cards: BrowseState) -> String {
        "\(cards.script)|\(cards.level)|\(cards.filter)|\(cards.savedOnly)"
    }

    private var slideTransition: AnyTransition {
        .nextSlide(movesForward: slidesForward, usesAnimations: akarui.usesAnimations && !reduceMotion)
    }

    // MARK: - Choices

    /// The script, the level (kanji only) and the filter, in that order.
    private var pageChoices: [PageChoice] {
        var choices = [PageChoice.libraryScript(state)]
        if state.libraryScript == "kanji", !kanjiLevelChoices.isEmpty {
            choices.append(pageChoice("Level", kanjiLevelChoices, String(query.level)) { $0.level = Int($1) ?? 5 })
        }
        if !filterChoices.isEmpty {
            choices.append(pageChoice("Show", filterChoices, query.filter) { $0.filter = $1 })
        }
        return choices
    }

    private func pageChoice(_ label: String, _ choices: [Choice], _ chosenValue: String,
                            change: @escaping (inout CardQuery, String) -> Void) -> PageChoice {
        PageChoice(label: label, choices: choices, chosenValue: chosenValue) { newValue in
            slidesForward = PageChoice.isMovingForward(in: choices, from: chosenValue, to: newValue)
            change(&query, newValue)
            resetPaging()
        }
    }

    // MARK: - Exam

    /// A visible grid can lag while a new selection or a debounced search is loading.
    private var isCurrent: Bool {
        loadedKey == reloadKey && typedSearch == query.search
    }

    private var canOpenExam: Bool {
        guard isCurrent, let cards, cards.resultCount > 0 else { return false }
        return !needsOptions(cards) || searchOptions?.modes.isEmpty == false
    }

    private func needsOptions(_ cards: BrowseState) -> Bool {
        // A global character search can return matches outside this alphabet or JLPT
        // level. Words are already scoped; building a full vocabulary exam here would
        // unnecessarily load every level just to display the first dictionary page.
        cards.script != "words" && !cards.search.isEmpty
    }

    private func showExam() {
        guard canOpenExam else { return }
        examSelection = ExamSelection(scope: query.engineRequest(script: state.libraryScript), searchOptions: searchOptions)
    }

    // MARK: - Opening a character

    private var chosenCharacter: String? {
        #if os(macOS)
        nil
        #else
        inspectedCharacter
        #endif
    }

    private func openCharacter(_ symbol: String) {
        #if os(iOS)
        if sizeClass == .regular {
            inspectedCharacter = symbol
            return
        }
        #endif
        path.append(.character(symbol))
    }

    #if os(iOS)
    private var isInspectorShown: Binding<Bool> {
        Binding(get: { inspectedCharacter != nil }, set: { isShown in if !isShown { inspectedCharacter = nil } })
    }
    #endif

    // MARK: - Loading

    private var reloadKey: String {
        let savedVersion = query.savedOnly ? state.marks.revision : state.marks.difficultyRevision
        return "\(state.libraryScript)|\(query.level)|\(query.filter)|\(query.savedOnly)|\(savedVersion)|\(query.offset)|\(state.progressVersion)|\(query.search)"
    }

    private func resetPaging() {
        query.offset = 0
        wordPosition.scrollTo(edge: .top)
        characterPosition.scrollTo(edge: .top)
    }

    private func loadCards() async {
        let requestedKey = reloadKey
        guard !Task.isCancelled else { return }
        let request = query.browseRequest(script: state.libraryScript)
        let examScope = query.engineRequest(script: state.libraryScript)
        let loaded = await state.attempt("Loading the cards") {
            try await state.engine.cards(request)
        }
        guard let loaded, !Task.isCancelled, reloadKey == requestedKey else { return }

        // Removing the last bookmark on a page can move the last match to a previous page.
        if loaded.script == "words", query.offset > 0, loaded.entries.isEmpty {
            query.offset = max(0, loaded.resultCount - 1) / CardQuery.pageSize * CardQuery.pageSize
            wordPosition.scrollTo(edge: .top)
            return
        }

        rememberChoices(from: loaded)
        acceptEngineCorrections(from: loaded)
        searchOptions = nil
        loadedKey = reloadKey
        if cards != loaded {
            let motion = cards == nil || reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.18))
            withAnimation(motion) {
                cards = loaded
            }
        }

        // Render matches first; keep only the launcher disabled while checking eligibility.
        guard needsOptions(loaded), loaded.resultCount > 0 else { return }
        let options = await state.attempt("Checking exam availability") {
            try await state.engine.send("exam.options", examScope, as: ExamOptions.self)
        }
        guard !Task.isCancelled, reloadKey == requestedKey else { return }
        searchOptions = options
    }

    private func rememberChoices(from loaded: BrowseState) {
        if loaded.script == "kanji", loaded.levels != kanjiLevelChoices {
            kanjiLevelChoices = loaded.levels
        }
        if loaded.filters != filterChoices {
            filterChoices = loaded.filters
        }
    }

    /// The engine has the last word on the level and the filter: one may no longer be offered.
    private func acceptEngineCorrections(from loaded: BrowseState) {
        if loaded.script == "kanji", query.level != loaded.level { query.level = loaded.level }
        if query.filter != loaded.filter { query.filter = loaded.filter }
    }

    /// Searches when typing pauses, not on every key.
    private func searchWhenTypingPauses() async {
        guard typedSearch != query.search else { return }
        if !typedSearch.isEmpty { try? await Task.sleep(for: .milliseconds(180)) }
        guard !Task.isCancelled else {
            return
        }
        query.search = typedSearch
        resetPaging()
    }
}
