import SwiftUI

/// The cards in one scroll view for every level and filter: a new one replaces only the cards
/// inside it, so the controls above and the haze under them stay as they are.
struct CharacterTileGrid: View {
    let tiles: [CharacterTile]
    let kanaRows: [KanaCardRow]?
    let emptyText: String
    /// The level and filter the cards belong to; a new one slides in and starts from the top.
    let groupKey: String
    let transition: AnyTransition
    let chosenSymbol: String?
    let open: (String) -> Void
    let viewport: PageViewport
    private let sideMargin: CGFloat = 16

    var body: some View {
        GeometryReader { space in
            ScrollView {
                Group {
                    if tiles.isEmpty {
                        CenteredMessage(text: emptyText.isEmpty ? "No matching cards." : emptyText)
                    } else if let kanaRows {
                        KanaCardChart(rows: kanaRows, tiles: tiles, width: space.size.width - 2 * sideMargin,
                                      chosenSymbol: chosenSymbol, open: open)
                    } else {
                        kanjiGrid(width: space.size.width - 2 * sideMargin)
                    }
                }
                .padding(.bottom, 16)
                .id(groupKey)
                .transition(transition)
            }
            .accessibilityIdentifier("cards.grid")
            .contentMargins(.horizontal, sideMargin, for: .scrollContent)
            .pageViewport(viewport)
            .scrollIndicators(.hidden)
            .scrollDismissesKeyboard(.immediately)
            .onChange(of: groupKey) {
                viewport.reset()
            }
        }
    }

    /// Fixed columns leave the spare width in the margins, not between the cards.
    private func kanjiGrid(width: CGFloat) -> some View {
        let gap = CharacterTile.gap
        let count = max(1, Int((width + gap) / (CharacterTile.size + gap)))
        let column = GridItem(.fixed(CharacterTile.size), spacing: gap)
        return LazyVGrid(columns: Array(repeating: column, count: count), spacing: gap) {
            ForEach(tiles) { tile in
                CharacterTileButton(tile: tile, isChosen: tile.symbol == chosenSymbol, open: open)
            }
        }
    }
}

/// Each row centres independently, with its name aligned to the first visible card.
private struct KanaCardChart: View {
    let rows: [KanaCardRow]
    let tiles: [CharacterTile]
    let width: CGFloat
    let chosenSymbol: String?
    let open: (String) -> Void

    private let gap = CharacterTile.gap
    private let columns: CGFloat = 5

    var body: some View {
        let bySymbol = Dictionary(uniqueKeysWithValues: tiles.map { ($0.symbol, $0) })
        let spaceForTiles = width - gap * (columns - 1)
        let tileWidth = max(1, min(CharacterTile.size, floor(spaceForTiles / columns)))
        let chartWidth = columns * tileWidth + gap * (columns - 1)

        LazyVStack(spacing: 16) {
            ForEach(rows.indices, id: \.self) { index in
                let row = rows[index]
                if index == 0 || rows[index - 1].groupName != row.groupName {
                    HStack(spacing: 12) {
                        Heading(row.groupName).accessibilityAddTraits(.isHeader)
                        Rectangle().fill(.separator).frame(height: 1)
                    }
                    .padding(.top, index == 0 ? 4 : 12)
                }
                VStack(alignment: .leading, spacing: 5) {
                    MutedText(row.name, size: 13)
                    HStack(spacing: gap) {
                        ForEach(row.symbols, id: \.self) { symbol in
                            if let tile = bySymbol[symbol] {
                                CharacterTileButton(tile: tile, isChosen: symbol == chosenSymbol, open: open, size: tileWidth)
                            }
                        }
                    }
                }
                .frame(maxWidth: .infinity)
            }
        }
        .frame(width: chartWidth)
        .frame(maxWidth: .infinity)
    }
}

private extension CharacterTile {
    static let size: CGFloat = 72
    static let gap: CGFloat = 8
}

/// One card: the character, faded until it is studied, and a line under it that grows as it
/// becomes familiar. Clicking opens it; holding it down peeks at it.
private struct CharacterTileButton: View {
    @Environment(\.akarui) private var akarui
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    let tile: CharacterTile
    let isChosen: Bool
    let open: (String) -> Void
    var size = CharacterTile.size

    #if os(iOS)
    private let cornerRadius: CGFloat = 18
    private let unstudiedOpacity = 0.68
    #else
    private let cornerRadius: CGFloat = 16
    private let unstudiedOpacity = 0.55
    #endif

    var body: some View {
        Button {
            // Holding the card down showed it: letting go opens nothing.
            let wasPeekedAt = !(peek?.shouldOpen(tile.symbol) ?? true)
            if !wasPeekedAt {
                open(tile.symbol)
            }
        } label: {
            ZStack(alignment: .bottomLeading) {
                JapaneseText(tile.symbol, size: min(32, size * 0.45))
                    .lineLimit(1)
                    .minimumScaleFactor(0.7)
                    .opacity(tile.isIntroduced ? 1 : unstudiedOpacity)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)

                if tile.isIntroduced {
                    FamiliarityLine(strength: tile.strength, tileSize: size)
                }
            }
            .frame(width: size, height: size)
            .background(RoundedRectangle(cornerRadius: cornerRadius, style: .continuous).fill(akarui.colors.surface))
            .hoverHighlight(radius: cornerRadius, isChosen: isChosen)
            #if os(iOS)
            .overlay { if isChosen { border } }
            #else
            .overlay(border)
            #endif
            .iPadPointerHighlight(radius: cornerRadius)
        }
        .buttonStyle(PeekButtonStyle(symbol: tile.symbol))
        .accessibilityLabel(spokenDescription)
        .accessibilityAddTraits(isChosen ? .isSelected : [])
    }

    /// A thin edge, or a thicker one in the accent colour on the chosen card.
    private var border: some View {
        RoundedRectangle(cornerRadius: cornerRadius, style: .continuous)
            .strokeBorder(isChosen ? akarui.colors.accent : akarui.colors.ghost, lineWidth: isChosen ? 2 : 1)
    }

    private var spokenDescription: String {
        if tile.isIntroduced {
            return "\(tile.symbol), \(Int(tile.strength * 100))% strong"
        }
        return "\(tile.symbol), not studied yet"
    }
}

/// A short green line at the bottom of a card that grows to the card's width as the character
/// becomes familiar.
private struct FamiliarityLine: View {
    @Environment(\.akarui) private var akarui
    /// From 0 to 1.
    let strength: Double
    let tileSize: CGFloat

    var body: some View {
        let shownStrength = min(1, max(0.08, strength))
        #if os(iOS)
        Capsule()
            .fill(akarui.colors.ghost.opacity(0.6))
            .frame(width: tileSize * 0.6, height: 3)
            .overlay(alignment: .leading) {
                Capsule().fill(akarui.colors.good)
                    .frame(width: tileSize * 0.6 * shownStrength)
            }
            .frame(width: tileSize)
            .padding(.bottom, tileSize / 9)
        #else
        Capsule()
            .fill(akarui.colors.good)
            .frame(width: tileSize * 2 / 3 * shownStrength, height: 4)
            .padding(.leading, tileSize / 6)
            .padding(.bottom, tileSize / 9)
        #endif
    }
}
