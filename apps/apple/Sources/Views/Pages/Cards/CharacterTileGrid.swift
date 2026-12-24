import SwiftUI

/// The cards in one scroll view for every level and filter: a new one replaces only the cards
/// inside it, so the controls above and the haze under them stay as they are.
struct CharacterTileGrid: View {
    let tiles: [CharacterTile]
    /// The level and filter the cards belong to; a new one slides in and starts from the top.
    let groupKey: String
    let transition: AnyTransition
    let chosenSymbol: String?
    let open: (String) -> Void
    @State private var scrollPosition = ScrollPosition(edge: .top)

    var body: some View {
        ScrollView {
            LazyVGrid(columns: [GridItem(.adaptive(minimum: CharacterTile.size), spacing: 8)], spacing: 8) {
                ForEach(tiles) { tile in
                    CharacterTileButton(tile: tile, isChosen: tile.symbol == chosenSymbol, open: open)
                }
            }
            .padding(.bottom, 16)
            .id(groupKey)
            .transition(transition)
        }
        .scrollPosition($scrollPosition)
        .scrollIndicators(.hidden)
        .scrollDismissesKeyboard(.immediately)
        .onChange(of: groupKey) {
            scrollPosition.scrollTo(edge: .top)
        }
    }
}

private extension CharacterTile {
    /// The width and height of a card on the page.
    static let size: CGFloat = 72
}

/// One card: the character, faded until it is studied, and a line under it that grows as it
/// becomes familiar. Clicking opens it; holding it down peeks at it.
private struct CharacterTileButton: View {
    @Environment(\.akarui) private var akarui
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    let tile: CharacterTile
    let isChosen: Bool
    let open: (String) -> Void

    private let cornerRadius: CGFloat = 16

    var body: some View {
        Button {
            // Holding the card down showed it: letting go opens nothing.
            let wasPeekedAt = !(peek?.shouldOpen(tile.symbol) ?? true)
            if !wasPeekedAt {
                open(tile.symbol)
            }
        } label: {
            ZStack(alignment: .bottomLeading) {
                JapaneseText(tile.symbol, size: 32)
                    .opacity(tile.isIntroduced ? 1 : 0.55)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)

                if tile.isIntroduced {
                    FamiliarityLine(strength: tile.strength)
                }
            }
            .frame(width: CharacterTile.size, height: CharacterTile.size)
            .background(RoundedRectangle(cornerRadius: cornerRadius, style: .continuous).fill(akarui.colors.surface))
            .hoverHighlight(radius: cornerRadius, isChosen: isChosen)
            .overlay(border)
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

    var body: some View {
        let shownStrength = min(1, max(0.08, strength))
        Capsule()
            .fill(akarui.colors.good)
            .frame(width: 48 * shownStrength, height: 4)
            .padding(.leading, 12)
            .padding(.bottom, 8)
    }
}
