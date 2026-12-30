import SwiftUI

/// The scrolling list of the Reading page: Quick Reading and Continue Reading (not while
/// searching), then the library or the search results, sixty texts at a time, loading more as the
/// learner scrolls to the end.
struct ReadingLibraryList: View {
    private static let textsPerPage = 60

    /// Only these two inputs affect a text's known-kanji percentage.
    struct Knowledge: Equatable {
        let strengths: [String: Double]
        let threshold: Double
    }

    /// Retain only the current result set and its matching knowledge snapshot.
    /// Returning to Reading can render the rows without another round trip.
    struct Listing {
        var filter: ReadingFilter?
        var texts: [ReadingTextSummary] = []
        var total = 0
        var revision = 0
        var measuredFor: Knowledge?
        var knownKanjiShares: [Int: Double] = [:]
    }

    @Environment(AppState.self) private var state
    @IsShownPage private var isShown: Bool
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    #if os(iOS)
    @Environment(\.dynamicTypeSize) private var typeSize
    #endif
    @Bindable var browser: ReadingBrowser
    let openText: (String, Bool) -> Void

    @AppStorage("reading.level") private var savedLevel = -1
    @AppStorage("reading.category") private var savedCategory = ""
    @AppStorage("reading.script") private var savedScript = ReadingScript.any.rawValue
    @State private var isLoading = false
    private var hasLoaded: Bool { browser.listing.filter == filter }
    private var texts: [ReadingTextSummary] { hasLoaded ? browser.listing.texts : [] }
    private var knowledge: Knowledge {
        Knowledge(strengths: reading.profile.strengths, threshold: reading.profile.strongStrength)
    }

    var body: some View {
        Group {
            if let problem = reading.problem {
                MissingLibraryMessage(problem: problem)
            } else {
                list
            }
        }
        .softWindowTop()
        .task(id: isShown ? filterKey : nil) {
            if isShown { await loadFirstPage() }
        }
        .task(id: isShown ? knowledge : nil) {
            guard isShown else { return }
            // What the learner knows changed: only the rows' known shares change with it.
            if browser.listing.measuredFor != knowledge {
                browser.listing.knownKanjiShares = [:]
                browser.listing.measuredFor = knowledge
            }
            let missing = texts.filter { browser.listing.knownKanjiShares[$0.id] == nil }
            await measureKnownKanjiShares(of: missing)
        }
    }

    @ViewBuilder
    private var list: some View {
        #if os(iOS)
        if UIDevice.current.userInterfaceIdiom == .pad {
            GeometryReader { space in
                tabletLibrary(width: space.size.width)
            }
            .background(akarui.colors.page)
        } else {
            libraryColumn()
        }
        #else
        libraryColumn()
        #endif
    }

    #if os(iOS)
    /// Use the width remaining after the native sidebar, not the device orientation.
    /// The catalogue keeps the same scroll view as the window changes size. A wide
    /// window gives suggestions an independent viewport, never a nested scroll view.
    private func tabletLibrary(width: CGFloat) -> some View {
        let split = !isSearching && width >= 860 && typeSize <= .xLarge
        let pairedSettings = !split && width >= 640 && typeSize <= .xLarge
        return HStack(alignment: .top, spacing: 0) {
            if split {
                ScrollView {
                    VStack(alignment: .leading, spacing: 6) {
                        suggestions(pairedSettings: false)
                    }
                    .padding(.horizontal, ReadingPageLayout.pageMargin)
                    .padding(.top, 8)
                    .padding(.bottom, 24)
                }
                .pageViewport(browser.suggestionsViewport)
                .frame(width: min(372, max(332, width * 0.34)))
            }
            libraryColumn(showsSuggestions: !split, pairedSettings: pairedSettings)
        }
        .frame(maxWidth: 1192)
        .frame(maxWidth: .infinity)
    }
    #endif

    @ViewBuilder
    private func suggestions(pairedSettings: Bool) -> some View {
        QuickReadingPanel(openText: openText, pairedSettings: pairedSettings)
            .padding(.bottom, ReadingPageLayout.sectionSpacing - 6)
        #if os(macOS)
        Text(reading.completionText).font(.callout).foregroundStyle(.secondary)
            .opacity(reading.historyVersion == 0 ? 0 : 1)
        #endif
        ContinueReadingSection(openText: openText)
    }

    private func libraryColumn(showsSuggestions: Bool = true, pairedSettings: Bool = false) -> some View {
        ScrollView {
            LazyVStack(alignment: .leading, spacing: 6) {
                if showsSuggestions && !isSearching {
                    suggestions(pairedSettings: pairedSettings)
                }

                LibraryHeader(
                    isSearching: isSearching,
                    totalTextCount: hasLoaded ? browser.listing.total : nil,
                    savedLevel: $savedLevel,
                    savedCategory: $savedCategory,
                    savedScript: $savedScript
                )
                .padding(.bottom, 10)

                if texts.isEmpty && !isLoading && hasLoaded {
                    NoTextsMessage(isSearching: isSearching)
                        .padding(.top, 24)
                }

                ForEach(texts) { text in
                    ReadingTextRow(
                        text: text,
                        knownKanjiShare: browser.listing.knownKanjiShares[text.id],
                        historyEntry: reading.entry(text.uid),
                        categoryName: reading.categoryName(text.primaryCategory)
                    ) {
                        openText(text.uid, text.isHiraganaEdition)
                    }
                    #if os(iOS)
                    .padding(.bottom, 6)
                    #endif
                    .onAppear {
                        if isShown, text.id == texts.last?.id {
                            Task { await loadMoreTexts() }
                        }
                    }
                }

                if isLoading && hasLoaded {
                    ProgressView().frame(maxWidth: .infinity).padding()
                }
            }
            .frame(maxWidth: 820)
            .padding(.horizontal, ReadingPageLayout.pageMargin)
            #if os(iOS)
            .padding(.top, 8)
            #else
            // Clear of the haze under the toolbar while nothing has scrolled.
            .padding(.top, 20)
            #endif
            .padding(.bottom, 24)
            .frame(maxWidth: .infinity)
            #if os(macOS)
            .clearReadingFocusOnBackgroundClick()
            #endif
        }
        .pageViewport(browser.viewport, restore: hasLoaded)
        .background(akarui.colors.page)
        .toolbarHaze()
    }

    // MARK: - Filter

    private var filter: ReadingFilter {
        ReadingFilter(
            search: browser.typedSearch.trimmingCharacters(in: .whitespacesAndNewlines),
            level: ReadingLevel(rawValue: savedLevel),
            category: savedCategory.isEmpty ? nil : savedCategory,
            script: ReadingScript(rawValue: savedScript) ?? .any
        )
    }

    /// Changes whenever the first page must be loaded again.
    private var filterKey: String {
        "\(filter.search)|\(savedLevel)|\(savedCategory)|\(savedScript)|\(reading.library != nil)"
    }

    private var isSearching: Bool { !filter.search.isEmpty }

    // MARK: - Loading

    private func loadFirstPage() async {
        guard let library = reading.library else {
            return
        }
        // Keep all pages (including the reader's return position) on Back.
        guard !hasLoaded else { return }
        browser.viewport.reset()
        browser.listing.revision += 1
        let revision = browser.listing.revision
        browser.listing.filter = nil
        isLoading = true
        let filter = filter
        let page = await state.attempt("Loading the reading library") {
            try await library.page(filter, offset: 0, limit: Self.textsPerPage)
        }
        guard !Task.isCancelled, revision == browser.listing.revision, filter == self.filter else { return }
        isLoading = false
        guard let page else { return }
        withAnimation(reduceMotion ? nil : akarui.animation(.easeOut(duration: 0.15))) {
            browser.listing = Listing(filter: filter, texts: page.texts, total: page.total, revision: revision,
                                      measuredFor: knowledge)
        }
        await measureKnownKanjiShares(of: texts)
    }

    private func loadMoreTexts() async {
        guard let library = reading.library, hasLoaded, !isLoading, texts.count < browser.listing.total else {
            return
        }
        let revision = browser.listing.revision
        isLoading = true
        let filter = filter
        let offset = texts.count
        let page = await state.attempt("Loading more texts") {
            try await library.page(filter, offset: offset, limit: Self.textsPerPage)
        }
        guard revision == browser.listing.revision, browser.listing.filter == filter,
              browser.listing.texts.count == offset else { return }

        let alreadyListed = Set(texts.map(\.id))
        let newTexts = (page?.texts ?? []).filter { !alreadyListed.contains($0.id) }
        browser.listing.texts += newTexts
        isLoading = false
        await measureKnownKanjiShares(of: newTexts)
    }

    /// The share of kanji the learner knows, for each row, from the texts' precomputed profiles.
    private func measureKnownKanjiShares(of shownTexts: [ReadingTextSummary]) async {
        guard let library = reading.library, let first = shownTexts.first, !first.isHiraganaEdition else {
            return
        }
        let revision = browser.listing.revision
        let requestedKnowledge = knowledge
        let learner = reading.profile
        let textProfiles = (try? await library.profiles(ids: shownTexts.map(\.id), withVocabulary: false)) ?? [:]
        guard !Task.isCancelled, revision == browser.listing.revision, requestedKnowledge == knowledge else { return }
        let shares = textProfiles.mapValues { QuickReading.kanjiShare($0, profile: learner).share }
        browser.listing.knownKanjiShares.merge(shares) { _, updated in updated }
    }
}

/// "Library" or "Search Results", how many texts there are, the level choice and the filter menus,
/// and a note on what the levels mean.
private struct LibraryHeader: View {
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let isSearching: Bool
    let totalTextCount: Int?
    @Binding var savedLevel: Int
    @Binding var savedCategory: String
    @Binding var savedScript: String

    var body: some View {
        VStack(alignment: .leading, spacing: ReadingPageLayout.usesMobileControls ? 6 : 12) {
            HStack(alignment: .firstTextBaseline) {
                Text(isSearching ? "Search Results" : "Library")
                    .font(ReadingPageLayout.sectionFont)
                    .foregroundStyle(akarui.colors.ink)
                    .accessibilityAddTraits(.isHeader)
                Spacer()
                if let totalTextCount {
                    Text(totalTextCount == 1 ? "1 text" : "\(totalTextCount.formatted()) texts")
                        #if os(iOS)
                        .font(.subheadline)
                        #endif
                        .foregroundStyle(.secondary)
                        .monospacedDigit()
                }
            }

            #if os(iOS)
            if !isSearching {
                Text(reading.completionText)
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                    .opacity(reading.historyVersion == 0 ? 0 : 1)
            }
            #endif

            filters

            Text(ReadingPageLayout.usesMobileControls
                 ? "Levels are Akarui estimates, not official JLPT ratings."
                 : "Levels are AKARUI's estimates from the kanji, words, grammar and sentence length of each text, not official JLPT classifications.")
                .font(.footnote)
                .foregroundStyle(.secondary)
        }
    }

    /// On iPhone and iPad the three menus wrap as units instead of scrolling levels offscreen.
    @ViewBuilder
    private var filters: some View {
        if ReadingPageLayout.usesMobileControls {
            CenteredFlowLayout(spacing: 8, lineSpacing: 0, leadingAligned: true) {
                FilterMenu(
                    title: "Level",
                    selection: $savedLevel,
                    options: [(-1, "All Levels")] + ReadingLevel.allCases.map { ($0.rawValue, $0.name) },
                    buttonText: { ReadingLevel(rawValue: $0)?.name ?? "Level" }
                )
                filterMenus
            }
            .mobileGlassGroup()
        } else {
            wideFilters
        }
    }

    private var wideFilters: some View {
        CenteredFlowLayout(spacing: 12, lineSpacing: 10, leadingAligned: true) {
            ViewThatFits(in: .horizontal) {
                levelChoice
                ScrollView(.horizontal) {
                    levelChoice.padding(.horizontal, ReadingPageLayout.pageMargin)
                }
                .scrollIndicators(.hidden)
                .scrollClipDisabled()
                .padding(.horizontal, -ReadingPageLayout.pageMargin)
            }
            HStack(spacing: 10) { filterMenus }
        }
    }

    private var levelChoice: some View {
        let allLevels = Choice(value: JSONValue(-1), label: "All")
        let eachLevel = ReadingLevel.allCases.map { Choice(value: JSONValue($0.rawValue), label: $0.name) }
        return GlassChoice(choices: [allLevels] + eachLevel, chosenValue: String(savedLevel), label: "Level") { value in
            savedLevel = Int(value) ?? -1
        }
        .fixedSize()
    }

    @ViewBuilder
    private var filterMenus: some View {
        FilterMenu(
            title: "Category",
            selection: $savedCategory,
            options: [("", "All Categories")] + reading.categories.map { ($0.id, "\($0.name) (\($0.textCount))") },
            buttonText: { value in
                if value.isEmpty { return ReadingPageLayout.usesMobileControls ? "Category" : "All Categories" }
                return reading.categoryName(value) ?? value
            }
        )
        .help("Show only texts of one category")

        FilterMenu(
            title: "Script",
            selection: $savedScript,
            options: ReadingScript.allCases.map { ($0.rawValue, $0.name) },
            buttonText: { value in
                let script = ReadingScript(rawValue: value) ?? .any
                return ReadingPageLayout.usesMobileControls && script == .any ? "Script" : script.name
            }
        )
        .help("Hiragana Only includes offline reading editions. The level badge refers to the original.")
    }
}

/// One text in the library: title, author, level, reading time, category, and how much of it the
/// learner can read.
private struct ReadingTextRow: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.dynamicTypeSize) private var typeSize
    let text: ReadingTextSummary
    let knownKanjiShare: Double?
    let historyEntry: ReadingHistory.Entry?
    let categoryName: String?
    let open: () -> Void

    private var isFinished: Bool { historyEntry?.finishedAt != nil }

    var body: some View {
        Button(action: open) {
            rowLayout {
                titleAndDetails
                    .frame(maxWidth: .infinity, alignment: .leading)
                levelAndProgress
            }
            #if os(iOS)
            .readingCard()
            #else
            .padding(.vertical, 12)
            .padding(.horizontal, 16)
            #endif
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .hoverHighlight(radius: Radius.control)
        .accessibilityElement(children: .combine)
    }

    private var stacked: Bool { ReadingPageLayout.usesMobileControls && typeSize.isAccessibilitySize }

    private var rowLayout: AnyLayout {
        if stacked { return AnyLayout(VStackLayout(alignment: .leading, spacing: 8)) }
        return AnyLayout(HStackLayout(alignment: .top, spacing: 14))
    }

    private var titleAndDetails: some View {
        VStack(alignment: .leading, spacing: 4) {
            #if os(iOS)
            Text(text.title)
                .font(akarui.characterFont(size: 18).weight(.semibold))
                .lineLimit(stacked ? nil : 2)
            if let titleEnglish = text.titleEnglish {
                Text(titleEnglish)
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                    .lineLimit(stacked ? nil : 2)
            }
            Text(text.excerpt)
                .font(akarui.characterFont(size: 15))
                .lineLimit(2)
                .padding(.vertical, 3)
            Text(details)
                .font(.footnote)
                .foregroundStyle(.secondary)
            #else
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Text(text.title)
                    .font(akarui.characterFont(size: 18))
                    .foregroundStyle(akarui.colors.ink)
                    .lineLimit(1)
                if let titleEnglish = text.titleEnglish {
                    Text(titleEnglish)
                        .foregroundStyle(.secondary)
                        .lineLimit(1)
                }
            }

            Text(details)
                .font(.callout)
                .foregroundStyle(.secondary)
                .lineLimit(1)

            Text(text.excerpt)
                .font(akarui.characterFont(size: 13))
                .foregroundStyle(akarui.colors.muted)
                .lineLimit(1)
            #endif
        }
    }

    private var levelAndProgress: some View {
        VStack(alignment: stacked ? .leading : .trailing, spacing: 4) {
            LevelBadge(level: text.level)

            if text.isHiraganaEdition {
                Text("Hiragana").font(.caption).foregroundStyle(.secondary)
                    .help("The level badge refers to the original text.")
            } else if let knownKanjiShare {
                Text(text.uniqueKanji == 0 ? "Kana only" : "\(Int((knownKanjiShare * 100).rounded()))% known")
                    .font(.caption)
                    .monospacedDigit()
                    .foregroundStyle(.secondary)
                    .help("The share of this text's kanji you know")
            }

            if isFinished {
                Label("Read", systemImage: "checkmark.circle.fill")
                    .labelStyle(.iconOnly)
                    .foregroundStyle(akarui.colors.good)
                    .help("You finished this text")
            }
        }
    }

    /// "Author · Category · 5 min · 1,200 characters".
    private var details: String {
        var parts = text.isHiraganaEdition ? [] : [text.author]
        if let categoryName {
            parts.append(categoryName)
        }
        parts.append("\(text.readingMinutes) min")
        if !text.isHiraganaEdition { parts.append("\(text.characters.formatted()) characters") }
        return parts.joined(separator: " · ")
    }
}

/// The texts opened lately and not yet finished, to go back to.
private struct ContinueReadingSection: View {
    private static let mostShown = 4

    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let openText: (String, Bool) -> Void

    private var unfinishedTexts: [ReadingHistory.Entry] {
        Array(reading.historySnapshot.newestFirst.lazy.filter { $0.finishedAt == nil }.prefix(Self.mostShown))
    }

    var body: some View {
        let entries = unfinishedTexts
        if let firstEntry = entries.first {
            VStack(alignment: .leading, spacing: 0) {
                Text("Continue Reading")
                    .font(ReadingPageLayout.sectionFont)
                    .foregroundStyle(akarui.colors.ink)
                    .accessibilityAddTraits(.isHeader)
                    .padding(.bottom, ReadingPageLayout.usesMobileControls ? 12 : 6)

                VStack(spacing: 0) {
                    ForEach(entries, id: \.uid) { entry in
                        if entry.uid != firstEntry.uid { Divider() }
                        resumeButton(for: entry)
                    }
                }
                #if os(iOS)
                .readingCard(verticalInset: 4)
                #endif
            }
            // Inside, so that no space is left when there is nothing to continue.
            .padding(.bottom, ReadingPageLayout.sectionSpacing - 6)
        }
    }

    private func resumeButton(for entry: ReadingHistory.Entry) -> some View {
        Button { openText(entry.uid, entry.hiraganaOnly) } label: {
            HStack {
                Text(entry.title)
                    .font(akarui.characterFont(size: 16))
                    .foregroundStyle(akarui.colors.ink)
                Spacer()
                Text(entry.lastOpenedAt.formatted(.relative(presentation: .named)))
                    .font(.callout)
                    .foregroundStyle(.secondary)
                #if os(iOS)
                Image(systemName: "chevron.forward")
                    .font(.footnote.weight(.semibold))
                    .foregroundStyle(.tertiary)
                    .accessibilityHidden(true)
                #endif
            }
            .padding(.vertical, 10)
            .frame(minHeight: 44)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }
}

private struct MissingLibraryMessage: View {
    let problem: String

    var body: some View {
        ContentUnavailableView {
            Label("The Reading Library Is Missing", systemImage: "books.vertical")
        } description: {
            Text(problem)
        }
    }
}

private struct NoTextsMessage: View {
    let isSearching: Bool

    var body: some View {
        ContentUnavailableView(
            isSearching ? "No Texts Found" : "No Texts Here",
            systemImage: "text.magnifyingglass",
            description: Text(isSearching
                              ? "Searched in titles and authors, and in the words and kanji of every text."
                              : "Try another level or category.")
        )
    }
}
