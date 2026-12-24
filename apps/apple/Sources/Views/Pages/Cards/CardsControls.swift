import SwiftUI

/// The controls above the cards: the choices of script, level and filter, and how many cards are
/// learned.
///
/// - With room (Mac, iPad): glass choices in centred rows that wrap when the window is narrow, as
///   on Decks, and the count centred under them.
/// - On iPhone: small menus in one row, the count after them. Three rows of segments left no room
///   for the cards, the phone on its side least of all.
struct CardsControls: View {
    let pageChoices: [PageChoice]
    let cards: BrowseState?
    let slideTransition: AnyTransition
    let hasRoomForGlassChoices: Bool

    var body: some View {
        if hasRoomForGlassChoices {
            VStack(alignment: .leading, spacing: 12) {
                CenteredFlowLayout(spacing: 16, lineSpacing: 12) {
                    ForEach(pageChoices) { $0.asGlassChoice }
                }
                .frame(maxWidth: .infinity)

                slidingCount
                    .frame(maxWidth: .infinity)
            }
        } else {
            ScrollView(.horizontal) {
                HStack(spacing: 8) {
                    ForEach(pageChoices) { $0.asMenu }
                    slidingCount
                        .padding(.leading, 6)
                }
                .padding(.vertical, 2)
            }
            .scrollIndicators(.hidden)
            .scrollBounceBehavior(.basedOnSize, axes: .horizontal)
        }
    }

    /// The count of another level or filter slides in with its cards; old and new overlap as they pass.
    private var slidingCount: some View {
        ZStack(alignment: hasRoomForGlassChoices ? .center : .leading) {
            if let cards {
                CardsCountLine(cards: cards)
                    .id("\(cards.script)|\(cards.level)|\(cards.filter)")
                    .transition(slideTransition)
            }
        }
    }
}

/// How many of the level's characters are learned, and how many cards are shown when a filter or
/// a search leaves some of them out.
private struct CardsCountLine: View {
    let cards: BrowseState

    var body: some View {
        if cards.learnedCount != nil, let total = cards.totalCount, total > 0 {
            HStack(spacing: 6) {
                LearnedCountLine(learned: cards.learnedCount, total: total)
                if cards.tiles.count != total {
                    MutedText("· \(cards.countText) shown", size: 13)
                }
            }
            .accessibilityElement(children: .combine)
        } else {
            MutedText(cards.countText, size: 13)
        }
    }
}
