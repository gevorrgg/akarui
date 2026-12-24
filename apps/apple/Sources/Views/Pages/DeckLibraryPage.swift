import SwiftUI

/// Decks, a page of the Mac: the deck library. One level at a time (N5 to Advanced), its decks as rows,
/// the learner's own decks above them. The search in the top right corner finds decks by name, topic, related words, meaning or the kanji itself. Opening a deck pushes its page;
/// Back returns here as it was.
struct DeckLibraryPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @State private var path: [DeckRoute] = []
    @State private var library: DeckLibrary?
    @State private var results: DeckLibrary?
    @State private var query = ""
    @State private var movesForward = true
    @State private var formPosition = ScrollPosition(edge: .top)
    @State private var isCreating = false
    /// Goes up whenever a deck of the learner's own is made, changed or deleted.
    @State private var decksVersion = 0
    /// The level last shown, for the next time the page opens.
    @AppStorage("decks.level") private var savedLevel = 5
    /// The level shown. Kept in the view's own state rather than read from the defaults, so that
    /// choosing a level changes it inside the choice's animation, the first time as every time.
    @State private var shownLevel: Int?

    var body: some View {
        PageNavigationStack(path: $path) {
            content
                .navigationTitle("Decks")
                .cornerSearch(title: "Decks", text: $query, prompt: "Search decks", onPhoneToo: true) {
                    NewDeckButton { isCreating = true }
                }
                .navigationDestination(for: DeckRoute.self) { route in
                    switch route {
                    case .deck(let id):
                        MacDeckPage(id: id) { symbol in
                            path.append(.character(symbol))
                        } changed: {
                            decksVersion += 1
                        } deleted: {
                            decksVersion += 1
                            path.removeAll { $0 == route }
                        }
                    case .character(let symbol):
                        CharacterSheet(symbol: symbol, isPage: true)
                    }
                }
        }
        .pageLoading(library == nil)
        .task(id: "\(state.progressVersion)|\(state.sessionTypesVersion)|\(decksVersion)") {
            library = await state.attempt("Loading the decks") {
                try await state.engine.send("decks", as: DeckLibrary.self)
            }
        }
        .task(id: "\(query)|\(state.progressVersion)|\(decksVersion)") {
            await search()
        }
        .sheet(isPresented: $isCreating) {
            DeckEditor(title: "New Deck", name: "", description: "", symbols: "") { name, description, symbols in
                let created = await state.attempt("Making the deck") {
                    try await state.engine.send("deck.create", ["name": .string(name), "description": .string(description), "symbols": .string(symbols)], as: DeckDetail.self)
                }

                if let created {
                    decksVersion += 1
                    path.append(.deck(created.id))
                }

                return created != nil
            }
        }
    }

    /// The levels, centred under the centred title, with the decks scrolling softly away under them.
    /// Search and New Deck are in the window's top right corner.
    private var content: some View {
        list
            .softTopBar {
                Group {
                    if isPhone {
                        // On iPhone the level is a small menu, with the count beside it: one short line.
                        HStack(spacing: 12) {
                            levelMenu
                                .disabled(!trimmedQuery.isEmpty)
                            learnedCount
                            Spacer(minLength: 0)
                        }
                        .padding(.horizontal, 20)
                    } else {
                        VStack(spacing: 12) {
                            levelPicker
                                .disabled(!trimmedQuery.isEmpty)
                            learnedCount
                        }
                    }
                }
                .frame(maxWidth: .infinity)
                .padding(.top, 8)
                .padding(.bottom, 4)
                #if os(iOS)
                .background(PageHaze(color: akarui.colors.page))
                #endif
            }
            .softWindowTop()
            .characterPeekHost()
    }

    private var list: some View {
        Group {
            if !trimmedQuery.isEmpty {
                searchResults
            } else if let library {
                levelForm(library, level: chosenDeckLevel(in: library))
            } else {
                ProgressView()
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
        .frame(maxHeight: .infinity)
    }

    @ViewBuilder private var levelPicker: some View {
        if let levels = library?.levels {
            GlassChoice(choices: levelChoices(levels), chosenValue: String(chosenLevel), label: "JLPT level") { level in
                choose(level, in: levels)
            }
        }
    }

    @ViewBuilder private var levelMenu: some View {
        if let levels = library?.levels {
            ChoiceMenu(choices: levelChoices(levels), chosenValue: String(chosenLevel), label: "JLPT level") { level in
                choose(level, in: levels)
            }
        }
    }

    /// The chosen level's count; another level's count slides in with its decks.
    private var learnedCount: some View {
        ZStack {
            if trimmedQuery.isEmpty, let library, let level = chosenDeckLevel(in: library) {
                LearnedCountLine(learned: level.learnedCount, total: level.totalCount)
                    .id(level.level)
                    .transition(slideTransition)
            }
        }
    }

    private func levelChoices(_ levels: [DeckLevel]) -> [Choice] {
        levels.map { Choice(value: JSONValue($0.level), label: $0.name.replacingOccurrences(of: "JLPT ", with: "")) }
    }

    private func choose(_ level: String, in levels: [DeckLevel]) {
        let order = levels.map(\.level)
        let chosen = Int(level) ?? 5
        movesForward = (order.firstIndex(of: chosen) ?? 0) >= (order.firstIndex(of: chosenLevel) ?? 0)
        shownLevel = chosen
        savedLevel = chosen
    }

    /// iPhone, and the iPhone Duo folded: room for one short line above the decks.
    private var isPhone: Bool {
        #if os(iOS)
        sizeClass == .compact
        #else
        false
        #endif
    }

    private func openDeck(_ id: String) {
        path.append(.deck(id))
    }

    private var chosenLevel: Int {
        shownLevel ?? savedLevel
    }

    private func chosenDeckLevel(in library: DeckLibrary) -> DeckLevel? {
        let levels = library.levels ?? []
        return levels.first { $0.level == chosenLevel } ?? levels.first
    }

    private var trimmedQuery: String {
        query.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    private func levelForm(_ library: DeckLibrary, level: DeckLevel?) -> some View {
        Form {
            if let custom = library.custom, !custom.isEmpty {
                FormSection(title: "My Decks") {
                    ForEach(custom) { deck in DeckRow(deck: deck, open: openDeck) }
                }
            }

            // Another level slides in like the next slide, as the cards do; the levels above and
            // the haze under them stay as they are.
            if let level {
                FormSection(title: level.name, footer: level.description) {
                    ForEach(level.decks) { deck in DeckRow(deck: deck, open: openDeck) }
                }
                .id(level.level)
                .transition(slideTransition)
            }
        }
        .akaruiForm()
        .scrollPosition($formPosition)
        .onChange(of: chosenLevel) {
            formPosition.scrollTo(edge: .top)
        }
    }

    private var slideTransition: AnyTransition {
        guard akarui.usesAnimations else {
            return .identity
        }

        let entering = AnyTransition.offset(x: movesForward ? 48 : -48).combined(with: .opacity)
        let leaving = AnyTransition.offset(x: movesForward ? -48 : 48).combined(with: .opacity)

        return .asymmetric(insertion: entering, removal: leaving)
    }

    @ViewBuilder
    private var searchResults: some View {
        let found = results?.search == trimmedQuery ? results?.results : nil

        if let found {
            if found.isEmpty {
                ContentUnavailableView.search(text: trimmedQuery)
            } else {
                Form {
                    FormSection(title: "Decks", footer: "Searched in deck names, topics and related words, and in what each kanji means.") {
                        ForEach(found) { deck in DeckRow(deck: deck, showsLevel: true, open: openDeck) }
                    }
                }
                .akaruiForm()
            }
        } else {
            ProgressView()
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    /// Searches when typing pauses, not on every key.
    private func search() async {
        let search = trimmedQuery

        guard !search.isEmpty else {
            results = nil
            return
        }

        try? await Task.sleep(for: .milliseconds(200))

        guard !Task.isCancelled else {
            return
        }

        let found = await state.attempt("Searching the decks") {
            try await state.engine.send("decks", ["search": .string(search)], as: DeckLibrary.self)
        }

        if !Task.isCancelled, let found {
            results = found
        }
    }
}

/// New Deck, a glass circle as large as the closed search, right of it in the window's corner.
private struct NewDeckButton: View {
    @Environment(\.akarui) private var akarui
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            Image(systemName: "plus")
                .font(.body.weight(.medium))
                .foregroundStyle(akarui.colors.ink)
                .frame(width: 38, height: 38)
                .glassControl(in: Circle())
        }
        .buttonStyle(.plain)
        .keyboardShortcut("n", modifiers: [.command, .shift])
        .help("New Deck (⇧⌘N)")
        .accessibilityLabel("New Deck")
    }
}

extension View {
    /// Controls above a scrolling list that the list passes under: on iOS and macOS 26 the list fades out
    /// beneath them as it does beneath the toolbar, instead of being cut off at a hard edge.
    @ViewBuilder
    func softTopBar(@ViewBuilder _ bar: () -> some View) -> some View {
        if #available(iOS 26, macOS 26, *) {
            safeAreaBar(edge: .top, content: bar)
        } else {
            safeAreaInset(edge: .top, content: bar)
        }
    }
}

enum DeckRoute: Hashable {
    case deck(String)
    /// A kanji of a deck, opened as a page of its own.
    case character(String)
}

/// A deck in the library: its first kanji, its name, its size and how much of it is learned.
private struct DeckRow: View {
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    let deck: DeckSummary
    var showsLevel = false
    let open: (String) -> Void

    /// A click opens the deck as a link would; holding it down peeks at it instead.
    var body: some View {
        Button {
            if peek?.shouldOpen(.deck(deck.id)) ?? true {
                open(deck.id)
            }
        } label: {
            HStack(spacing: 12) {
                JapaneseText(String(deck.preview.prefix(3)), size: 20)
                    .lineLimit(1)
                    .frame(width: 72, alignment: .leading)
                    .accessibilityHidden(true)

                RowLabel(title: deck.name, detail: detail)
                    .frame(maxWidth: .infinity, alignment: .leading)

                if deck.isInStudy {
                    Image(systemName: "checkmark.circle.fill")
                        .foregroundStyle(.green)
                        .help("In your study list")
                        .accessibilityLabel("In your study list")
                }

                if deck.learnedCount > 0 || deck.learningCount > 0 {
                    Text("\(deck.learnedCount)/\(deck.count)")
                        .monospacedDigit()
                        .foregroundStyle(.secondary)
                        .help("\(deck.learnedCount) of \(deck.count) learned")
                        .accessibilityLabel("\(deck.learnedCount) of \(deck.count) learned")
                }

                Image(systemName: "chevron.right")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(.tertiary)
                    .accessibilityHidden(true)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(PeekButtonStyle(deck: deck.id))
        .accessibilityAddTraits(.isLink)
    }

    private var detail: String {
        var parts = [deck.count == 1 ? "1 kanji" : "\(deck.count) kanji"]

        if showsLevel {
            parts.insert(deck.levelName, at: 0)
        }

        if !deck.matches.isEmpty {
            parts.append(deck.matches)
        } else if !deck.description.isEmpty {
            parts.append(deck.description)
        }

        return parts.joined(separator: " · ")
    }
}

// The deck page

/// One deck: what it is, Add to Study and Start Exercise, and its kanji in a centred grid, each with
/// its meaning and kun reading, outlined by how well it is known. A kanji opens the same
/// character page as everywhere else, beside the row.
private struct MacDeckPage: View {
    @Environment(AppState.self) private var state
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let id: String
    let open: (String) -> Void
    let changed: () -> Void
    let deleted: () -> Void
    @State private var detail: DeckDetail?
    @State private var isEditing = false
    @State private var isConfirmingDelete = false

    var body: some View {
        Group {
            if let detail {
                page(detail)
            } else {
                ProgressView()
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
        .toolbarHaze()
        .softWindowTop()
        .navigationTitle(detail?.name ?? "")
        .toolbar {
            if let detail, detail.isCustom {
                ToolbarItem(placement: .primaryAction) {
                    Menu {
                        Button("Edit Deck…") { isEditing = true }
                        Button("Delete Deck…", role: .destructive) { isConfirmingDelete = true }
                    } label: {
                        Label("Deck", systemImage: "ellipsis.circle")
                    }
                    .help("Edit or delete this deck")
                }
            }
        }
        .task(id: "\(id)|\(state.progressVersion)") {
            await load()
        }
        .characterPeekHost()
        .sheet(isPresented: $isEditing) {
            if let detail {
                DeckEditor(title: "Edit Deck", name: detail.name, description: detail.description, symbols: detail.kanji.map(\.symbol).joined()) { name, description, symbols in
                    await save(["name": .string(name), "description": .string(description), "symbols": .string(symbols)], while: "Changing the deck")
                }
            }
        }
        .confirmationDialog("Delete “\(detail?.name ?? "")”?", isPresented: $isConfirmingDelete) {
            Button("Delete", role: .destructive) { Task { await delete() } }
        } message: {
            Text("The kanji and your progress with them stay.")
        }
    }

    private func page(_ detail: DeckDetail) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                VStack(alignment: .leading, spacing: 6) {
                    if !detail.description.isEmpty {
                        Text(detail.description)
                            .font(.title3)
                            .foregroundStyle(akarui.colors.ink)
                    }

                    Text(summary(detail))
                        .foregroundStyle(.secondary)
                        .monospacedDigit()
                }

                actions(detail)

                if detail.kanji.isEmpty {
                    ContentUnavailableView {
                        Label("No Kanji Yet", systemImage: "character.book.closed")
                    } description: {
                        Text("Add kanji to this deck with Edit Deck.")
                    }
                } else {
                    KanjiGrid(kanji: detail.kanji, open: open, remove: removal(in: detail))
                    legend
                }
            }
            .padding(24)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
    }

    /// Only a deck of the learner's own can lose a kanji.
    private func removal(in detail: DeckDetail) -> ((String) -> Void)? {
        guard detail.isCustom else {
            return nil
        }

        return { symbol in remove(symbol) }
    }

    private func summary(_ detail: DeckDetail) -> String {
        let count = detail.count == 1 ? "1 kanji" : "\(detail.count) kanji"
        let newCount = detail.count - detail.learnedCount - detail.learningCount
        return "\(count) · \(detail.learnedCount) learned · \(detail.learningCount) learning · \(newCount) not started"
    }

    private func actions(_ detail: DeckDetail) -> some View {
        HStack(spacing: 12) {
            Button {
                navigator.startSession(onlySymbols: detail.kanji.map(\.symbol))
            } label: {
                Label("Start Exercise", systemImage: "play.fill")
            }
            .prominentAction()
            .help("Practise only the kanji of this deck")

            Button {
                Task { await changeStudy(add: !detail.isInStudy) }
            } label: {
                if detail.isInStudy {
                    Label("Remove from Study", systemImage: "minus.circle")
                } else {
                    Label("Add to Study", systemImage: "plus.circle")
                }
            }
            .buttonStyle(.bordered)
            .help(detail.isInStudy ? "Take these kanji out of My list. Progress stays." : "Put these kanji in My list, the session type of the kanji you collect")

            if detail.studyCount > 0 && !detail.isInStudy {
                Text("\(detail.studyCount) of \(detail.count) already in My list")
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
        }
        .controlSize(.large)
        .disabled(detail.kanji.isEmpty)
    }

    private var legend: some View {
        HStack(spacing: 16) {
            LegendItem(color: akarui.colors.good, label: "Learned")
            LegendItem(color: akarui.colors.accent.opacity(0.45), label: "Learning")
        }
        .frame(maxWidth: .infinity)
        .font(.callout)
        .foregroundStyle(.secondary)
        .accessibilityElement(children: .combine)
    }

    // Talking to the engine

    private func load() async {
        let loaded = await state.attempt("Opening the deck") {
            try await state.engine.send("deck", ["id": .string(id)], as: DeckDetail.self)
        }

        if let loaded {
            detail = loaded
        }
    }

    private func changeStudy(add: Bool) async {
        let changedDetail = await state.attempt(add ? "Adding the deck to study" : "Removing the deck from study") {
            try await state.engine.send("deck.study", ["id": .string(id), "add": .bool(add)], as: DeckDetail.self)
        }

        if let changedDetail {
            detail = changedDetail
            // My list is a session type: Learn and Exercises show it.
            state.sessionTypesChanged()
        }
    }

    private func save(_ changes: [String: JSONValue], while action: String) async -> Bool {
        let saved = await state.attempt(action) {
            try await state.engine.send("deck.save", changes.merging(["id": .string(id)]) { change, _ in change }, as: DeckDetail.self)
        }

        if let saved {
            detail = saved
            changed()
        }

        return saved != nil
    }

    private func remove(_ symbol: String) {
        guard let detail else {
            return
        }

        let symbols = detail.kanji.map(\.symbol).filter { $0 != symbol }.joined()
        Task { _ = await save(["symbols": .string(symbols)], while: "Removing \(symbol) from the deck") }
    }

    private func delete() async {
        let isDeleted = await state.attempt("Deleting the deck") {
            _ = try await state.engine.send("deck.delete", ["id": .string(id)])
            return true
        }

        if isDeleted == true {
            deleted()
        }
    }
}

private struct LegendItem: View {
    let color: Color
    let label: String

    var body: some View {
        HStack(spacing: 6) {
            RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(color, lineWidth: 2)
                .frame(width: 14, height: 14)
            Text(label)
        }
    }
}

/// The kanji of a deck in rows that wrap with the window, the last row centred under the others. A
/// deck holds at most a couple of dozen kanji, so every one is laid out at once. The arrow keys move
/// along them and Return or Space opens the kanji, as clicking does.
private struct KanjiGrid: View {
    let kanji: [DeckKanji]
    let open: (String) -> Void
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    let remove: ((String) -> Void)?
    @State private var focusedIndex = 0
    @FocusState private var isFocused: Bool

    var body: some View {
        CenteredFlowLayout(spacing: 6, lineSpacing: 10) {
            ForEach(Array(kanji.enumerated()), id: \.element.id) { index, item in
                KanjiItem(
                    kanji: item,
                    isFocused: isFocused && index == focusedIndex
                ) {
                    focusedIndex = index

                    if peek?.shouldOpen(item.symbol) ?? true {
                        open(item.symbol)
                    }
                }
                #if os(macOS)
                // On iPhone and iPad holding a kanji shows its card; a kanji is taken out with Edit.
                .contextMenu {
                    Button("Open \(item.symbol)") { open(item.symbol) }

                    if let remove {
                        Button("Remove from Deck", role: .destructive) { remove(item.symbol) }
                    }
                }
                #endif
            }
        }
        .frame(maxWidth: .infinity)
        .focusable()
        .focused($isFocused)
        .focusEffectDisabled()
        .onKeyPress(.leftArrow) { move(by: -1) }
        .onKeyPress(.rightArrow) { move(by: 1) }
        .onKeyPress(.return) { openFocused() }
        .onKeyPress(.space) { openFocused() }
        .accessibilityElement(children: .contain)
        .accessibilityLabel("Kanji of the deck")
    }

    private func move(by offset: Int) -> KeyPress.Result {
        focusedIndex = min(max(0, focusedIndex + offset), kanji.count - 1)
        return .handled
    }

    private func openFocused() -> KeyPress.Result {
        guard kanji.indices.contains(focusedIndex) else {
            return .ignored
        }

        open(kanji[focusedIndex].symbol)
        return .handled
    }
}

/// Lays its views out in rows as wide as it is given, each row centred, so that a last row that is
/// not full sits in the middle rather than at the left.
struct CenteredFlowLayout: Layout {
    var spacing: CGFloat
    var lineSpacing: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let width = proposal.width ?? .infinity
        let rows = arrange(subviews, in: width)
        let height = rows.map(\.height).reduce(0, +) + lineSpacing * CGFloat(max(0, rows.count - 1))
        let widest = rows.map(\.width).max() ?? 0

        return CGSize(width: proposal.width ?? widest, height: height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var y = bounds.minY

        for row in arrange(subviews, in: bounds.width) {
            var x = bounds.minX + (bounds.width - row.width) / 2

            for index in row.indexes {
                let size = subviews[index].sizeThatFits(.unspecified)
                subviews[index].place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(size))
                x += size.width + spacing
            }

            y += row.height + lineSpacing
        }
    }

    private struct Row {
        var indexes: [Int] = []
        var width: CGFloat = 0
        var height: CGFloat = 0
    }

    private func arrange(_ subviews: Subviews, in width: CGFloat) -> [Row] {
        var rows: [Row] = []
        var row = Row()

        for index in subviews.indices {
            let size = subviews[index].sizeThatFits(.unspecified)
            let widthWithItem = row.indexes.isEmpty ? size.width : row.width + spacing + size.width

            if widthWithItem > width, !row.indexes.isEmpty {
                rows.append(row)
                row = Row(indexes: [index], width: size.width, height: size.height)
            } else {
                row.indexes.append(index)
                row.width = widthWithItem
                row.height = max(row.height, size.height)
            }
        }

        if !row.indexes.isEmpty {
            rows.append(row)
        }

        return rows
    }
}

/// One kanji, without a box: the character, its meaning and its kun reading (or its on reading when
/// it has none). A thin outline appears only once it is being learned: green when learned.
private struct KanjiItem: View {
    @Environment(\.akarui) private var akarui
    let kanji: DeckKanji
    let isFocused: Bool
    let open: () -> Void
    @State private var isHovered = false

    var body: some View {
        Button(action: open) {
            VStack(spacing: 3) {
                JapaneseText(kanji.symbol, size: 40)
                    .frame(height: 50)

                Text(kanji.meaning)
                    .font(.caption.weight(.medium))
                    .foregroundStyle(akarui.colors.ink)
                    .lineLimit(1)
                    .minimumScaleFactor(0.75)

                JapaneseText(reading, size: 11, color: akarui.colors.muted)
                    .lineLimit(1)
                    .minimumScaleFactor(0.7)
            }
            .padding(.vertical, 8)
            .padding(.horizontal, 4)
            .frame(width: 92)
            .background {
                RoundedRectangle(cornerRadius: 12, style: .continuous)
                    .fill(Color.primary.opacity(isHovered ? 0.06 : 0))
            }
            .overlay {
                if let outline {
                    RoundedRectangle(cornerRadius: 12, style: .continuous)
                        .strokeBorder(outline, lineWidth: 1.5)
                }
            }
            .overlay {
                if isFocused {
                    RoundedRectangle(cornerRadius: 14, style: .continuous)
                        .strokeBorder(Color.accentColor.opacity(0.6), lineWidth: 3)
                        .padding(-3)
                }
            }
            .contentShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
            .onHover { isHovered = $0 }
        }
        .buttonStyle(PeekButtonStyle(symbol: kanji.symbol))
        .help(kanji.meaning)
        .accessibilityLabel(accessibilityText)
    }

    private var reading: String {
        kanji.kunReading.isEmpty ? kanji.onReading : kanji.kunReading
    }

    private var outline: Color? {
        switch kanji.state {
        case "learned": akarui.colors.good
        case "learning": akarui.colors.accent.opacity(0.45)
        default: nil
        }
    }

    private var accessibilityText: String {
        let state = switch kanji.state {
        case "learned": "learned"
        case "learning": "learning"
        default: "not started"
        }
        let readingKind = kanji.kunReading.isEmpty ? "on reading" : "kun reading"
        return "\(kanji.symbol), \(kanji.meaning), \(readingKind) \(reading), \(state)"
    }
}

// Making and changing a deck

/// The name, description and kanji of a deck of the learner's own. Kanji are typed or pasted; the
/// engine keeps each known kanji once and drops anything else.
private struct DeckEditor: View {
    @Environment(\.dismiss) private var dismiss
    let title: String
    @State var name: String
    @State var description: String
    @State var symbols: String
    let save: (String, String, String) async -> Bool
    @State private var isSaving = false

    init(title: String, name: String, description: String, symbols: String, save: @escaping (String, String, String) async -> Bool) {
        self.title = title
        _name = State(initialValue: name)
        _description = State(initialValue: description)
        _symbols = State(initialValue: symbols)
        self.save = save
    }

    var body: some View {
        #if os(macOS)
        VStack(alignment: .leading, spacing: 0) {
            fields

            HStack {
                Spacer()
                Button("Cancel", role: .cancel) { dismiss() }
                    .keyboardShortcut(.cancelAction)
                saveButton
                    .keyboardShortcut(.defaultAction)
            }
            .padding([.horizontal, .bottom], 20)
        }
        .frame(width: 460)
        .navigationTitle(title)
        #else
        // A sheet as iOS makes them: Cancel and Save in its bar.
        NavigationStack {
            fields
                .navigationTitle(title)
                .navigationBarTitleDisplayMode(.inline)
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) {
                        Button("Cancel", role: .cancel) { dismiss() }
                    }
                    ToolbarItem(placement: .confirmationAction) {
                        saveButton
                    }
                }
        }
        .interactiveDismissDisabled(isSaving)
        #endif
    }

    private var fields: some View {
        Form {
            Section {
                TextField("Name", text: $name)
                TextField("Description", text: $description, prompt: Text("Optional"))
            }

            Section {
                TextField("Kanji", text: $symbols, prompt: Text("Type or paste kanji"), axis: .vertical)
                    .lineLimit(3...8)
                    .font(.title3)
            } footer: {
                Text("Only kanji are kept, each once. Progress with them is shared with every other deck.")
                    .foregroundStyle(.secondary)
            }
        }
        .formStyle(.grouped)
    }

    private var saveButton: some View {
        Button("Save") {
            isSaving = true
            Task {
                if await save(name.trimmingCharacters(in: .whitespaces), description.trimmingCharacters(in: .whitespaces), symbols) {
                    dismiss()
                }
                isSaving = false
            }
        }
        .disabled(name.trimmingCharacters(in: .whitespaces).isEmpty || isSaving)
    }
}
