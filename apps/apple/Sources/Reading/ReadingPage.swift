import SwiftUI

enum ReadingRoute: Hashable {
    case text(String)
    case character(String)
}

/// Reading, a page of the Mac. Quick Reading at the top: Find a Text chooses the best text of the
/// library for the learner now, with topic, difficulty and length as optional settings. Below it, what
/// was read lately, and the whole library with its filters; the search in the window's corner finds
/// texts by title, author, word or kanji. A text opens in the reader.
struct ReadingPage: View {
    @Environment(AppState.self) private var state
    @State private var reading = ReadingState()
    @State private var path: [ReadingRoute] = []
    @State private var query = ""

    var body: some View {
        PageNavigationStack(path: $path) {
            // Handed in here as well as below: the root too may be built where the stack's own
            // environment does not reach (the sidebar's pages share one column for navigation).
            ReadingLibraryContent(query: query, path: $path)
                .environment(reading)
                .pageTitle("Reading")
                .closesOverLearn()
                .cornerSearch(title: "Reading", text: $query, prompt: "Titles, authors, words, kanji")
                .navigationDestination(for: ReadingRoute.self) { route in
                    // On the Mac, the stack's destinations do not inherit the environment set on the
                    // stack, so the reading state is handed to them here.
                    Group {
                        switch route {
                        case .text(let uid):
                            Reader(uid: uid) { symbol in path.append(.character(symbol)) }
                        case .character(let symbol):
                            CharacterSheet(symbol: symbol, isPage: true)
                        }
                    }
                    .environment(reading)
                }
        }
        .environment(reading)
        .task {
            await reading.open()
            #if DEBUG
            // `-AkaruiOpenReadingText <uid>` opens a text in the reader at launch, so that it can be looked at in checks.
            if let uid = UserDefaults.standard.string(forKey: "AkaruiOpenReadingText"), path.isEmpty {
                path.append(.text(uid))
            }
            #endif
        }
        .task(id: state.progressVersion) {
            await reading.reloadProfile(from: state)
        }
    }
}

private struct ReadingLibraryContent: View {
    @Environment(AppState.self) private var state
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let query: String
    @Binding var path: [ReadingRoute]

    @AppStorage("reading.level") private var savedLevel = -1
    @AppStorage("reading.category") private var savedCategory = ""
    @AppStorage("reading.script") private var savedScript = ReadingScript.any.rawValue
    @State private var texts: [ReadingTextSummary] = []
    @State private var total = 0
    @State private var isLoading = false
    @State private var hasLoaded = false
    @State private var knownShares: [Int: Double] = [:]
    private static let pageSize = 60

    var body: some View {
        Group {
            if let problem = reading.problem {
                ContentUnavailableView {
                    Label("The Reading Library Is Missing", systemImage: "books.vertical")
                } description: {
                    Text(problem)
                }
            } else if reading.library == nil {
                ProgressView().frame(maxWidth: .infinity, maxHeight: .infinity)
            } else {
                scroll
            }
        }
        .softWindowTop()
        .task(id: filterKey) {
            await loadFirstPage()
        }
        .task(id: reading.profile.strengths.count) {
            // What the learner knows changed: only the rows' known shares change with it.
            knownShares = [:]
            await measureKnownShares(texts)
        }
    }

    private var filter: ReadingFilter {
        ReadingFilter(search: query.trimmingCharacters(in: .whitespacesAndNewlines), level: ReadingLevel(rawValue: savedLevel), category: savedCategory.isEmpty ? nil : savedCategory, script: ReadingScript(rawValue: savedScript) ?? .any)
    }

    private var filterKey: String {
        "\(filter.search)|\(savedLevel)|\(savedCategory)|\(savedScript)|\(reading.library != nil)"
    }

    private var isSearching: Bool { !filter.search.isEmpty }

    private var scroll: some View {
        ScrollView {
            LazyVStack(alignment: .leading, spacing: 6) {
                if !isSearching {
                    QuickReadingPanel { uid in path.append(.text(uid)) }
                        .padding(.bottom, Self.sectionSpacing - 6)

                    ContinueReading { uid in path.append(.text(uid)) }
                }

                libraryHeader
                    .padding(.bottom, 10)

                if texts.isEmpty && !isLoading && hasLoaded {
                    ContentUnavailableView(isSearching ? "No Texts Found" : "No Texts Here", systemImage: "text.magnifyingglass", description: Text(isSearching ? "Searched in titles and authors, and in the words and kanji of every text." : "Try another level or category."))
                        .padding(.top, 24)
                }

                ForEach(texts) { text in
                    ReadingTextRow(text: text, knownShare: knownShares[text.id], entry: reading.entry(text.uid), categoryName: reading.categoryName(text.primaryCategory)) {
                        path.append(.text(text.uid))
                    }
                    .onAppear {
                        if text.id == texts.last?.id {
                            Task { await loadMore() }
                        }
                    }
                }

                if isLoading {
                    ProgressView().frame(maxWidth: .infinity).padding()
                }
            }
            .frame(maxWidth: 820)
            .padding(.horizontal, Self.pageMargin)
            // Clear of the haze under the toolbar while nothing has scrolled.
            .padding(.top, 20)
            .padding(.bottom, 24)
            .frame(maxWidth: .infinity)
        }
        .background(akarui.colors.page)
        .toolbarHaze()
    }

    /// The space between the page's sections (Quick Reading, Continue Reading, the library), less the
    /// stack's own spacing where they sit in it.
    static let sectionSpacing: CGFloat = 32

    #if os(macOS)
    static let pageMargin: CGFloat = 24
    #else
    static let pageMargin: CGFloat = 16
    #endif

    private var libraryHeader: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .firstTextBaseline) {
                Text(isSearching ? "Search Results" : "Library")
                    .font(.title2.weight(.semibold))
                    .foregroundStyle(akarui.colors.ink)

                Spacer()

                Text(total == 1 ? "1 text" : "\(total.formatted()) texts")
                    .foregroundStyle(.secondary)
                    .monospacedDigit()
            }

            // One line, centred on the levels; the menus go under the levels when the window is narrow.
            ViewThatFits(in: .horizontal) {
                HStack(alignment: .center, spacing: 12) {
                    levelChoice
                    filterMenus
                }

                VStack(alignment: .leading, spacing: 10) {
                    levelChoice
                    HStack(spacing: 10) { filterMenus }
                }

                // A narrow screen (iPhone): the levels scroll sideways, edge to edge.
                VStack(alignment: .leading, spacing: 10) {
                    ScrollView(.horizontal) {
                        levelChoice.padding(.horizontal, Self.pageMargin)
                    }
                    .scrollIndicators(.hidden)
                    .scrollClipDisabled()
                    .padding(.horizontal, -Self.pageMargin)
                    HStack(spacing: 10) { filterMenus }
                }
            }

            Text("Levels are AKARUI's estimates from the kanji, words, grammar and sentence length of each text, not official JLPT classifications.")
                .font(.footnote)
                .foregroundStyle(.secondary)
        }
    }

    private var levelChoice: some View {
        GlassChoice(
            choices: [Choice(value: JSONValue(-1), label: "All")] + ReadingLevel.allCases.map { Choice(value: JSONValue($0.rawValue), label: $0.name) },
            chosenValue: String(savedLevel),
            label: "Level"
        ) { value in
            savedLevel = Int(value) ?? -1
        }
        .fixedSize()
    }

    @ViewBuilder
    private var filterMenus: some View {
        MenuChoice(
            title: "Category",
            selection: $savedCategory,
            options: [("", "All Categories")] + reading.categories.map { ($0.id, "\($0.name) (\($0.textCount))") },
            label: { value in value.isEmpty ? "All Categories" : reading.categoryName(value) ?? value }
        )
        .help("Show only texts of one category")

        MenuChoice(
            title: "Script",
            selection: $savedScript,
            options: ReadingScript.allCases.map { ($0.rawValue, $0.name) }
        )
        .help("Show only texts without kanji: in hiragana alone, or in hiragana and katakana")
    }

    private func loadFirstPage() async {
        guard let library = reading.library else { return }
        isLoading = true
        let filter = filter
        let page = await state.attempt("Loading the reading library") { try await library.page(filter, offset: 0, limit: Self.pageSize) }

        guard !Task.isCancelled else { return }
        texts = page?.texts ?? []
        total = page?.total ?? 0
        knownShares = [:]
        isLoading = false
        hasLoaded = true
        await measureKnownShares(texts)
    }

    private func loadMore() async {
        guard let library = reading.library, !isLoading, texts.count < total else { return }
        isLoading = true
        let filter = filter
        let offset = texts.count
        let page = await state.attempt("Loading more texts") { try await library.page(filter, offset: offset, limit: Self.pageSize) }
        let known = Set(texts.map(\.id))
        let added = (page?.texts ?? []).filter { !known.contains($0.id) }
        texts += added
        isLoading = false
        await measureKnownShares(added)
    }

    /// The share of kanji the learner knows, for each row, from the texts' precomputed profiles.
    private func measureKnownShares(_ shown: [ReadingTextSummary]) async {
        guard let library = reading.library, !shown.isEmpty else { return }
        let profile = reading.profile
        let profiles = (try? await library.profiles(ids: shown.map(\.id), withVocabulary: false)) ?? [:]

        for (id, textProfile) in profiles {
            knownShares[id] = QuickReading.kanjiShare(textProfile, profile: profile).share
        }
    }
}

/// One text in the library: title, author, level, reading time, category, and how much of it the
/// learner can read.
private struct ReadingTextRow: View {
    @Environment(\.akarui) private var akarui
    let text: ReadingTextSummary
    let knownShare: Double?
    let entry: ReadingHistory.Entry?
    let categoryName: String?
    let open: () -> Void

    var body: some View {
        Button(action: open) {
            HStack(alignment: .top, spacing: 14) {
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
                .frame(maxWidth: .infinity, alignment: .leading)

                VStack(alignment: .trailing, spacing: 4) {
                    LevelBadge(level: text.level)

                    if let knownShare {
                        Text(text.uniqueKanji == 0 ? "Kana only" : "\(Int((knownShare * 100).rounded()))% known")
                            .font(.caption)
                            .monospacedDigit()
                            .foregroundStyle(.secondary)
                            .help("The share of this text's kanji you know")
                    }

                    if entry?.finishedAt != nil {
                        Label("Read", systemImage: "checkmark.circle.fill")
                            .labelStyle(.iconOnly)
                            .foregroundStyle(akarui.colors.good)
                            .help("You finished this text")
                    }
                }
            }
            .padding(.vertical, 12)
            .padding(.horizontal, 16)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .hoverHighlight(radius: Radius.control)
        .accessibilityElement(children: .combine)
    }

    private var details: String {
        var parts = [text.author]
        if let categoryName { parts.append(categoryName) }
        parts.append("\(text.readingMinutes) min")
        parts.append("\(text.characters.formatted()) characters")
        return parts.joined(separator: " · ")
    }
}


/// A choice as macOS shows one in a filter bar: a bordered pull-down button naming what is chosen,
/// whose menu opens below it with the chosen item ticked. The first option (any, all, automatic) is
/// set apart from the others by a line.
private struct MenuChoice<Value: Hashable>: View {
    let title: String
    @Binding var selection: Value
    let options: [(value: Value, name: String)]
    /// The button's text for a value, when it should differ from the menu's (without counts).
    var label: ((Value) -> String)?

    var body: some View {
        Menu {
            Picker(title, selection: $selection) {
                ForEach(Array(options.enumerated()), id: \.offset) { index, option in
                    Text(option.name).tag(option.value)

                    if index == 0 && options.count > 1 {
                        Divider()
                    }
                }
            }
            .pickerStyle(.inline)
            .labelsHidden()
        } label: {
            Text(label?(selection) ?? options.first { $0.value == selection }?.name ?? "")
        }
        .menuStyle(.button)
        .buttonStyle(.bordered)
        .fixedSize()
        .accessibilityLabel(title)
    }
}

/// A setting's name before its menu, on the menu's baseline.
private struct LabeledMenu<Content: View>: View {
    let label: String
    @ViewBuilder let content: Content

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 8) {
            Text(label)
                .foregroundStyle(.secondary)
            content
        }
    }
}

struct LevelBadge: View {
    @Environment(\.akarui) private var akarui
    let level: ReadingLevel

    var body: some View {
        Text(level.name)
            .font(.caption.weight(.semibold))
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .background(Capsule().fill(akarui.colors.accentSoft))
            .foregroundStyle(akarui.colors.accent)
            .help("AKARUI's estimate of this text's level")
    }
}

/// The texts opened lately and not yet finished, to go back to.
private struct ContinueReading: View {
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let open: (String) -> Void

    var body: some View {
        let unfinished = reading.recent.filter { $0.finishedAt == nil }.prefix(4)

        if !unfinished.isEmpty {
            VStack(alignment: .leading, spacing: 12) {
                Text("Continue Reading")
                    .font(.title2.weight(.semibold))
                    .foregroundStyle(akarui.colors.ink)

                ForEach(Array(unfinished), id: \.uid) { entry in
                    Button { open(entry.uid) } label: {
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
                        .padding(.horizontal, 16)
                        .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                    .hoverHighlight(radius: Radius.control)
                }
            }
            // Inside, so that no space is left when there is nothing to continue.
            .padding(.bottom, ReadingLibraryContent.sectionSpacing - 6)
        }
    }
}

/// Quick Reading: Find a Text picks the text of the library that suits the learner best now; each
/// further press picks the next one, never one already shown, until the settings change. Topic,
/// difficulty and length are optional and start automatic.
private struct QuickReadingPanel: View {
    @Environment(AppState.self) private var state
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let open: (String) -> Void

    @AppStorage("reading.quick.category") private var category = ""
    @AppStorage("reading.quick.level") private var level = -1
    @AppStorage("reading.quick.length") private var length = QuickReadingLength.automatic.rawValue
    @AppStorage("reading.quick.script") private var script = ReadingScript.any.rawValue
    @State private var choice: QuickReadingChoice?
    /// The texts already shown for these settings, so that the next press shows another.
    @State private var shown = Set<Int>()
    @State private var isChoosing = false
    @State private var foundNothing = false

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            // The button beside the title, or under it when they do not fit side by side (iPhone).
            ViewThatFits(in: .horizontal) {
                HStack(alignment: .center, spacing: 16) {
                    heading
                    Spacer()
                    findButton
                }

                VStack(alignment: .leading, spacing: 14) {
                    heading
                    findButton
                }
            }

            settingsArea
            .onChange(of: "\(category)|\(level)|\(length)|\(script)") {
                // New settings: start again from the best text for them.
                shown = []
                choice = nil
                foundNothing = false
            }

            if let choice {
                Divider()

                QuickReadingResult(choice: choice, categoryName: reading.categoryName(choice.text.primaryCategory)) {
                    open(choice.text.uid)
                }
                .opacity(isChoosing ? 0.5 : 1)
                .id(choice.text.id)
                .transition(.opacity)
            } else if foundNothing {
                Text("No text in the library fits these settings. Try Any Topic or Automatic.")
                    .foregroundStyle(.secondary)
            }
        }
        .padding(Self.padding)
        .background(RoundedRectangle(cornerRadius: Radius.card, style: .continuous).fill(akarui.colors.surface))
        .animation(akarui.animation(.easeOut(duration: 0.2)), value: choice?.text.id)
    }

    #if os(macOS)
    private static let padding: CGFloat = 24
    #else
    private static let padding: CGFloat = 20
    #endif

    private var heading: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text("Quick Reading")
                .font(.title2.weight(.semibold))
                .foregroundStyle(akarui.colors.ink)
            Text("Picks a text from the library that suits what you know now.")
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var findButton: some View {
                Button {
                    Task { await findText() }
                } label: {
                    Label(choice == nil ? "Find a Text" : "Another Text", systemImage: choice == nil ? "text.magnifyingglass" : "arrow.clockwise")
                        .padding(.horizontal, 6)
                }
                .prominentAction()
                .controlSize(.large)
                .keyboardShortcut("g", modifiers: .command)
                .help(choice == nil ? "Pick a text for you from the library (⌘G)" : "Pick the next best text for you (⌘G)")
                .disabled(reading.library == nil || isChoosing)
    }

    /// The four settings on one line, two lines of two, or, on a narrow screen, a row each with the
    /// name before the menu.
    private var settingsArea: some View {
        ViewThatFits(in: .horizontal) {
            HStack(spacing: 18) {
                topicSetting
                difficultySetting
                lengthSetting
                scriptSetting
            }

            VStack(alignment: .leading, spacing: 10) {
                HStack(spacing: 18) {
                    topicSetting
                    difficultySetting
                }
                HStack(spacing: 18) {
                    lengthSetting
                    scriptSetting
                }
            }

            Grid(alignment: .leading, horizontalSpacing: 12, verticalSpacing: 8) {
                settingRow("Topic") { topicMenu }
                settingRow("Difficulty") { difficultyMenu }
                settingRow("Length") { lengthMenu }
                settingRow("Script") { scriptMenu }
            }
        }
    }

    private func settingRow(_ name: String, @ViewBuilder menu: () -> some View) -> some View {
        GridRow {
            Text(name)
                .foregroundStyle(.secondary)
                .fixedSize()
            menu()
        }
    }

    private var topicMenu: some View {
        MenuChoice(title: "Topic", selection: $category, options: [("", "Any Topic")] + reading.categories.map { ($0.id, $0.name) })
    }

    private var difficultyMenu: some View {
        MenuChoice(title: "Difficulty", selection: $level, options: [(-1, "Automatic")] + ReadingLevel.allCases.map { ($0.rawValue, $0.name) })
    }

    private var lengthMenu: some View {
        MenuChoice(title: "Length", selection: $length, options: QuickReadingLength.allCases.map { ($0.rawValue, $0.name) })
    }

    private var scriptMenu: some View {
        MenuChoice(title: "Script", selection: $script, options: ReadingScript.allCases.map { ($0.rawValue, $0 == .any ? "Any" : $0.name) })
            .help("Only texts without kanji: in hiragana alone, or in hiragana and katakana")
    }

    private var topicSetting: some View {
        LabeledMenu(label: "Topic") { topicMenu }
    }

    private var difficultySetting: some View {
        LabeledMenu(label: "Difficulty") { difficultyMenu }
    }

    private var lengthSetting: some View {
        LabeledMenu(label: "Length") { lengthMenu }
    }

    private var scriptSetting: some View {
        LabeledMenu(label: "Script") { scriptMenu }
    }

    private var settings: QuickReadingSettings {
        QuickReadingSettings(category: category.isEmpty ? nil : category, level: ReadingLevel(rawValue: level), length: QuickReadingLength(rawValue: length) ?? .automatic, script: ReadingScript(rawValue: script) ?? .any)
    }

    /// The best text not shown yet; when every fitting text has been shown, the best one again.
    private func findText() async {
        guard let library = reading.library else { return }
        isChoosing = true
        defer { isChoosing = false }

        if reading.profile.strengths.isEmpty {
            await reading.reloadProfile(from: state)
        }

        if let current = choice {
            shown.insert(current.text.id)
        }

        let profile = reading.profile
        let history = reading.recent
        let settings = settings
        var chosen = await state.attempt("Choosing a text") {
            try await QuickReading.choose(library: library, profile: profile, history: history, settings: settings, skipping: shown)
        } ?? nil

        if chosen == nil && !shown.isEmpty {
            shown = []
            chosen = await state.attempt("Choosing a text") {
                try await QuickReading.choose(library: library, profile: profile, history: history, settings: settings, skipping: [])
            } ?? nil
        }

        choice = chosen
        foundNothing = chosen == nil
    }
}

private struct QuickReadingResult: View {
    @Environment(\.akarui) private var akarui
    let choice: QuickReadingChoice
    let categoryName: String?
    let read: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 4) {
                HStack(alignment: .firstTextBaseline, spacing: 10) {
                    Text(choice.text.title)
                        .font(akarui.characterFont(size: 24))
                        .foregroundStyle(akarui.colors.ink)
                    LevelBadge(level: choice.text.level)
                    Spacer()
                }

                Text(([choice.text.author, categoryName, "\(choice.text.readingMinutes) min"] as [String?]).compactMap { $0 }.joined(separator: " · "))
                    .foregroundStyle(.secondary)
            }

            Text(choice.text.excerpt)
                .font(akarui.characterFont(size: 15))
                .foregroundStyle(akarui.colors.ink.opacity(0.85))
                .lineLimit(2)

            VStack(alignment: .leading, spacing: 2) {
                ForEach(choice.reasons, id: \.self) { reason in
                    Text(reason).font(.callout).foregroundStyle(.secondary)
                }

                if !choice.relaxed.isEmpty {
                    Text("Nothing fitted every setting, so the \(choice.relaxed.joined(separator: ", ")) was widened.")
                        .font(.callout)
                        .foregroundStyle(.secondary)
                }
            }

            if choice.isHarderThanWanted {
                Label("This may be more challenging than you prefer: it is the closest text the library has.", systemImage: "exclamationmark.triangle")
                    .font(.callout)
                    .foregroundStyle(akarui.colors.ink)
            }

            Button("Read", action: read)
                .buttonStyle(.bordered)
                .keyboardShortcut(.defaultAction)
                .padding(.top, 4)
        }
    }
}
