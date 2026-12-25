import SwiftUI

/// A deck in the library: its first kanji, its name and size, whether it is in the study list, and
/// how much of it is learned. A click opens the deck as a link would; holding it down peeks at it.
struct DeckRow: View {
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    let deck: DeckSummary
    /// Search results come from every level, so they name the deck's level.
    var showsLevel = false
    let open: (String) -> Void

    private var isStarted: Bool { deck.learnedCount > 0 || deck.learningCount > 0 }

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
                    InStudyListMark()
                }
                if isStarted {
                    learnedFraction
                }
                DisclosureChevron()
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(PeekButtonStyle(deck: deck.id))
        .accessibilityAddTraits(.isLink)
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
        var parts = [deck.count == 1 ? "1 kanji" : "\(deck.count) kanji"]
        if showsLevel {
            parts.insert(deck.levelName, at: 0)
        }
        if deck.isNext {
            parts.insert("Up next", at: 0)
        }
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
