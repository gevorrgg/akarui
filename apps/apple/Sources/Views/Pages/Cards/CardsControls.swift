import SwiftUI

/// Filters wrap as centred groups. The count and the last exam keep their own
/// centred line regardless of the action widths.
struct CardsControls<SearchAction: View>: View {
    let pageChoices: [PageChoice]
    @Binding var savedOnly: Bool
    let cards: BrowseState?
    let isCurrent: Bool
    let slideTransition: AnyTransition
    let hasRoomForGlassChoices: Bool
    @ViewBuilder let searchAction: () -> SearchAction

    var body: some View {
        VStack(spacing: countSpacing) {
            CenteredFlowLayout(spacing: hasRoomForGlassChoices ? 16 : 8, lineSpacing: 8) {
                ForEach(pageChoices) { choice in
                    LibraryFilter(choice: choice) { expanded in
                        if choice.id == "Show" {
                            SavedFilter(active: $savedOnly, expanded: expanded)
                        }
                    }
                }
                searchAction()
            }
            .mobileGlassGroup()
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

    private var countSpacing: CGFloat {
        #if os(iOS)
        6
        #else
        12
        #endif
    }
}

/// A filter, not a navigation button. Match the adjoining control's actual material
/// and visible height; the transparent tap target on touch screens is larger.
private struct SavedFilter: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.controlSize) private var controlSize
    @Binding var active: Bool
    let expanded: Bool
    private var size = GlassChoiceSize()

    private var height: CGFloat {
        if expanded { return size.capsule }
        return controlSize == .small ? size.compactMenu : size.menu
    }

    var body: some View {
        Button {
            active.toggle()
        } label: {
            let books = Image(systemName: "books.vertical")
                .font((controlSize == .small ? Font.footnote : .callout).weight(.medium))
            books
                .foregroundStyle(active ? akarui.colors.filterSelectionText : akarui.colors.ink.opacity(0.85))
                .frame(width: height, height: height)
                .background {
                    if active { Circle().fill(akarui.colors.filterSelectionFill).padding(GlassChoiceSize.inset) }
                }
                .mobileGlass(in: Circle()) {
                    $0.glassBackground(in: Circle()).hoverHighlight(radius: height / 2)
                }
                #if os(iOS)
                .frame(minWidth: 44, minHeight: 44)
                #endif
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel("Show Saved")
        .accessibilityValue(active ? "On" : "Off")
        .accessibilityAddTraits(active ? .isSelected : [])
        .help("Show Saved")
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
                if cards.resultCount != total {
                    MutedText("· \(cards.countText) shown", size: 13)
                }
            }
            .accessibilityElement(children: .combine)
        } else {
            MutedText(cards.countText, size: 13)
        }
    }
}
