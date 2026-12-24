import SwiftUI

/// What the learner asked to see: a script, a level, a filter and a search.
private struct CardQuery: Equatable {
    var script: String
    var level = 5
    var filter = "all"
    var search = ""
}

private let scripts = [
    Choice(value: "kanji", label: "Kanji"),
    Choice(value: "hiragana", label: "Hiragana"),
    Choice(value: "katakana", label: "Katakana"),
]

/// All characters, by level, with a line under each that grows as it becomes familiar. Choosing a
/// level slides the new cards in like the next slide; the controls stay where they are.
///
/// A chosen character opens in an inspector: beside the cards where there is room (iPad, the inner
/// display of iPhone Duo), so the learner can go through them one after another, and as a sheet on
/// narrow screens. On the Mac it opens as a page of its own, with Back to the cards; holding a card
/// down peeks at it instead.
struct CardsPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @State private var inspectedSymbol: String?
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @State private var query: CardQuery?
    @State private var typedSearch = ""
    @State private var browse: BrowseState?
    @State private var movesForward = true
    /// The choices of the controls, kept from the last cards shown, so that the controls stay as
    /// they are while other cards load: only the chosen one moves.
    @State private var kanjiLevels: [Choice] = []
    @State private var filters: [Choice] = []
    #if os(macOS)
    @State private var openedSymbols: [String] = []
    #endif

    var body: some View {
        #if os(macOS)
        PageNavigationStack(path: $openedSymbols) {
            page
                .characterPeekHost()
                .navigationDestination(for: String.self) { symbol in
                    CharacterSheet(symbol: symbol, isPage: true)
                }
        }
        .pageLoading(browse == nil)
        #else
        NavigationStack {
            Group {
                if sizeClass == .compact {
                    // A narrow screen: the character as a sheet, with its close button.
                    page
                        .navigationTitle("Cards")
                        .sheet(isPresented: isInspecting) {
                            if let inspectedSymbol {
                                CharacterSheet(symbol: inspectedSymbol)
                            }
                        }
                } else {
                    page
                        .navigationTitle("Cards")
                        .inspector(isPresented: isInspecting) {
                            if let inspectedSymbol {
                                CharacterSheet(symbol: inspectedSymbol, isInInspector: true)
                                    .inspectorColumnWidth(min: 320, ideal: 400, max: 560)
                            }
                        }
                }
            }
            .searchable(text: $typedSearch, placement: .navigationBarDrawer(displayMode: .always), prompt: Text("Meaning, reading or kanji"))
        }
        #endif
    }

    private var page: some View {
        layout
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(akarui.colors.page)
        #if os(macOS)
        .cornerSearch(text: $typedSearch, prompt: "Meaning, reading or kanji")
        #endif
        .onAppear(perform: startQueryIfNeeded)
        .task(id: requestKey) {
            await loadBrowse()
        }
        .task(id: typedSearch) {
            await searchWhenTypingPauses()
        }
    }

    /// On the Mac the cards scroll away under the controls and the toolbar into a haze of the
    /// page's colour, as the decks do under their levels.
    @ViewBuilder private var layout: some View {
        #if os(macOS)
        tiles
            .contentMargins(.horizontal, 16, for: .scrollContent)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            .softTopBar {
                VStack(alignment: .leading, spacing: 12) {
                    controls
                }
                .padding(.horizontal, 16)
                .padding(.top, 16)
                .padding(.bottom, 10)
                .background(PageHaze(color: akarui.colors.page))
            }
            .softWindowTop()
        #else
        VStack(alignment: .leading, spacing: 12) {
            controls
            tiles
        }
        .padding(.horizontal, 16)
        .padding(.top, 16)
        #endif
    }

    private func open(_ symbol: String) {
        #if os(macOS)
        openedSymbols.append(symbol)
        #else
        inspectedSymbol = symbol
        #endif
    }

    private var isInspecting: Binding<Bool> {
        Binding(get: { inspectedSymbol != nil }, set: { isShown in if !isShown { inspectedSymbol = nil } })
    }

    // Controls

    @ViewBuilder private var controls: some View {
        #if os(macOS)
        macControls
        #else
        stackedControls
        #endif
    }

    #if os(macOS)
    /// On the Mac the choices are glass controls in centred rows that wrap when the window is narrow,
    /// as on Decks; the search is the magnifying glass in the window's top right corner.
    @ViewBuilder private var macControls: some View {
        let currentQuery = query ?? CardQuery(script: "kanji")

        CenteredFlowLayout(spacing: 16, lineSpacing: 12) {
            GlassChoice(choices: scripts, chosenValue: currentQuery.script, label: "Script") { script in
                change(within: scripts, from: currentQuery.script, to: script) { $0.script = script }
            }

            if currentQuery.script == "kanji", !kanjiLevels.isEmpty {
                GlassChoice(choices: kanjiLevels, chosenValue: String(currentQuery.level), label: "Level") { level in
                    change(within: kanjiLevels, from: String(currentQuery.level), to: level) { $0.level = Int(level) ?? 5 }
                }
            }

            if !filters.isEmpty {
                GlassChoice(choices: filters, chosenValue: currentQuery.filter, label: "Show") { filter in
                    change(within: filters, from: currentQuery.filter, to: filter) { $0.filter = filter }
                }
            }

        }
        .frame(maxWidth: .infinity)

        // The count of another level or filter slides in with its cards; old and new overlap as they pass.
        ZStack {
            if let browse {
                LearnedLine(browse: browse)
                    .id(groupKey(of: browse))
                    .transition(slideTransition)
            }
        }
        .frame(maxWidth: .infinity)
    }
    #endif

    @ViewBuilder private var stackedControls: some View {
        let currentQuery = query ?? CardQuery(script: "kanji")

        SegmentedChoice(choices: scripts, chosenValue: currentQuery.script) { script in
            change(within: scripts, from: currentQuery.script, to: script) { $0.script = script }
        }
        .fixedSize(horizontal: false, vertical: true)

        if let browse {
            if browse.script == "kanji" {
                SegmentedChoice(choices: browse.levels, chosenValue: String(browse.level)) { level in
                    change(within: browse.levels, from: String(browse.level), to: level) { $0.level = Int(level) ?? 5 }
                }
            }

            SegmentedChoice(choices: browse.filters, chosenValue: browse.filter) { filter in
                change(within: browse.filters, from: browse.filter, to: filter) { $0.filter = filter }
            }

            LearnedLine(browse: browse)
                .id(groupKey(of: browse))
                .transition(slideTransition)
                .frame(maxWidth: .infinity, alignment: .leading)
        }
    }

    private func change(within choices: [Choice], from before: String, to after: String, update: (inout CardQuery) -> Void) {
        let values = choices.map(\.valueText)
        let beforePosition = values.firstIndex(of: before) ?? 0
        let afterPosition = values.firstIndex(of: after) ?? 0
        movesForward = afterPosition >= beforePosition

        var changedQuery = query ?? CardQuery(script: "kanji")
        update(&changedQuery)
        query = changedQuery
    }

    // Tiles

    @ViewBuilder private var tiles: some View {
        if let browse {
            TileGrid(tiles: browse.tiles, group: groupKey(of: browse), transition: slideTransition, chosenSymbol: inspectedSymbol, open: open)
        }
    }

    /// A new level or filter slides in like the next slide; a search only replaces the tiles.
    private func groupKey(of browse: BrowseState) -> String {
        "\(browse.script)|\(browse.level)|\(browse.filter)"
    }

    private var slideTransition: AnyTransition {
        guard akarui.usesAnimations else {
            return .identity
        }

        let entering = AnyTransition.offset(x: movesForward ? 48 : -48).combined(with: .opacity)
        let leaving = AnyTransition.offset(x: movesForward ? -48 : 48).combined(with: .opacity)

        return .asymmetric(insertion: entering, removal: leaving)
    }

    // Loading

    private func startQueryIfNeeded() {
        if query == nil {
            query = CardQuery(script: state.settings?.study.script ?? "kanji")
        }
    }

    private var requestKey: String {
        guard let query else {
            return ""
        }

        return "\(query.script)|\(query.level)|\(query.filter)|\(query.search)|\(state.progressVersion)"
    }

    private func loadBrowse() async {
        guard let query else {
            return
        }

        let request: [String: JSONValue] = [
            "script": .string(query.script),
            "level": JSONValue(query.level),
            "filter": .string(query.filter),
            "search": .string(query.search),
        ]

        let loaded = await state.attempt("Loading the cards") { try await state.engine.send("browse", request, as: BrowseState.self) }

        guard let loaded, !Task.isCancelled else {
            return
        }

        if loaded.script == "kanji", loaded.levels != kanjiLevels {
            kanjiLevels = loaded.levels
        }

        if loaded.filters != filters {
            filters = loaded.filters
        }

        // The engine has the last word on the level and the filter (one may no longer be offered).
        if var shown = self.query, shown.script == loaded.script, shown.level != loaded.level || shown.filter != loaded.filter {
            shown.level = loaded.level
            shown.filter = loaded.filter
            self.query = shown
        }

        withAnimation(akarui.animation(.easeOut(duration: 0.24))) {
            browse = loaded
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

/// The app's search field: a magnifying glass and the text, on glass.
struct SearchField: View {
    @Environment(\.akarui) private var akarui
    @Binding var text: String
    var prompt = "Search: meaning, reading or character"

    var body: some View {
        HStack(spacing: 8) {
            Image(systemName: "magnifyingglass").foregroundStyle(akarui.colors.muted)
            TextField(prompt, text: $text)
                .textFieldStyle(.plain)
                .autocorrectionDisabled()
                .submitLabel(.search)

            if !text.isEmpty {
                Button {
                    text = ""
                } label: {
                    Image(systemName: "xmark.circle.fill").foregroundStyle(akarui.colors.muted)
                }
                .buttonStyle(.plain)
                .help("Clear")
                .accessibilityLabel("Clear the search")
            }
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 10)
        .glassControl(in: Capsule())
    }
}

/// Choices in one glass capsule as tall as the search field, the chosen one lit in the accent colour.
/// Each choice is a button, so the keyboard and VoiceOver reach it like any other.
struct GlassChoice: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.isEnabled) private var isEnabled
    let choices: [Choice]
    let chosenValue: String
    let label: String
    let choose: (String) -> Void
    @Namespace private var selection

    var body: some View {
        HStack(spacing: 2) {
            ForEach(choices, id: \.valueText) { choice in
                let isChosen = choice.valueText == chosenValue

                Button {
                    withAnimation(akarui.animation(.snappy(duration: 0.25))) { choose(choice.valueText) }
                } label: {
                    Text(choice.label)
                        .font(.callout.weight(isChosen ? .semibold : .regular))
                        .foregroundStyle(isChosen ? akarui.colors.accent : akarui.colors.ink.opacity(isEnabled ? 0.85 : 0.4))
                        .padding(.horizontal, 8)
                        .frame(height: 30)
                        .background {
                            if isChosen {
                                Capsule()
                                    .fill(akarui.colors.accentSoft)
                                    .matchedGeometryEffect(id: "chosen", in: selection)
                            }
                        }
                        .contentShape(Capsule())
                }
                .buttonStyle(.plain)
                .accessibilityLabel(choice.label)
                .accessibilityAddTraits(isChosen ? .isSelected : [])
            }
        }
        .padding(4)
        .glassControl(in: Capsule())
        .fixedSize()
        .accessibilityElement(children: .contain)
        .accessibilityLabel(label)
    }
}

#if os(macOS)
extension View {
    /// Search in the top right corner of the window: a round glass magnifying glass that grows into
    /// a field when clicked (or with ⌘F). The toolbar item keeps the open width all the time and has
    /// no background of its own, so the toolbar never resizes it; the glass inside grows smoothly.
    func cornerSearch(text: Binding<String>, prompt: String) -> some View {
        modifier(CornerSearch(text: text, prompt: prompt, trailing: EmptyView()))
    }

    /// The same, with something after the search, such as a button that belongs beside it.
    func cornerSearch<Trailing: View>(text: Binding<String>, prompt: String, @ViewBuilder trailing: () -> Trailing) -> some View {
        modifier(CornerSearch(text: text, prompt: prompt, trailing: trailing()))
    }
}

private struct CornerSearch<Trailing: View>: ViewModifier {
    @Binding var text: String
    let prompt: String
    let trailing: Trailing

    func body(content: Content) -> some View {
        if #available(macOS 26, *) {
            content.toolbar {
                ToolbarItem(placement: .primaryAction) { search }
                    .sharedBackgroundVisibility(.hidden)
            }
        } else {
            content.toolbar {
                ToolbarItem(placement: .primaryAction) { search }
            }
        }
    }

    private var search: some View {
        HStack(spacing: 12) {
            ExpandingSearch(text: $text, prompt: prompt)
                .frame(width: ExpandingSearch.openWidth, alignment: .trailing)

            trailing
        }
    }
}

/// A magnifying glass that grows into a search field when clicked (or with ⌘F), and shrinks back when
/// the learner clicks anywhere else or presses Esc. A search that is still typed in keeps filtering
/// while closed, and the glass is then tinted so that this shows.
private struct ExpandingSearch: View {
    @Environment(\.akarui) private var akarui
    @Binding var text: String
    let prompt: String
    @State private var isOpen = false
    @State private var area = AreaView()
    @State private var clickMonitor: Any?
    @FocusState private var isFocused: Bool

    static let openWidth: CGFloat = 240
    /// As wide as it is tall, so that closed it is a circle.
    static let closedWidth: CGFloat = 38
    private static let motion = Animation.spring(duration: 0.42, bounce: 0.08)

    var body: some View {
        // The same views open and closed: only the width and the field's opacity change, in one
        // animation, so the capsule grows smoothly instead of being rebuilt.
        HStack(spacing: 0) {
            Image(systemName: "magnifyingglass")
                .foregroundStyle(iconStyle)
                .frame(width: Self.closedWidth, height: Self.closedWidth)

            TextField(prompt, text: $text)
                .textFieldStyle(.plain)
                .autocorrectionDisabled()
                .focused($isFocused)
                .onExitCommand(perform: clear)
                .opacity(isOpen ? 1 : 0)
                .disabled(!isOpen)
                .accessibilityHidden(!isOpen)

            Button(action: clear) {
                Image(systemName: "xmark.circle.fill").foregroundStyle(.secondary)
            }
            .buttonStyle(.plain)
            .padding(.trailing, 10)
            .opacity(isOpen && !text.isEmpty ? 1 : 0)
            .allowsHitTesting(isOpen && !text.isEmpty)
            .help("Clear")
            .accessibilityLabel("Clear the search")
            .accessibilityHidden(!isOpen || text.isEmpty)
        }
        .frame(width: isOpen ? Self.openWidth : Self.closedWidth, height: Self.closedWidth, alignment: .leading)
        .clipShape(Capsule())
        .glassControl(in: Capsule())
        .background(AreaReader(area: area))
        .onTapGesture {
            if !isOpen {
                open()
            }
        }
        .help(isOpen ? "" : (text.isEmpty ? "Search (⌘F)" : "Searching “\(text)”"))
        .accessibilityElement(children: isOpen ? .contain : .ignore)
        .accessibilityLabel(isOpen ? "" : "Search")
        .accessibilityAddTraits(isOpen ? [] : .isButton)
        .accessibilityAction { open() }
        .background {
            // ⌘F opens the field from anywhere on the page.
            Button("Search", action: open)
                .keyboardShortcut("f")
                .hidden()
        }
        .onDisappear(perform: stopWatchingClicks)
    }

    private var iconStyle: AnyShapeStyle {
        if isOpen {
            return AnyShapeStyle(.secondary)
        }

        return text.isEmpty ? AnyShapeStyle(.primary) : AnyShapeStyle(akarui.colors.accent)
    }

    private func open() {
        guard !isOpen else {
            isFocused = true
            return
        }

        withAnimation(Self.motion) { isOpen = true }
        watchClicks()

        // Focus once the field has mostly grown, so the caret does not jump in while it moves.
        Task {
            try? await Task.sleep(for: .milliseconds(180))
            isFocused = true
        }
    }

    private func clear() {
        text = ""
        close()
    }

    private func close() {
        isFocused = false
        stopWatchingClicks()
        withAnimation(Self.motion) { isOpen = false }
    }

    /// A click anywhere in the window outside the field closes it.
    private func watchClicks() {
        guard clickMonitor == nil else {
            return
        }

        let area = area
        let close = close
        clickMonitor = NSEvent.addLocalMonitorForEvents(matching: [.leftMouseDown, .rightMouseDown]) { event in
            MainActor.assumeIsolated {
                if !area.contains(event) {
                    close()
                }
            }
            return event
        }
    }

    private func stopWatchingClicks() {
        if let clickMonitor {
            NSEvent.removeMonitor(clickMonitor)
        }

        clickMonitor = nil
    }
}

/// Where the search sits in its window, so that a click can be told to be inside or outside it.
@MainActor
private final class AreaView {
    weak var view: NSView?

    func contains(_ event: NSEvent) -> Bool {
        guard let view, let window = view.window, event.window === window else {
            return false
        }

        return view.convert(view.bounds, to: nil).contains(event.locationInWindow)
    }
}

private struct AreaReader: NSViewRepresentable {
    let area: AreaView

    func makeNSView(context: Context) -> NSView {
        let view = NSView()
        area.view = view
        return view
    }

    func updateNSView(_ view: NSView, context: Context) {
        area.view = view
    }
}
#else
extension View {
    /// The system's search on iPhone and iPad: in the navigation bar, or at the bottom of the screen
    /// beside the tab bar where iOS puts it.
    func cornerSearch(text: Binding<String>, prompt: String) -> some View {
        searchable(text: text, prompt: Text(prompt))
    }

    /// The same, with something after the search in the navigation bar.
    func cornerSearch<Trailing: View>(text: Binding<String>, prompt: String, @ViewBuilder trailing: () -> Trailing) -> some View {
        let trailing = trailing()
        return searchable(text: text, prompt: Text(prompt))
            .toolbar {
                ToolbarItem(placement: .primaryAction) { trailing }
            }
    }
}
#endif

extension View {
    /// Liquid Glass, as the system's own search fields and toolbar buttons, where the system has it;
    /// before that the surface colour with a thin edge.
    func glassControl<S: InsettableShape>(in shape: S) -> some View {
        modifier(GlassControl(shape: shape))
    }
}

private struct GlassControl<S: InsettableShape>: ViewModifier {
    @Environment(\.akarui) private var akarui
    let shape: S

    func body(content: Content) -> some View {
        if #available(iOS 26, macOS 26, *) {
            content
                .contentShape(shape)
                .glassEffect(.regular.interactive(), in: shape)
        } else {
            content
                .background(shape.fill(akarui.colors.surface))
                .overlay(shape.strokeBorder(akarui.colors.ghost, lineWidth: 1))
                .contentShape(shape)
        }
    }
}

/// One scroll view for every group of cards: a new level or filter replaces only the cards inside
/// it, so that the controls above and the haze under them stay as they are.
private struct TileGrid: View {
    let tiles: [CharacterTile]
    /// The level and filter the cards are of; a new one slides in and starts from the top.
    let group: String
    let transition: AnyTransition
    let chosenSymbol: String?
    let open: (String) -> Void
    @State private var position = ScrollPosition(edge: .top)

    var body: some View {
        ScrollView {
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 72), spacing: 8)], spacing: 8) {
                ForEach(tiles) { tile in
                    CharacterTileView(tile: tile, isChosen: tile.symbol == chosenSymbol, open: open)
                }
            }
            .padding(.bottom, 16)
            .id(group)
            .transition(transition)
        }
        .scrollPosition($position)
        .scrollIndicators(.hidden)
        .scrollDismissesKeyboard(.immediately)
        .onChange(of: group) {
            position.scrollTo(edge: .top)
        }
    }
}

private struct CharacterTileView: View {
    @Environment(\.akarui) private var akarui
    #if os(macOS)
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    #endif
    let tile: CharacterTile
    let isChosen: Bool
    let open: (String) -> Void

    var body: some View {
        Button {
            #if os(macOS)
            guard peek?.shouldOpen(tile.symbol) ?? true else {
                return
            }
            #endif
            open(tile.symbol)
        } label: {
            ZStack(alignment: .bottomLeading) {
                JapaneseText(tile.symbol, size: 32)
                    .opacity(tile.isIntroduced ? 1 : 0.55)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)

                if tile.isIntroduced {
                    strengthLine
                }
            }
            .frame(width: 72, height: 72)
            .background(RoundedRectangle(cornerRadius: 16, style: .continuous).fill(akarui.colors.surface))
            .hoverHighlight(radius: 16, isChosen: isChosen)
            .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).strokeBorder(isChosen ? akarui.colors.accent : akarui.colors.ghost, lineWidth: isChosen ? 2 : 1))
            .iPadPointerHighlight(radius: 16)
        }
        .buttonStyle(PeekButtonStyle(symbol: tile.symbol))
        .accessibilityLabel(description)
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }

    /// Grows from a short mark to the tile's width as the character becomes familiar.
    private var strengthLine: some View {
        let share = min(1, max(0.08, tile.strength))

        return Capsule()
            .fill(akarui.colors.good)
            .frame(width: 48 * share, height: 4)
            .padding(.leading, 12)
            .padding(.bottom, 8)
    }

    private var description: String {
        if tile.isIntroduced {
            let percent = Int(tile.strength * 100)
            return "\(tile.symbol), \(percent)% strong"
        }

        return "\(tile.symbol), not studied yet"
    }
}

/// How many of the level's characters are learned; and how many
/// cards are shown when a filter or a search leaves out some of them.
private struct LearnedLine: View {
    @Environment(\.akarui) private var akarui
    let browse: BrowseState

    var body: some View {
        if browse.learnedCount != nil, let total = browse.totalCount, total > 0 {
            HStack(spacing: 6) {
                LearnedCountLine(learned: browse.learnedCount, total: total)

                if browse.tiles.count != total {
                    MutedText("· \(browse.countText) shown", size: 13)
                }
            }
            .accessibilityElement(children: .combine)
        } else {
            MutedText(browse.countText, size: 13)
        }
    }
}

/// "12 of 79 learned", the learned number a little brighter; on Cards and on Decks.
struct LearnedCountLine: View {
    @Environment(\.akarui) private var akarui
    let learned: Int?
    let total: Int?

    var body: some View {
        if let learned, let total, total > 0 {
            (Text("\(learned)").foregroundStyle(akarui.colors.ink).fontWeight(.semibold)
                + Text(" of \(total) learned").foregroundStyle(akarui.colors.muted))
                .font(.system(size: 13))
                .monospacedDigit()
        }
    }
}

/// A light veil of the page's colour behind the controls, from the top of the window to below
/// them. The system's soft scroll edge blurs what passes under the controls; over a grid of bright
/// cards that alone is faint, so this dims them as well, as a list of decks is dimmed under its
/// levels.
private struct PageHaze: View {
    let color: Color

    var body: some View {
        LinearGradient(
            stops: [
                .init(color: color.opacity(0.9), location: 0),
                .init(color: color.opacity(0.65), location: 0.55),
                .init(color: color.opacity(0), location: 1),
            ],
            startPoint: .top,
            endPoint: .bottom
        )
        .ignoresSafeArea(edges: .top)
        .allowsHitTesting(false)
    }
}
