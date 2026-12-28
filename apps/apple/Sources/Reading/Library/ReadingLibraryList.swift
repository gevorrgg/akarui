import SwiftUI

/// The scrolling list of the Reading page: Quick Reading and Continue Reading (not while
/// searching), then the library or the search results, sixty texts at a time, loading more as the
/// learner scrolls to the end.
struct ReadingLibraryList: View {
    private static let textsPerPage = 60

    @Environment(AppState.self) private var state
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let search: String
    let openText: (String) -> Void

    @AppStorage("reading.level") private var savedLevel = -1
    @AppStorage("reading.category") private var savedCategory = ""
    @AppStorage("reading.script") private var savedScript = ReadingScript.any.rawValue
    @State private var texts: [ReadingTextSummary] = []
    @State private var totalTextCount = 0
    @State private var isLoading = false
    @State private var hasLoaded = false
    /// The share of each text's kanji the learner knows, by text id.
    @State private var knownKanjiShares: [Int: Double] = [:]

    var body: some View {
        Group {
            if let problem = reading.problem {
                MissingLibraryMessage(problem: problem)
            } else if reading.library == nil {
                LoadingIndicator()
            } else {
                list
            }
        }
        .softWindowTop()
        .task(id: filterKey) {
            await loadFirstPage()
        }
        .task(id: reading.profile.strengths) {
            // What the learner knows changed: only the rows' known shares change with it.
            knownKanjiShares = [:]
            await measureKnownKanjiShares(of: texts)
        }
    }

    private var list: some View {
        ScrollView {
            LazyVStack(alignment: .leading, spacing: 6) {
                if !isSearching {
                    QuickReadingPanel(openText: openText)
                        .padding(.bottom, ReadingPageLayout.sectionSpacing - 6)
                    Text(reading.completionText).font(.callout).foregroundStyle(.secondary)
                    ContinueReadingSection(openText: openText)
                }

                LibraryHeader(
                    isSearching: isSearching,
                    totalTextCount: totalTextCount,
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
                        knownKanjiShare: knownKanjiShares[text.id],
                        historyEntry: reading.entry(text.uid),
                        categoryName: reading.categoryName(text.primaryCategory)
                    ) {
                        openText(text.uid)
                    }
                    .onAppear {
                        if text.id == texts.last?.id {
                            Task { await loadMoreTexts() }
                        }
                    }
                }

                if isLoading {
                    ProgressView().frame(maxWidth: .infinity).padding()
                }
            }
            .frame(maxWidth: 820)
            .padding(.horizontal, ReadingPageLayout.pageMargin)
            // Clear of the haze under the toolbar while nothing has scrolled.
            .padding(.top, 20)
            .padding(.bottom, 24)
            .frame(maxWidth: .infinity)
        }
        .background(akarui.colors.page)
        .toolbarHaze()
    }

    // MARK: - Filter

    private var filter: ReadingFilter {
        ReadingFilter(
            search: search.trimmingCharacters(in: .whitespacesAndNewlines),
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
        isLoading = true
        let filter = filter
        let page = await state.attempt("Loading the reading library") {
            try await library.page(filter, offset: 0, limit: Self.textsPerPage)
        }
        guard !Task.isCancelled else {
            return
        }

        texts = page?.texts ?? []
        totalTextCount = page?.total ?? 0
        knownKanjiShares = [:]
        isLoading = false
        hasLoaded = true
        await measureKnownKanjiShares(of: texts)
    }

    private func loadMoreTexts() async {
        guard let library = reading.library, !isLoading, texts.count < totalTextCount else {
            return
        }
        isLoading = true
        let filter = filter
        let offset = texts.count
        let page = await state.attempt("Loading more texts") {
            try await library.page(filter, offset: offset, limit: Self.textsPerPage)
        }

        let alreadyListed = Set(texts.map(\.id))
        let newTexts = (page?.texts ?? []).filter { !alreadyListed.contains($0.id) }
        texts += newTexts
        isLoading = false
        await measureKnownKanjiShares(of: newTexts)
    }

    /// The share of kanji the learner knows, for each row, from the texts' precomputed profiles.
    private func measureKnownKanjiShares(of shownTexts: [ReadingTextSummary]) async {
        guard let library = reading.library, !shownTexts.isEmpty else {
            return
        }
        let learner = reading.profile
        let textProfiles = (try? await library.profiles(ids: shownTexts.map(\.id), withVocabulary: false)) ?? [:]
        for (id, textProfile) in textProfiles {
            knownKanjiShares[id] = QuickReading.kanjiShare(textProfile, profile: learner).share
        }
    }
}

/// "Library" or "Search Results", how many texts there are, the level choice and the filter menus,
/// and a note on what the levels mean.
private struct LibraryHeader: View {
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let isSearching: Bool
    let totalTextCount: Int
    @Binding var savedLevel: Int
    @Binding var savedCategory: String
    @Binding var savedScript: String

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .firstTextBaseline) {
                Text(isSearching ? "Search Results" : "Library")
                    .font(.title2.weight(.semibold))
                    .foregroundStyle(akarui.colors.ink)
                Spacer()
                Text(totalTextCount == 1 ? "1 text" : "\(totalTextCount.formatted()) texts")
                    .foregroundStyle(.secondary)
                    .monospacedDigit()
            }

            filters

            Text("Levels are AKARUI's estimates from the kanji, words, grammar and sentence length of each text, not official JLPT classifications.")
                .font(.footnote)
                .foregroundStyle(.secondary)
        }
    }

    /// One line, centred on the levels; the menus go under the levels when the window is narrow; on
    /// a phone the levels scroll sideways, edge to edge.
    private var filters: some View {
        ViewThatFits(in: .horizontal) {
            HStack(alignment: .center, spacing: 12) {
                levelChoice
                filterMenus
            }

            VStack(alignment: .leading, spacing: 10) {
                levelChoice
                HStack(spacing: 10) { filterMenus }
            }

            VStack(alignment: .leading, spacing: 10) {
                ScrollView(.horizontal) {
                    levelChoice.padding(.horizontal, ReadingPageLayout.pageMargin)
                }
                .scrollIndicators(.hidden)
                .scrollClipDisabled()
                .padding(.horizontal, -ReadingPageLayout.pageMargin)
                HStack(spacing: 10) { filterMenus }
            }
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
            buttonText: { value in value.isEmpty ? "All Categories" : reading.categoryName(value) ?? value }
        )
        .help("Show only texts of one category")

        FilterMenu(
            title: "Script",
            selection: $savedScript,
            options: ReadingScript.allCases.map { ($0.rawValue, $0.name) }
        )
        .help("Show only texts without kanji: in hiragana alone, or in hiragana and katakana")
    }
}

/// One text in the library: title, author, level, reading time, category, and how much of it the
/// learner can read.
private struct ReadingTextRow: View {
    @Environment(\.akarui) private var akarui
    let text: ReadingTextSummary
    let knownKanjiShare: Double?
    let historyEntry: ReadingHistory.Entry?
    let categoryName: String?
    let open: () -> Void

    private var isFinished: Bool { historyEntry?.finishedAt != nil }

    var body: some View {
        Button(action: open) {
            HStack(alignment: .top, spacing: 14) {
                titleAndDetails
                    .frame(maxWidth: .infinity, alignment: .leading)
                levelAndProgress
            }
            .padding(.vertical, 12)
            .padding(.horizontal, 16)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .hoverHighlight(radius: Radius.control)
        .accessibilityElement(children: .combine)
    }

    private var titleAndDetails: some View {
        VStack(alignment: .leading, spacing: 4) {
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
        }
    }

    private var levelAndProgress: some View {
        VStack(alignment: .trailing, spacing: 4) {
            LevelBadge(level: text.level)

            if let knownKanjiShare {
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
        var parts = [text.author]
        if let categoryName {
            parts.append(categoryName)
        }
        parts.append("\(text.readingMinutes) min")
        parts.append("\(text.characters.formatted()) characters")
        return parts.joined(separator: " · ")
    }
}

/// The texts opened lately and not yet finished, to go back to.
private struct ContinueReadingSection: View {
    private static let mostShown = 4

    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let openText: (String) -> Void

    private var unfinishedTexts: [ReadingHistory.Entry] {
        Array(reading.historySnapshot.newestFirst.lazy.filter { $0.finishedAt == nil }.prefix(Self.mostShown))
    }

    var body: some View {
        let entries = unfinishedTexts
        if let firstEntry = entries.first {
            VStack(alignment: .leading, spacing: 0) {
                Text("Continue Reading")
                    .font(.title2.weight(.semibold))
                    .foregroundStyle(akarui.colors.ink)
                    .padding(.bottom, 6)

                ForEach(entries, id: \.uid) { entry in
                    if entry.uid != firstEntry.uid {
                        Divider()
                    }
                    Button { openText(entry.uid) } label: {
                        HStack {
                            Text(entry.title)
                                .font(akarui.characterFont(size: 16))
                                .foregroundStyle(akarui.colors.ink)
                            Spacer()
                            Text(entry.lastOpenedAt.formatted(.relative(presentation: .named)))
                                .font(.callout)
                                .foregroundStyle(.secondary)
                        }
                        .padding(.vertical, 10)
                        .frame(minHeight: 44)
                        .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                }
            }
            // Inside, so that no space is left when there is nothing to continue.
            .padding(.bottom, ReadingPageLayout.sectionSpacing - 6)
        }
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
