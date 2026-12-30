import SwiftUI

/// The window owns the browser, not the visible grid. Switching sections keeps
/// the current response, the query it answers and both independent scroll positions.
@MainActor @Observable
final class CardsBrowser {
    var query = CardQuery()
    var typedSearch = ""
    var cards: BrowseState?
    var loadedKey: String?
    @ObservationIgnored fileprivate var lastLoad = PageFreshness<String>()
    var searchOptions: ExamOptions?
    var slidesForward = true
    /// The level and filter choices, kept from the last cards shown, so that the controls stay as
    /// they are while other cards load: only the chosen one moves.
    var kanjiLevelChoices: [Choice] = []
    var filterChoices: [Choice] = []
    let wordPosition = PageViewport()
    let characterPosition = PageViewport()
    #if os(iOS)
    var inspectedCharacter: String?
    #endif

    func resetPaging() {
        query.offset = 0
        wordPosition.reset()
        characterPosition.reset()
    }

    /// Import and sync can switch the script while a different page is visible.
    func changeScript(in state: AppState, from previous: String, to current: String) {
        slidesForward = PageChoice.isMovingForward(in: PageChoice.libraryScript(state).choices, from: previous, to: current)
        resetPaging()
        #if os(iOS)
        inspectedCharacter = nil
        #endif
    }

    /// Construct the controls and the first grid from the very same engine response.
    init(initialCards: BrowseState? = nil) {
        cards = initialCards
        filterChoices = initialCards?.filters ?? []
        if let initialCards, initialCards.script == "kanji" {
            kanjiLevelChoices = initialCards.levels
        }
    }
}

/// The four library categories share navigation, search, filters and one exam scope.
/// Word identities never double as character routes, even for single-kanji words.
struct CardsPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @Environment(Navigator.self) private var navigator
    @IsShownPage private var isShown: Bool
    @Bindable var browser: CardsBrowser
    @State private var examSelection: ExamSelection?

    var body: some View {
        cardsWithControls
            #if os(iOS)
            .navigationTitle("Cards")
            .inspector(isPresented: isInspectorShown) {
                if let inspectedCharacter = browser.inspectedCharacter {
                    CharacterSheet(symbol: inspectedCharacter, isInInspector: true)
                        .inspectorColumnWidth(min: 320, ideal: 400, max: 560)
                }
            }
            .background(akarui.colors.page.ignoresSafeArea())
            #endif
    }

    /// The cards scroll away under the page's header (title, search and controls) into a haze of
    /// the page's colour, as the decks do under theirs.
    private var cardsWithControls: some View {
        cardGrid
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            #if os(iOS)
            .background(akarui.colors.page)
            #endif
            .balancedPageHeader(title: "Cards", search: $browser.typedSearch, prompt: state.libraryScript == "words" ? "Writing, reading or meaning" : "Meaning, reading or kanji") {
                if !examInFilters { examButton }
            } controls: {
                CardsControls(
                    pageChoices: pageChoices,
                    savedOnly: Binding(get: { browser.query.savedOnly }, set: {
                        browser.query.savedOnly = $0
                        browser.resetPaging()
                    }),
                    cards: browser.cards,
                    isCurrent: isCurrent,
                    slideTransition: slideTransition,
                    hasRoomForGlassChoices: hasRoomForGlassChoices
                ) {
                    #if os(iOS)
                    if #available(iOS 26, *), examInFilters {
                        examButton.buttonStyle(.glass).controlSize(.small)
                    }
                    #endif
                }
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
            .task(id: isShown ? reloadKey : nil) {
                if isShown { await loadCards() }
            }
            .task(id: isShown ? browser.typedSearch : nil) {
                if isShown { await searchWhenTypingPauses() }
            }
    }

    @ViewBuilder
    private var cardGrid: some View {
        if let cards = browser.cards, cards.script == state.libraryScript {
            if cards.script == "words" {
                WordCatalogue(cards: cards, offset: $browser.query.offset, viewport: browser.wordPosition) { id in
                    navigator.cardsPath.append(.word(id))
                }
                .disabled(!isCurrent)
            } else {
                CharacterTileGrid(tiles: cards.tiles, kanaRows: cards.kanaRows, emptyText: cards.emptyText,
                                  groupKey: groupKey(of: cards), transition: slideTransition,
                                  chosenSymbol: chosenCharacter, open: openCharacter, viewport: browser.characterPosition)
                    .disabled(!isCurrent)
            }
        } else {
            ProgressView().frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    // MARK: - Layout

    /// Compact search takes over the whole toolbar. Keep the exam available
    /// alongside the filters without asking the learner to clear the query.
    private var examInFilters: Bool {
        #if os(iOS)
        if #available(iOS 26, *) {
            return !browser.typedSearch.isEmpty && (UIDevice.current.userInterfaceIdiom == .phone || sizeClass != .regular)
        }
        #endif
        return false
    }

    private var examButton: some View {
        ExamLauncher(open: showExam).disabled(!canOpenExam)
    }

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
        .nextSlide(movesForward: browser.slidesForward, usesAnimations: akarui.usesAnimations && !reduceMotion)
    }

    // MARK: - Choices

    /// The script, the level (kanji only) and the filter, in that order.
    private var pageChoices: [PageChoice] {
        var choices = [PageChoice.libraryScript(state)]
        if state.libraryScript == "kanji", !browser.kanjiLevelChoices.isEmpty {
            choices.append(pageChoice("Level", browser.kanjiLevelChoices, String(browser.query.level)) { $0.level = Int($1) ?? 5 })
        }
        if !browser.filterChoices.isEmpty {
            choices.append(pageChoice("Show", browser.filterChoices, browser.query.filter) { $0.filter = $1 })
        }
        return choices
    }

    private func pageChoice(_ label: String, _ choices: [Choice], _ chosenValue: String,
                            change: @escaping (inout CardQuery, String) -> Void) -> PageChoice {
        PageChoice(label: label, choices: choices, chosenValue: chosenValue) { newValue in
            browser.slidesForward = PageChoice.isMovingForward(in: choices, from: chosenValue, to: newValue)
            change(&browser.query, newValue)
            browser.resetPaging()
        }
    }

    // MARK: - Exam

    /// A visible grid can lag while a new selection or a debounced search is loading.
    private var isCurrent: Bool {
        browser.loadedKey == reloadKey && browser.typedSearch == browser.query.search
    }

    private var canOpenExam: Bool {
        guard isCurrent, let cards = browser.cards, cards.resultCount > 0 else { return false }
        return !needsOptions(cards) || browser.searchOptions?.modes.isEmpty == false
    }

    private func needsOptions(_ cards: BrowseState) -> Bool {
        // A global character search can return matches outside this alphabet or JLPT
        // level. Words are already scoped; building a full vocabulary exam here would
        // unnecessarily load every level just to display the first dictionary page.
        cards.script != "words" && !cards.search.isEmpty
    }

    private func showExam() {
        guard canOpenExam else { return }
        examSelection = ExamSelection(scope: browser.query.engineRequest(script: state.libraryScript), searchOptions: browser.searchOptions)
    }

    // MARK: - Opening a character

    private var chosenCharacter: String? {
        #if os(macOS)
        nil
        #else
        browser.inspectedCharacter
        #endif
    }

    private func openCharacter(_ symbol: String) {
        #if os(iOS)
        if sizeClass == .regular {
            browser.inspectedCharacter = symbol
            return
        }
        #endif
        navigator.cardsPath.append(.character(symbol))
    }

    #if os(iOS)
    private var isInspectorShown: Binding<Bool> {
        Binding(get: { browser.inspectedCharacter != nil }, set: { isShown in if !isShown { browser.inspectedCharacter = nil } })
    }
    #endif

    // MARK: - Loading

    private var reloadKey: String {
        let query = browser.query
        let savedVersion = query.savedOnly ? state.marks.revision : state.marks.difficultyRevision
        return "\(state.libraryScript)|\(query.level)|\(query.filter)|\(query.savedOnly)|\(savedVersion)|\(query.offset)|\(state.progressVersion)|\(query.search)"
    }

    private func loadCards() async {
        let requestedKey = reloadKey
        guard !Task.isCancelled, !browser.lastLoad.contains(requestedKey) else { return }
        let request = browser.query.browseRequest(script: state.libraryScript)
        let examScope = browser.query.engineRequest(script: state.libraryScript)
        let loaded = await state.attempt("Loading the cards") {
            try await state.engine.cards(request)
        }
        guard let loaded, !Task.isCancelled, reloadKey == requestedKey else { return }

        // Removing the last bookmark on a page can move the last match to a previous page.
        if loaded.script == "words", browser.query.offset > 0, loaded.entries.isEmpty {
            browser.query.offset = max(0, loaded.resultCount - 1) / CardQuery.pageSize * CardQuery.pageSize
            browser.wordPosition.reset()
            return
        }

        rememberChoices(from: loaded)
        acceptEngineCorrections(from: loaded)
        // The previous query is no longer on screen. If we leave while exam
        // eligibility is pending, neither query is complete enough to reuse.
        browser.lastLoad = PageFreshness()
        browser.searchOptions = nil
        browser.loadedKey = reloadKey
        if browser.cards != loaded {
            let motion = browser.cards == nil || reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.18))
            withAnimation(motion) {
                browser.cards = loaded
            }
        }

        // Render matches first; keep only the launcher disabled while checking eligibility.
        guard needsOptions(loaded), loaded.resultCount > 0 else {
            browser.lastLoad.confirm(reloadKey)
            return
        }
        let options = await state.attempt("Checking exam availability") {
            try await state.engine.send("exam.options", examScope, as: ExamOptions.self)
        }
        guard !Task.isCancelled, reloadKey == requestedKey, let options else { return }
        browser.searchOptions = options
        browser.lastLoad.confirm(requestedKey)
    }

    private func rememberChoices(from loaded: BrowseState) {
        if loaded.script == "kanji", loaded.levels != browser.kanjiLevelChoices {
            browser.kanjiLevelChoices = loaded.levels
        }
        if loaded.filters != browser.filterChoices {
            browser.filterChoices = loaded.filters
        }
    }

    /// The engine has the last word on the level and the filter: one may no longer be offered.
    private func acceptEngineCorrections(from loaded: BrowseState) {
        if loaded.script == "kanji", browser.query.level != loaded.level { browser.query.level = loaded.level }
        if browser.query.filter != loaded.filter { browser.query.filter = loaded.filter }
    }

    /// Searches when typing pauses, not on every key.
    private func searchWhenTypingPauses() async {
        guard browser.typedSearch != browser.query.search else { return }
        if !browser.typedSearch.isEmpty { try? await Task.sleep(for: .milliseconds(180)) }
        guard !Task.isCancelled else {
            return
        }
        browser.query.search = browser.typedSearch
        browser.resetPaging()
    }
}
