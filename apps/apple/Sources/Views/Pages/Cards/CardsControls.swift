import SwiftUI

/// Filters wrap as centred groups. Compact screens use menus, with the count
/// and the last exam on their own centred line regardless of the action widths.
struct CardsControls: View {
    let pageChoices: [PageChoice]
    let cards: BrowseState?
    let isCurrent: Bool
    let slideTransition: AnyTransition
    let hasRoomForGlassChoices: Bool
    @State private var showsCollections = false

    var body: some View {
        VStack(spacing: hasRoomForGlassChoices ? 12 : 6) {
            CenteredFlowLayout(spacing: hasRoomForGlassChoices ? 16 : 8, lineSpacing: 8) {
                ForEach(pageChoices) { choice in
                    if hasRoomForGlassChoices {
                        choice.asGlassChoice
                    } else {
                        choice.asMenu
                    }
                }
                Button {
                    showsCollections = true
                } label: {
                    Label("Collections", systemImage: "books.vertical")
                        .labelStyle(.iconOnly)
                        .frame(width: 44, height: 44)
                        .glassBackground(in: Circle())
                }
                .buttonStyle(.plain)
                .accessibilityLabel("Collections")
                .accessibilityHint("Browse words, saved cards and difficult cards")
                .help("Words, saved cards and difficult cards")
                .sheet(isPresented: $showsCollections) { CollectionBrowser() }
            }
            ZStack {
                if let cards {
                    CardsCountLine(cards: cards, isCurrent: isCurrent)
                        .id("\(cards.script)|\(cards.level)|\(cards.filter)")
                        .transition(slideTransition)
                }
            }
        }
        .frame(maxWidth: .infinity)
    }
}

/// Separate whole phrases before wrapping. The divider only belongs to a single line.
private struct CardsCountLine: View {
    let cards: BrowseState
    let isCurrent: Bool

    var body: some View {
        if isCurrent, !cards.lastExamText.isEmpty {
            ViewThatFits(in: .horizontal) {
                HStack(spacing: 6) {
                    progress
                    MutedText("·", size: 13).accessibilityHidden(true)
                    lastExam
                }
                .fixedSize()
                VStack(spacing: 4) {
                    progress
                    lastExam
                }
            }
        } else {
            progress
        }
    }

    private var lastExam: some View {
        MutedText(cards.lastExamText, size: 13).monospacedDigit()
    }

    @ViewBuilder
    private var progress: some View {
        if let learned = cards.learnedCount, let total = cards.totalCount, total > 0 {
            HStack(spacing: 6) {
                LearnedCountLine(learned: learned, total: total)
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
