import SwiftUI

/// The Cards page: every character, by script and level, each with a line under it that grows as
/// it becomes familiar. Choosing another level slides the new cards in like the next slide; the
/// controls stay where they are.
///
/// A chosen character opens:
/// - on the Mac, as a page of its own, with Back to the cards (holding a card down peeks at it);
/// - where there is room (iPad, the inner display of iPhone Duo), in an inspector beside the cards,
///   so the learner can go through them one after another;
/// - on narrow screens, as a sheet.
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
    #if os(macOS)
    @State private var openedCharacters: [String] = []
    #else
    @State private var inspectedCharacter: String?
    #endif

    var body: some View {
        #if os(macOS)
        PageNavigationStack(path: $openedCharacters) {
            cardsWithControls
                .characterPeekHost()
                .navigationDestination(for: String.self) { symbol in
                    CharacterSheet(symbol: symbol, isPage: true)
                }
        }
        .pageLoading(cards == nil)
        #else
        NavigationStack {
            Group {
                if sizeClass == .compact {
                    cardsWithControls
                        .characterPeekHost()
                        .navigationTitle("Cards")
                        .sheet(isPresented: isInspectorShown) {
                            if let inspectedCharacter {
                                CharacterSheet(symbol: inspectedCharacter)
                            }
                        }
                } else {
                    cardsWithControls
                        .characterPeekHost()
                        .navigationTitle("Cards")
                        .inspector(isPresented: isInspectorShown) {
                            if let inspectedCharacter {
                                CharacterSheet(symbol: inspectedCharacter, isInInspector: true)
                                    .inspectorColumnWidth(min: 320, ideal: 400, max: 560)
                            }
                        }
                }
            }
        }
        #endif
    }

    /// The cards scroll away under the page's header (title, search and controls) into a haze of
    /// the page's colour, as the decks do under theirs.
    private var cardsWithControls: some View {
        cardGrid
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            .balancedPageHeader(title: "Cards", search: $typedSearch, prompt: "Meaning, reading or kanji") {
                ExamLauncher(open: showExam).disabled(!canOpenExam)
            } controls: {
                CardsControls(
                    pageChoices: pageChoices,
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
            .onChange(of: state.libraryScript) { previous, current in
                slidesForward = PageChoice.isMovingForward(in: PageChoice.libraryScript(state).choices, from: previous, to: current)
                typedSearch = ""
                query.search = ""
                #if os(macOS)
                openedCharacters = []
                #else
                inspectedCharacter = nil
                #endif
            }
            .task(id: reloadKey) {
                await loadCards()
            }
            .task(id: typedSearch) {
                await searchWhenTypingPauses()
            }
    }

    @ViewBuilder
    private var cardGrid: some View {
        if let cards {
            CharacterTileGrid(tiles: cards.tiles, kanaRows: cards.kanaRows, groupKey: groupKey(of: cards), transition: slideTransition,
                              chosenSymbol: chosenCharacter, open: openCharacter)
        } else {
            // A view even before the first cards: the controls above, and the loading, hang on it.
            Color.clear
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
        "\(cards.script)|\(cards.level)|\(cards.filter)"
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
        }
    }

    // MARK: - Exam

    /// A visible grid can lag while a new selection or a debounced search is loading.
    private var isCurrent: Bool {
        loadedKey == reloadKey && typedSearch == query.search
    }

    private var canOpenExam: Bool {
        guard isCurrent, let cards, !cards.tiles.isEmpty else { return false }
        return cards.search.isEmpty || searchOptions?.modes.isEmpty == false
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
        #if os(macOS)
        openedCharacters.append(symbol)
        #else
        inspectedCharacter = symbol
        #endif
    }

    #if os(iOS)
    private var isInspectorShown: Binding<Bool> {
        Binding(get: { inspectedCharacter != nil }, set: { isShown in if !isShown { inspectedCharacter = nil } })
    }
    #endif

    // MARK: - Loading

    private var reloadKey: String {
        "\(state.libraryScript)|\(query.level)|\(query.filter)|\(query.search)|\(state.progressVersion)"
    }

    private func loadCards() async {
        let requestedKey = reloadKey
        let request = query.engineRequest(script: state.libraryScript)
        let loaded = await state.attempt("Loading the cards") {
            try await state.engine.cards(request)
        }
        guard let loaded, !Task.isCancelled, reloadKey == requestedKey else { return }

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

        // Search spans the whole dictionary, but an exam only uses the open category.
        // Render matches first; keep only the launcher disabled while checking eligibility.
        guard !loaded.search.isEmpty, !loaded.tiles.isEmpty else { return }
        let options = await state.attempt("Checking exam availability") {
            try await state.engine.send("exam.options", request, as: ExamOptions.self)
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
        var shownQuery = query
        let engineChangedSomething = shownQuery.level != loaded.level || shownQuery.filter != loaded.filter
        if engineChangedSomething {
            shownQuery.level = loaded.level
            shownQuery.filter = loaded.filter
            query = shownQuery
        }
    }

    /// Searches when typing pauses, not on every key.
    private func searchWhenTypingPauses() async {
        try? await Task.sleep(for: .milliseconds(250))
        guard !Task.isCancelled else {
            return
        }
        query.search = typedSearch
    }
}

/// Choices local to Cards. The script itself is shared with Lessons.
private struct CardQuery: Equatable {
    /// The JLPT level, 5 (N5) to 1; for kanji only.
    var level = 5
    var filter = "all"
    var search = ""

    /// The `browse` request for the engine.
    func engineRequest(script: String) -> [String: JSONValue] {
        [
            "script": .string(script),
            "level": JSONValue(level),
            "filter": .string(filter),
            "search": .string(search),
        ]
    }
}
