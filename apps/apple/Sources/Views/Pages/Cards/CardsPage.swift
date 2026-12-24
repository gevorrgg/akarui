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
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @State private var query: CardQuery?
    @State private var typedSearch = ""
    @State private var cards: BrowseState?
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
            .cornerSearch(title: "Cards", text: $typedSearch, prompt: "Meaning, reading or kanji", onPhoneToo: true)
        }
        #endif
    }

    /// The cards scroll away under the controls and the toolbar into a haze of the page's colour,
    /// as the decks do under their levels.
    private var cardsWithControls: some View {
        cardGrid
            .contentMargins(.horizontal, 16, for: .scrollContent)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            .softTopBar {
                CardsControls(
                    pageChoices: pageChoices,
                    cards: cards,
                    slideTransition: slideTransition,
                    hasRoomForGlassChoices: hasRoomForGlassChoices
                )
                .padding(.horizontal, 16)
                .padding(.top, controlsTopPadding)
                .padding(.bottom, 10)
                .background(PageHaze(color: akarui.colors.page))
            }
            .softWindowTop()
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            .background(akarui.colors.page)
            #if os(macOS)
            .cornerSearch(text: $typedSearch, prompt: "Meaning, reading or kanji")
            #endif
            .onAppear(perform: startQueryIfNeeded)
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
            CharacterTileGrid(tiles: cards.tiles, groupKey: groupKey(of: cards), transition: slideTransition,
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
        .nextSlide(movesForward: slidesForward, usesAnimations: akarui.usesAnimations)
    }

    // MARK: - Choices

    /// The script, the level (kanji only) and the filter, in that order.
    private var pageChoices: [PageChoice] {
        let shownQuery = query ?? CardQuery(script: "kanji")
        var choices = [
            pageChoice("Script", CardQuery.scriptChoices, shownQuery.script) { $0.script = $1 },
        ]
        if shownQuery.script == "kanji", !kanjiLevelChoices.isEmpty {
            choices.append(pageChoice("Level", kanjiLevelChoices, String(shownQuery.level)) { $0.level = Int($1) ?? 5 })
        }
        if !filterChoices.isEmpty {
            choices.append(pageChoice("Show", filterChoices, shownQuery.filter) { $0.filter = $1 })
        }
        return choices
    }

    private func pageChoice(_ label: String, _ choices: [Choice], _ chosenValue: String,
                            change: @escaping (inout CardQuery, String) -> Void) -> PageChoice {
        PageChoice(label: label, choices: choices, chosenValue: chosenValue) { newValue in
            slidesForward = PageChoice.isMovingForward(in: choices, from: chosenValue, to: newValue)
            var changedQuery = query ?? CardQuery(script: "kanji")
            change(&changedQuery, newValue)
            query = changedQuery
        }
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

    private func startQueryIfNeeded() {
        if query == nil {
            query = CardQuery(script: state.settings?.study.script ?? "kanji")
        }
    }

    private var reloadKey: String {
        guard let query else {
            return ""
        }
        return "\(query.script)|\(query.level)|\(query.filter)|\(query.search)|\(state.progressVersion)"
    }

    private func loadCards() async {
        guard let query else {
            return
        }

        let loaded = await state.attempt("Loading the cards") {
            try await state.engine.send("browse", query.engineRequest, as: BrowseState.self)
        }
        guard let loaded, !Task.isCancelled else {
            return
        }

        rememberChoices(from: loaded)
        acceptEngineCorrections(from: loaded)
        withAnimation(akarui.animation(.easeOut(duration: 0.24))) {
            cards = loaded
        }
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
        guard var shownQuery = query, shownQuery.script == loaded.script else {
            return
        }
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
        guard !Task.isCancelled, query != nil else {
            return
        }
        query?.search = typedSearch
    }
}

/// What the learner asked to see on the Cards page: a script, a level, a filter and a search.
private struct CardQuery: Equatable {
    static let scriptChoices = [
        Choice(value: "kanji", label: "Kanji"),
        Choice(value: "hiragana", label: "Hiragana"),
        Choice(value: "katakana", label: "Katakana"),
    ]

    var script: String
    /// The JLPT level, 5 (N5) to 1; for kanji only.
    var level = 5
    var filter = "all"
    var search = ""

    /// The `browse` request for the engine.
    var engineRequest: [String: JSONValue] {
        [
            "script": .string(script),
            "level": JSONValue(level),
            "filter": .string(filter),
            "search": .string(search),
        ]
    }
}
