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

    private var captionLines: Int? {
        guard deck.script == "words", !textSize.isAccessibilitySize else { return nil }
        #if os(macOS)
        return 1
        #else
        return 2
        #endif
    }

    private var isStarted: Bool { deck.learnedCount > 0 || deck.learningCount > 0 }

    // Leave room for the lesson name between the Japanese preview and count on phones.
    #if os(iOS)
    private let columnSpacing: CGFloat = 8
    private let previewWidth: CGFloat = 64
    #else
    private let columnSpacing: CGFloat = 12
    private let previewWidth: CGFloat = 72
    #endif

    var body: some View {
        Button {
            if peek?.shouldOpen(.deck(deck.detailId)) ?? true {
                open(deck.detailId)
            }
        } label: {
            rowContent
                .padding(insets)
                .contentShape(Rectangle())
        }
        .buttonStyle(PeekButtonStyle(deck: deck.detailId))
        .accessibilityAddTraits(.isLink)
        .accessibilityValue(deck.isCurrent ? "Current lesson" : deck.state == "review" ? "\(deck.dueCount) due" : deck.state)
        .accessibilityIdentifier("lesson." + deck.id)
    }

    /// The preview column is common to mixed chapters. Large type and unusually long
    /// dictionary spellings get the whole first line rather than splitting a word.
    @ViewBuilder
    private var rowContent: some View {
        if textSize.isAccessibilitySize || (deck.script == "words" && deck.preview.count > 6) {
            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 10) {
                    status
                    preview
                    Spacer(minLength: 0)
                    progress
                }
                lessonLabel
            }
            .multilineTextAlignment(.leading)
        } else {
            HStack(spacing: columnSpacing) {
                status
                preview.frame(width: previewWidth, alignment: .leading)
                lessonLabel
                    .frame(maxWidth: .infinity, alignment: .leading)
                progress
            }
        }
    }

    private var lessonLabel: some View {
        #if os(iOS)
        let label = RowLabel(title: deck.name, detail: detail, detailLineLimit: captionLines, spacing: 4)
            .font(.callout.weight(.semibold))
        #else
        let label = RowLabel(title: deck.name, detail: detail, detailLineLimit: captionLines)
        #endif
        return label
            .multilineTextAlignment(.leading)
            .fixedSize(horizontal: false, vertical: true)
    }

    private var status: some View {
        Image(systemName: statusIcon)
            .foregroundStyle(deck.state == "new" && !deck.isCurrent ? Color.secondary : Color.accentColor)
            .frame(width: 16)
            .accessibilityHidden(true)
    }

    private var preview: some View {
        JapaneseText(deck.script == "kanji" ? String(deck.preview.prefix(3)) : deck.preview, size: 20)
            .lineLimit(1)
            .minimumScaleFactor(deck.script == "words" ? 0.5 : 0.65)
            .accessibilityHidden(deck.script != "words")
    }

    @ViewBuilder
    private var progress: some View {
        if deck.script == "kanji" && deck.isInStudy {
            InStudyListMark()
        }
        VStack(alignment: .trailing, spacing: 4) {
            learnedFraction
            if isStarted && deck.count > 0 {
                // The fraction already announces this value. A second accessible
                // indicator would change the entire row's role from link to progress.
                ProgressView(value: Double(deck.learnedCount) / Double(deck.count))
                    .frame(width: 52)
                    .accessibilityHidden(true)
            }
        }
        DisclosureChevron()
    }

    private var statusIcon: String {
        if deck.isCurrent { return "play.circle.fill" }
        if deck.isMarkedKnown && deck.dueCount == 0 { return "checkmark.circle" }
        return switch deck.state {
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
            .font(.studyProgress)
            .fixedSize()
            .foregroundStyle(.secondary)
            .help("\(deck.learnedCount) of \(deck.count) learned")
            .accessibilityLabel("\(deck.learnedCount) of \(deck.count) learned")
    }

    /// Whether it comes next, the level (in search results), the size, and why the deck was found or what it is about.
    private var detail: String {
        var parts = [deck.countText ?? "\(deck.count) kanji"]
        if deck.isMarkedKnown { parts.insert("Marked as known", at: 0) }
        else if deck.state == "complete" { parts.insert("Completed", at: 0) }
        if showsLevel {
            parts.insert(deck.levelName, at: 0)
        }
        if deck.isCurrent {
            parts.insert("Current", at: 0)
        } else if deck.isNext {
            parts.insert("Up next", at: 0)
        }
        if deck.dueCount > 0 { parts.insert("\(deck.dueCount) due", at: 0) }
        if deck.script == "words", !deck.description.isEmpty {
            parts.append(deck.description)
        } else if !deck.matches.isEmpty {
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
