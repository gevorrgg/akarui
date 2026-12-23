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
struct CardsPage: View {
    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    @State private var query: CardQuery?
    @State private var typedSearch = ""
    @State private var browse: BrowseState?
    @State private var movesForward = true

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            controls
            tiles
        }
        .padding(.horizontal, 16)
        .padding(.top, 16)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(akarui.colors.page)
        .onAppear(perform: startQueryIfNeeded)
        .task(id: requestKey) {
            await loadBrowse()
        }
        .task(id: typedSearch) {
            await searchWhenTypingPauses()
        }
    }

    // Controls

    @ViewBuilder private var controls: some View {
        let currentQuery = query ?? CardQuery(script: "kanji")

        SegmentedChoice(choices: scripts, chosenValue: currentQuery.script) { script in
            change(within: scripts, from: currentQuery.script, to: script) { $0.script = script }
        }
        .fixedSize(horizontal: false, vertical: true)

        SearchField(text: $typedSearch)

        if let browse {
            if browse.script == "kanji" {
                SegmentedChoice(choices: browse.levels, chosenValue: String(browse.level)) { level in
                    change(within: browse.levels, from: String(browse.level), to: level) { $0.level = Int(level) ?? 5 }
                }
            }

            SegmentedChoice(choices: browse.filters, chosenValue: browse.filter) { filter in
                change(within: browse.filters, from: browse.filter, to: filter) { $0.filter = filter }
            }

            MutedText(browse.countText, size: 13)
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
            TileGrid(tiles: browse.tiles)
                .id(groupKey(of: browse))
                .transition(slideTransition)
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

        guard let loaded = try? await state.engine.send("browse", request, as: BrowseState.self), !Task.isCancelled else {
            return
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

private struct SearchField: View {
    @Environment(\.akarui) private var akarui
    @Binding var text: String

    var body: some View {
        HStack(spacing: 8) {
            Image(systemName: "magnifyingglass").foregroundStyle(akarui.colors.muted)
            TextField("Search: meaning, reading or character", text: $text)
                .textFieldStyle(.plain)
                .autocorrectionDisabled()
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .background(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).fill(akarui.colors.surface))
        .overlay(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
    }
}

private struct TileGrid: View {
    let tiles: [CharacterTile]

    var body: some View {
        ScrollView {
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 72), spacing: 8)], spacing: 8) {
                ForEach(tiles) { tile in
                    CharacterTileView(tile: tile)
                }
            }
            .padding(.bottom, 16)
        }
        .scrollIndicators(.hidden)
    }
}

private struct CharacterTileView: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let tile: CharacterTile

    var body: some View {
        Button {
            navigator.open(character: tile.symbol)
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
            .hoverHighlight(radius: 16)
            .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
        }
        .buttonStyle(.plain)
        .accessibilityLabel(description)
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
