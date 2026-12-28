import SwiftUI

/// A deck at a glance: its name, what it is about, its kanji (outlined as on its page when learned
/// or being learned) and how many of them are learned.
struct DeckPeekCard: View {
    static let width: CGFloat = 400
    /// The narrowest iPhone leaves room for a preview about 340 points wide.
    #if os(macOS)
    static let shownWidth = width
    #else
    static let shownWidth: CGFloat = 340
    #endif

    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    let id: String
    @State private var detail: DeckDetail?

    var body: some View {
        VStack(spacing: 12) {
            if let detail {
                VStack(spacing: 4) {
                    Text(detail.name)
                        .font(.title3.weight(.semibold))
                        .foregroundStyle(akarui.colors.ink)
                        .multilineTextAlignment(.center)

                    if !detail.description.isEmpty {
                        Text(detail.description)
                            .font(.callout)
                            .foregroundStyle(akarui.colors.muted)
                            .multilineTextAlignment(.center)
                            .lineLimit(2)
                    }
                }

                if detail.script == "words" {
                    wordsAndSummary(detail)
                } else {
                    characterGrid(detail)
                    summaryLabel(detail, limit: Self.shownKanji)
                }
            } else {
                ProgressView()
                    .controlSize(.small)
                    .frame(height: 60)
            }
        }
        .padding(20)
        .frame(maxWidth: Self.shownWidth)
        .modifier(PeekSurface())
        .task(id: id) {
            detail = await state.attempt("Opening the lesson") {
                try await state.engine.send("deck", ["id": .string(id)], as: DeckDetail.self)
            }
        }
    }

    /// A held preview cannot be scrolled. Fit complete word–translation pairs
    /// in the window and disclose how many more are in the full lesson.
    private func wordsAndSummary(_ detail: DeckDetail) -> some View {
        ViewThatFits(in: .vertical) {
            ForEach([8, 6, 4, 3, 2, 1], id: \.self) { limit in
                VStack(spacing: 12) {
                    VStack(spacing: 9) {
                        ForEach(detail.words.prefix(limit), id: \.self) { word in
                            HStack(alignment: .center, spacing: 12) {
                                VStack(alignment: .leading, spacing: 2) {
                                    Text(verbatim: word.text).font(.title3)
                                    if word.reading != word.text, !word.reading.isEmpty {
                                        Text(verbatim: word.reading)
                                            .font(.caption)
                                            .foregroundStyle(akarui.colors.muted)
                                    }
                                }
                                .lineLimit(1)
                                .minimumScaleFactor(0.55)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                Text(verbatim: word.meaning)
                                    .font(.callout)
                                    .fixedSize(horizontal: false, vertical: true)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                            }
                        }
                    }
                    summaryLabel(detail, limit: limit)
                }
                .fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    private func summaryLabel(_ detail: DeckDetail, limit: Int) -> some View {
        Text(summary(of: detail, visibleLimit: limit))
            .font(.caption)
            .foregroundStyle(akarui.colors.muted)
            .monospacedDigit()
    }

    private func characterGrid(_ detail: DeckDetail) -> some View {
        CenteredFlowLayout(spacing: 6, lineSpacing: 6) {
            ForEach(detail.kanji.prefix(Self.shownKanji)) { kanji in
                JapaneseText(kanji.symbol, size: 24)
                    .lineLimit(1)
                    .minimumScaleFactor(0.7)
                    .frame(width: 40, height: 40)
                    .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(akarui.colors.page.opacity(0.6)))
                    .overlay {
                        if let outline = outline(of: kanji) {
                            RoundedRectangle(cornerRadius: 10, style: .continuous).strokeBorder(outline, lineWidth: 1.5)
                        }
                    }
            }
        }
    }

    /// A long deck of the learner's own shows its first kanji and how many more there are.
    private static let shownKanji = 24

    private func outline(of kanji: DeckKanji) -> Color? {
        switch kanji.state {
        case "learned": akarui.colors.good
        case "learning": akarui.colors.accent.opacity(0.45)
        default: nil
        }
    }

    private func summary(of detail: DeckDetail, visibleLimit: Int) -> String {
        var parts = [detail.countText ?? "\(detail.count) kanji"]

        if detail.count > visibleLimit {
            parts[0] += " (\(detail.count - visibleLimit) more)"
        }

        parts.append("\(detail.learnedCount) learned")

        if detail.learningCount > 0 {
            parts.append("\(detail.learningCount) learning")
        }

        if detail.isInStudy {
            parts.append("in My list")
        }

        return parts.joined(separator: " · ")
    }
}
