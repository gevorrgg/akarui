import SwiftUI

/// A deck in the library: its first symbols, its name and size, whether it is in the study list, and
/// how much of it is learned. A click opens the deck as a link would; holding it down peeks at it.
struct DeckRow: View {
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    @Environment(\.dynamicTypeSize) private var textSize: DynamicTypeSize
    let deck: DeckSummary
    /// Search results come from every level, so they name the deck's level.
    var showsLevel = false
    /// Outside a native form the whole padded row must still be clickable.
    var insets = EdgeInsets()
    let open: (String) -> Void

    private var isStarted: Bool { deck.learnedCount > 0 || deck.learningCount > 0 }

    var body: some View {
        Button {
            if peek?.shouldOpen(.deck(deck.id)) ?? true {
                open(deck.id)
            }
        } label: {
            rowContent
                .padding(insets)
                .contentShape(Rectangle())
        }
        .buttonStyle(PeekButtonStyle(deck: deck.id))
        .accessibilityAddTraits(.isLink)
        .accessibilityValue(deck.state == "review" ? "\(deck.dueCount) due" : deck.state)
    }

    /// Enlarged text needs the whole row for the lesson name and description,
    /// rather than a narrow strip between the preview and the progress count.
    @ViewBuilder
    private var rowContent: some View {
        if textSize.isAccessibilitySize {
            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 10) {
                    status
                    preview.frame(maxWidth: .infinity, alignment: .leading)
                    progress
                }
                RowLabel(title: deck.name, detail: detail)
                    .fixedSize(horizontal: false, vertical: true)
            }
        } else {
            HStack(spacing: 12) {
                status
                preview.frame(width: 72, alignment: .leading)
                RowLabel(title: deck.name, detail: detail)
                    .frame(maxWidth: .infinity, alignment: .leading)
                progress
            }
        }
    }

    private var status: some View {
        Image(systemName: statusIcon)
            .foregroundStyle(deck.state == "new" ? Color.secondary : Color.accentColor)
            .accessibilityHidden(true)
    }

    private var preview: some View {
        JapaneseText(deck.isKana ? deck.preview : String(deck.preview.prefix(3)), size: 20)
            .lineLimit(1)
            .minimumScaleFactor(0.65)
            .accessibilityHidden(true)
    }

    @ViewBuilder
    private var progress: some View {
        if deck.isInStudy {
            InStudyListMark()
        }
        VStack(alignment: .trailing, spacing: 4) {
            learnedFraction
            if isStarted && deck.count > 0 {
                ProgressView(value: Double(deck.learnedCount) / Double(deck.count)).frame(width: 52)
            }
        }
        DisclosureChevron()
    }

    private var statusIcon: String {
        switch deck.state {
        case "review": "clock.arrow.circlepath"
        case "complete": "checkmark.circle.fill"
        case "next": "arrow.right.circle.fill"
        case "learning": "circle.lefthalf.filled"
        default: "circle"
        }
    }

    /// "12/20": learned of all.
    private var learnedFraction: some View {
        Text("\(deck.learnedCount)/\(deck.count)")
            .monospacedDigit()
            .foregroundStyle(.secondary)
            .help("\(deck.learnedCount) of \(deck.count) learned")
            .accessibilityLabel("\(deck.learnedCount) of \(deck.count) learned")
    }

    /// Whether it comes next, the level (in search results), the size, and why the deck was found or what it is about.
    private var detail: String {
        var parts = [deck.countText ?? "\(deck.count) kanji"]
        if showsLevel {
            parts.insert(deck.levelName, at: 0)
        }
        if deck.isNext {
            parts.insert("Up next", at: 0)
        }
        if deck.dueCount > 0 { parts.insert("\(deck.dueCount) due", at: 0) }
        if !deck.matches.isEmpty {
            parts.append(deck.matches)
        } else if !deck.description.isEmpty {
            parts.append(deck.description)
        }
        return parts.joined(separator: " · ")
    }
}

/// A green tick: the deck is in the learner's study list.
private struct InStudyListMark: View {
    var body: some View {
        Image(systemName: "checkmark.circle.fill")
            .foregroundStyle(.green)
            .help("In your study list")
            .accessibilityLabel("In your study list")
    }
}

/// The small arrow at the end of a row that opens a page of its own.
struct DisclosureChevron: View {
    var body: some View {
        Image(systemName: "chevron.right")
            .font(.system(size: 12, weight: .semibold))
            .foregroundStyle(.tertiary)
            .accessibilityHidden(true)
    }
}
