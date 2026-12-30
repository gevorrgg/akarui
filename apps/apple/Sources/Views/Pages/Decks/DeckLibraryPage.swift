import SwiftUI

/// Keep each shelf's presentation and scroll anchors with its window, even when
/// the navigation stack shows another section.
@MainActor @Observable
final class LessonsBrowser {
    /// The visible script changes only when its complete library arrives. The selector may
    /// already be pointing at a different script while the engine is answering.
    var library: DeckLibrary?
    var searchResults: DeckLibrary?
    @ObservationIgnored fileprivate var lastLoad = PageFreshness<DeckLibraryPage.ShelfKey>()
    @ObservationIgnored fileprivate var lastSearch = PageFreshness<DeckLibraryPage.SearchKey>()
    /// A library choice never changes Cards or the script used by Learn.
    var category = "path"
    var searches: [String: String] = [:]
    let positions = LessonPositions()
    let disclosures = PathDisclosures()
    /// Goes up whenever a deck of the learner's own is made, changed or deleted.
    var ownDecksVersion = 0
    var lastScriptSwitch: ContinuousClock.Instant?

    init(initialLibrary: DeckLibrary? = nil) {
        library = initialLibrary
        #if DEBUG && os(macOS)
        // Open a real shelf directly for window captures, only on a disposable profile.
        let process = ProcessInfo.processInfo
        guard process.arguments.contains("-AkaruiFreshProgress"),
              let shelf = process.environment["AKARUI_GALLERY_LESSONS"],
              ["path", "kanji", "hiragana", "katakana", "words"].contains(shelf) else { return }
        if initialLibrary?.script != shelf { library = nil }
        category = shelf
        if let query = process.environment["AKARUI_GALLERY_SEARCH"], !query.isEmpty {
            searches = [shelf: query]
        }
        #endif
    }
}

/// Lessons for one library category, including the personal course and vocabulary topics.
/// Opening a lesson pushes its page; Back returns here as it was.
struct DeckLibraryPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @Environment(Navigator.self) private var navigator
    @Environment(\.dynamicTypeSize) private var textSize
    @IsShownPage private var isShown: Bool
    @Bindable var browser: LessonsBrowser
    @State private var creatingIn: String?
    @State private var newLesson: DeckEditor.Fields?
    private static let fadeSeconds = 0.14

    var body: some View {
        listWithControls
            #if os(iOS)
            .navigationTitle("Lessons")
            #endif
            .pageHeader(title: "Lessons", search: searchBinding, prompt: "Search lessons") {
                if let library = browser.library { CourseProgressButton(completion: library.overall) }
            } trailing: {
                NewDeckButton(categories: browser.category == "path" ? state.engine.libraryCategories : [],
                              choose: { creatingIn = $0 }) {
                    if let library = browser.library { newLesson = DeckEditor.Fields(in: library) }
                }
                .disabled(browser.library?.script != browser.category || creatingIn != nil)
            } controls: {
                levelControls
                    .frame(maxWidth: .infinity)
                    .padding(.top, 8)
                    .padding(.bottom, 4)
            }
            .task(id: isShown ? creatingIn : nil) {
                guard let script = creatingIn else { return }
                defer { creatingIn = nil }
                guard isShown else { return }
                let shelf = await state.attempt("Opening the lesson editor") {
                    try await state.engine.lessons(script: script)
                }
                guard !Task.isCancelled, navigator.page == .decks, let shelf, browser.category == "path" else { return }
                newLesson = DeckEditor.Fields(in: shelf)
            }
            .sheet(item: $newLesson) { fields in
                DeckEditor(title: "New Lesson", deck: fields, save: makeDeck)
            }
    }

    /// The decks, scrolling softly away under the page's header.
    private var listWithControls: some View {
        deckList
            #if os(iOS)
            .frame(maxWidth: .infinity)
            .background(akarui.colors.page)
            #endif
            .softWindowTop()
            .task(id: isShown ? reloadKey : nil) {
                if isShown { await loadLibrary() }
            }
            .task(id: isShown ? SearchKey(shelf: reloadKey, text: trimmedSearch) : nil) {
                if isShown { await searchWhenTypingPauses() }
            }
    }

    /// Only the category selector participates in horizontal centring. The status
    /// belongs to the displayed response, never to an in-flight destination.
    private var levelControls: some View {
        VStack(spacing: compactHeader ? 0 : 7) {
            selector(PageChoice(label: "Script", choices: lessonCategories, chosenValue: browser.category) {
                if browser.category != $0 { browser.category = $0 }
            })
            if let progress = browser.library?.progress {
                VStack(spacing: 3) {
                    Text(verbatim: progress.label)
                        #if os(iOS)
                        .font(.caption.monospacedDigit())
                        #else
                        .font(.subheadline.monospacedDigit())
                        #endif
                        .foregroundStyle(.secondary)
                        .multilineTextAlignment(.center)
                    LessonProgressLine(fraction: progress.fraction)
                        .frame(maxWidth: compactHeader ? 126 : 154)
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
        if compactHeader {
            choice.asMenu.controlSize(.small)
        } else if textSize > .large {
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
                    LessonList(library: page, disclosures: browser.disclosures,
                               positions: browser.positions, shelf: listIdentity, open: openDeck)
                        .id(listIdentity)
                        .transition(.opacity)
                }
            } else {
                LoadingIndicator()
            }
        }
        .animation(libraryFade, value: browser.library?.script)
        .allowsHitTesting(canOpenVisibleLessons)
        .frame(maxHeight: .infinity)
    }

    private var visiblePage: DeckLibrary? {
        if isSearching, let searchResults = browser.searchResults, searchResults.script == browser.library?.script {
            return searchResults
        }
        return browser.library
    }

    // MARK: - State

    /// Compact displays use menus rather than long runs of segments.
    private var compactHeader: Bool {
        #if os(iOS)
        sizeClass == .compact
        #else
        false
        #endif
    }

    private var searchBinding: Binding<String> {
        let current = browser.category
        return Binding(get: { browser.searches[current] ?? "" }, set: { browser.searches[current] = $0 })
    }

    private var trimmedSearch: String {
        searchBinding.wrappedValue.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    private var isSearching: Bool { !trimmedSearch.isEmpty }

    private var listIdentity: String {
        "\(browser.library?.script ?? "")|\(visiblePage?.search ?? "")"
    }

    private var libraryFade: Animation? {
        reduceMotion ? nil : akarui.animation(.easeOut(duration: Self.fadeSeconds))
    }

    /// Stale results are kept for layout only, including during keyboard navigation.
    private var canOpenVisibleLessons: Bool {
        browser.library?.script == browser.category
            && (!isSearching || (browser.searchResults?.script == browser.category && browser.searchResults?.search == trimmedSearch))
    }

    private func openDeck(_ id: String) {
        guard canOpenVisibleLessons else { return }
        navigator.lessonsPath.append(.deck(id))
    }

    // MARK: - Talking to the engine

    /// Browsing a different script changes the list, not what the learner studies automatically.
    fileprivate struct ShelfKey: Equatable {
        let category: String
        let study: StudySettings?
        let progress, profiles, personal, words, difficulty: Int
    }

    fileprivate struct SearchKey: Equatable {
        let shelf: ShelfKey
        let text: String
    }

    private var reloadKey: ShelfKey {
        ShelfKey(category: browser.category, study: state.settings?.study, progress: state.progressVersion,
                 profiles: state.sessionTypesVersion, personal: browser.ownDecksVersion,
                 words: browser.category == "words" ? state.wordLessonsVersion : 0, difficulty: state.marks.difficultyRevision)
    }

    private func loadLibrary() async {
        let requested = reloadKey
        guard !Task.isCancelled, !browser.lastLoad.contains(requested) else { return }
        let loaded = await state.attempt("Loading the lessons") {
            try await state.engine.lessons(script: requested.category)
        }
        guard !Task.isCancelled, requested == reloadKey, let loaded else { return }
        browser.lastLoad.confirm(requested)
        guard let previous = browser.library, previous.script != loaded.script else {
            browser.library = loaded
            return
        }

        // A second click can arrive before the previous cross-fade ends. Applying that
        // choice immediately avoids overlaying three sets of text or delaying the input.
        let now = ContinuousClock.now
        var transition = Transaction()
        if let lastScriptSwitch = browser.lastScriptSwitch, lastScriptSwitch.duration(to: now) < .seconds(Self.fadeSeconds) {
            transition.disablesAnimations = true
        }
        withTransaction(transition) {
            browser.lastScriptSwitch = now
            if browser.searchResults?.script != loaded.script { browser.searchResults = nil }
            browser.library = loaded
        }
    }

    /// Searches when typing pauses, not on every key.
    private func searchWhenTypingPauses() async {
        let search = trimmedSearch
        guard !search.isEmpty else {
            if browser.searchResults != nil { browser.searchResults = nil }
            return
        }

        let requested = SearchKey(shelf: reloadKey, text: search)
        if browser.searchResults != nil, browser.lastSearch.contains(requested) { return }
        try? await Task.sleep(for: .milliseconds(200))
        guard !Task.isCancelled, requested.shelf == reloadKey, trimmedSearch == search else { return }

        let script = browser.category
        let found = await state.attempt("Searching the lessons") {
            try await state.engine.lessons(script: script, search: search)
        }
        if !Task.isCancelled, requested.shelf == reloadKey, trimmedSearch == search, let found {
            browser.lastSearch.confirm(requested)
            browser.searchResults = found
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
        browser.ownDecksVersion += 1
        navigator.lessonsPath.append(.deck(created.id))
        return true
    }
}

/// The iOS toolbar supplies its own glass, including when the action opens a menu.
private struct NewDeckButton: View {
    let categories: [Choice]
    let choose: (String) -> Void
    let action: () -> Void

    var body: some View {
        Group {
            if categories.isEmpty {
                #if os(iOS)
                Button("New Lesson", systemImage: "plus", action: action)
                    .labelStyle(.iconOnly)
                #else
                GlassCircleButton(systemImage: "plus", action: action)
                #endif
            } else {
                // Do not present an editor sheet while a modal confirmation is dismissing.
                Menu {
                    ForEach(categories, id: \.valueText) { category in
                        Button(category.label) { choose(category.valueText) }
                            .accessibilityIdentifier("new-lesson." + category.valueText)
                    }
                } label: {
                    #if os(iOS)
                    Label("New Lesson", systemImage: "plus").labelStyle(.iconOnly)
                    #else
                    GlassCircleLabel(systemImage: "plus")
                    #endif
                }
                #if os(macOS)
                .menuStyle(.button)
                .buttonStyle(.plain)
                #endif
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
