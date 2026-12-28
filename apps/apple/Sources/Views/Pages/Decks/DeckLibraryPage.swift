import SwiftUI

/// Lessons for one library category, including the personal course and vocabulary topics.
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
    /// A library choice never changes Cards or the script used by Learn.
    @State private var category = "path"
    @State private var searches: [String: String] = [:]
    @State private var positions = LessonPositions()
    @State private var disclosures = PathDisclosures()
    @State private var creatingIn: String?
    @State private var newLesson: DeckEditor.Fields?
    /// Goes up whenever a deck of the learner's own is made, changed or deleted.
    @State private var ownDecksVersion = 0
    @Environment(\.dynamicTypeSize) private var textSize
    @State private var lastScriptSwitch: ContinuousClock.Instant?
    private static let fadeSeconds = 0.14

    init(initialLibrary: DeckLibrary? = nil) {
        _library = State(initialValue: initialLibrary)
        #if DEBUG && os(macOS)
        // Open a real shelf directly for window captures, only on a disposable profile.
        let process = ProcessInfo.processInfo
        guard process.arguments.contains("-AkaruiFreshProgress"),
              let shelf = process.environment["AKARUI_GALLERY_LESSONS"],
              ["path", "kanji", "hiragana", "katakana", "words"].contains(shelf) else { return }
        if initialLibrary?.script != shelf { _library = State(initialValue: nil) }
        _category = State(initialValue: shelf)
        if let query = process.environment["AKARUI_GALLERY_SEARCH"], !query.isEmpty {
            _searches = State(initialValue: [shelf: query])
        }
        #endif
    }

    var body: some View {
        PageNavigationStack(path: $openedPages) {
            listWithControls
                .navigationTitle("Lessons")
                .pageHeader(title: "Lessons", search: searchBinding, prompt: "Search lessons") {
                    if let library { CourseProgressButton(completion: library.overall) }
                } trailing: {
                    NewDeckButton(categories: category == "path" ? state.engine.libraryCategories : [],
                                  choose: { creatingIn = $0 }) {
                        if let library { newLesson = DeckEditor.Fields(in: library) }
                    }
                    .disabled(library?.script != category || creatingIn != nil)
                } controls: {
                    levelControls
                        .frame(maxWidth: .infinity)
                        .padding(.top, 8)
                        .padding(.bottom, 4)
                }
                .navigationDestination(for: DeckRoute.self, destination: page(for:))
        }
        .task(id: creatingIn) {
            guard let script = creatingIn else { return }
            defer { creatingIn = nil }
            let shelf = await state.attempt("Opening the lesson editor") {
                try await state.engine.lessons(script: script)
            }
            guard !Task.isCancelled, let shelf, category == "path" else { return }
            newLesson = DeckEditor.Fields(in: shelf)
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
                openWord: { id in openedPages.append(.word(id)) },
                whenChanged: { ownDecksVersion += 1 },
                whenDeleted: {
                    ownDecksVersion += 1
                    openedPages.removeAll { $0 == route }
                }
            )
        case .word(let id):
            DictionaryWordPage(id: id) { symbol in openedPages.append(.character(symbol)) }
        case .character(let symbol):
            CharacterSheet(symbol: symbol, isPage: true)
        }
    }

    /// The decks, scrolling softly away under the page's header.
    private var listWithControls: some View {
        deckList
            .softWindowTop()
            .task(id: reloadKey) {
                await loadLibrary()
            }
            .task(id: SearchKey(shelf: reloadKey, text: trimmedSearch)) {
                await searchWhenTypingPauses()
            }
    }

    /// Only the category selector participates in horizontal centring. The status
    /// belongs to the displayed response, never to an in-flight destination.
    private var levelControls: some View {
        VStack(spacing: 7) {
            selector(PageChoice(label: "Script", choices: lessonCategories, chosenValue: category) {
                if category != $0 { category = $0 }
            })
            if let progress = library?.progress {
                VStack(spacing: 3) {
                    Text(verbatim: progress.label)
                        .font(.subheadline.monospacedDigit())
                        .foregroundStyle(.secondary)
                        .multilineTextAlignment(.center)
                    LessonProgressLine(fraction: progress.fraction)
                        .frame(maxWidth: 154)
                        .accessibilityHidden(true)
                }
                .help(progress.explanation)
                .accessibilityElement(children: .combine)
                .accessibilityHint(progress.explanation)
                .accessibilityIdentifier("lessons.progress")
            }
        }
        .padding(.horizontal, 16)
    }

    @ViewBuilder
    private func selector(_ choice: PageChoice) -> some View {
        if isPhone || textSize > .large {
            choice.asMenu
        } else {
            ViewThatFits(in: .horizontal) {
                choice.asGlassChoice
                choice.asMenu
            }
        }
    }

    private var lessonCategories: [Choice] {
        [Choice(value: "path", label: "My Path")] + state.engine.libraryCategories
    }

    // MARK: - Lists

    @ViewBuilder
    private var deckList: some View {
        ZStack {
            // Keep the last complete list while input is being debounced. A spinner
            // here used to replace the whole list on every keystroke.
            if let page = visiblePage {
                if page.results?.isEmpty == true {
                    ContentUnavailableView.search(text: page.search)
                } else {
                    LessonList(library: page, disclosures: disclosures,
                               positions: positions, shelf: listIdentity, open: openDeck)
                        .id(listIdentity)
                        .transition(.opacity)
                }
            } else {
                LoadingIndicator()
            }
        }
        .animation(libraryFade, value: library?.script)
        .allowsHitTesting(canOpenVisibleLessons)
        .frame(maxHeight: .infinity)
    }

    private var visiblePage: DeckLibrary? {
        if isSearching, let searchResults, searchResults.script == library?.script { return searchResults }
        return library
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

    private var searchBinding: Binding<String> {
        let current = category
        return Binding(get: { searches[current] ?? "" }, set: { searches[current] = $0 })
    }

    private var trimmedSearch: String {
        searchBinding.wrappedValue.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    private var isSearching: Bool { !trimmedSearch.isEmpty }

    private var listIdentity: String {
        "\(library?.script ?? "")|\(visiblePage?.search ?? "")"
    }

    private var libraryFade: Animation? {
        reduceMotion ? nil : akarui.animation(.easeOut(duration: Self.fadeSeconds))
    }

    /// Stale results are kept for layout only, including during keyboard navigation.
    private var canOpenVisibleLessons: Bool {
        library?.script == category
            && (!isSearching || (searchResults?.script == category && searchResults?.search == trimmedSearch))
    }

    private func openDeck(_ id: String) {
        guard canOpenVisibleLessons else { return }
        openedPages.append(.deck(id))
    }

    // MARK: - Talking to the engine

    /// Browsing a different script changes the list, not what the learner studies automatically.
    private struct ShelfKey: Equatable {
        let category: String
        let study: StudySettings?
        let progress, profiles, personal, words, difficulty: Int
    }

    private struct SearchKey: Equatable {
        let shelf: ShelfKey
        let text: String
    }

    private var reloadKey: ShelfKey {
        ShelfKey(category: category, study: state.settings?.study, progress: state.progressVersion,
                 profiles: state.sessionTypesVersion, personal: ownDecksVersion,
                 words: category == "words" ? state.wordLessonsVersion : 0, difficulty: state.marks.difficultyRevision)
    }

    private func loadLibrary() async {
        let script = category
        guard !Task.isCancelled else { return }
        let loaded = await state.attempt("Loading the lessons") {
            try await state.engine.lessons(script: script)
        }
        guard !Task.isCancelled, script == category, let loaded else { return }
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
            if searchResults?.script != loaded.script { searchResults = nil }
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

        let script = category
        let found = await state.attempt("Searching the lessons") {
            try await state.engine.lessons(script: script, search: search)
        }
        if !Task.isCancelled, script == category, trimmedSearch == search, let found {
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
    /// A word of the lesson, identified by the dictionary.
    case word(String)
    /// A kanji of a deck, opened as a page of its own.
    case character(String)
}

/// New Deck: a round glass button right of the search in the window's corner.
private struct NewDeckButton: View {
    let categories: [Choice]
    let choose: (String) -> Void
    let action: () -> Void

    var body: some View {
        Group {
            if categories.isEmpty {
                GlassCircleButton(systemImage: "plus", action: action)
            } else {
                // Do not present an editor sheet while a modal confirmation is dismissing.
                Menu {
                    ForEach(categories, id: \.valueText) { category in
                        Button(category.label) { choose(category.valueText) }
                            .accessibilityIdentifier("new-lesson." + category.valueText)
                    }
                } label: {
                    GlassCircleLabel(systemImage: "plus")
                }
                .menuStyle(.button)
                .buttonStyle(.plain)
                .menuIndicator(.hidden)
                .menuOrder(.fixed)
            }
        }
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
