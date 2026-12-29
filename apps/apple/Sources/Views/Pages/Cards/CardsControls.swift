import SwiftUI

/// Filters wrap as centred groups. Only oversized groups need menus, with the count
/// and the last exam on their own centred line regardless of the action widths.
struct CardsControls: View {
    let pageChoices: [PageChoice]
    @Binding var savedOnly: Bool
    let cards: BrowseState?
    let isCurrent: Bool
    let slideTransition: AnyTransition
    let hasRoomForGlassChoices: Bool
    @Environment(\.dynamicTypeSize) private var textSize

    var body: some View {
        VStack(spacing: hasRoomForGlassChoices ? 12 : 6) {
            CenteredFlowLayout(spacing: hasRoomForGlassChoices ? 16 : 8, lineSpacing: 8) {
                ForEach(pageChoices) { choice in
                    #if os(iOS)
                    ViewThatFits(in: .horizontal) {
                        filterGroup(choice, expanded: true)
                        filterGroup(choice, expanded: false)
                    }
                    #else
                    filterGroup(choice, expanded: hasRoomForGlassChoices && textSize <= .large)
                    #endif
                }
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
        .dynamicTypeSize(...DynamicTypeSize.accessibility1)
    }

    /// Measure Saved alongside the choices so its shape always matches the visible control.
    private func filterGroup(_ choice: PageChoice, expanded: Bool) -> some View {
        HStack(spacing: 8) {
            if expanded {
                choice.asGlassChoice
            } else {
                choice.asMenu
            }
            if choice.id == "Show" {
                SavedFilter(active: $savedOnly, expanded: expanded)
            }
        }
    }
}

/// A filter, not a navigation button. Match the adjoining control's actual material
/// and visible height; the transparent tap target on touch screens is larger.
private struct SavedFilter: View {
    @Environment(\.akarui) private var akarui
    @Binding var active: Bool
    let expanded: Bool
    private var size = GlassChoiceSize()

    private var height: CGFloat {
        expanded ? size.capsule : size.menu
    }

    var body: some View {
        Button {
            active.toggle()
        } label: {
            let books = Image(systemName: "books.vertical").font(.callout.weight(.medium))
            if TabletFilterFace.isPreferred {
                books.modifier(TabletFilterFace(active: active, iconOnly: true))
            } else {
                books
                    .foregroundStyle(active ? akarui.colors.accent : akarui.colors.ink.opacity(0.85))
                    .frame(width: height, height: height)
                    .background {
                        if active { Circle().fill(akarui.colors.accentSoft).padding(GlassChoiceSize.inset) }
                    }
                    .glassBackground(in: Circle())
                    .hoverHighlight(radius: height / 2)
                    #if os(iOS)
                    .frame(minWidth: 44, minHeight: 44)
                    #endif
                    .contentShape(Rectangle())
            }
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
