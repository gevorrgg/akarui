import SwiftUI
import WidgetKit

/// The overlay is attached to the entire widget, not the variable-height answer.
struct CardDeckView: View {
    let entry: CardDeckEntry
    @Environment(\.widgetFamily) private var family
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        Group {
            if let card = entry.card {
                VStack(spacing: 0) {
                    heading(for: card)
                    if let symbol = card.symbol {
                        CardFace(symbol: symbol, card: card, controls: entry.controls)

                    } else {
                        message(card.message ?? "No cards in this deck.")
                    }
                }
                .padding(.vertical, 10)
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .overlay {
                    if card.count > 1 { CardArrows(controls: entry.controls) }
                }
                .privacySensitive()
                // Replace the counter and face as one unit. Reusing separate
                // animated text layers can leave the medium widget a card behind.
                .id(CardPresentation(card))
                .transition(reduceMotion ? .identity : .opacity)
            } else {
                setup.padding(12)
            }
        }
        .multilineTextAlignment(.center)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .transaction { if reduceMotion { $0.disablesAnimations = true } }
    }

    private func heading(for card: WidgetDeckDisplay) -> some View {
        HStack(spacing: 5) {
            Text(verbatim: card.name)
                .fontWeight(.medium)
                .truncationMode(.tail)
            if card.count > 0 {
                Text("\(card.index + 1)/\(card.count)")
                    .monospacedDigit()
                    .layoutPriority(1)
                    .accessibilityLabel("Card \(card.index + 1) of \(card.count)")
            }
        }
        .padding(.horizontal, family == .systemSmall ? 12 : 16)
        .font(.caption)
        .foregroundStyle(.secondary)
        .lineLimit(1)
        .minimumScaleFactor(0.75)
        .accessibilityElement(children: .combine)
    }

    private var setup: some View {
        VStack(spacing: 6) {
            Label("Card Deck", systemImage: "rectangle.stack")
                .font(.headline)
                .lineLimit(1)
                .minimumScaleFactor(0.65)
            #if os(macOS)
            message("Control-click and edit this widget to choose a deck.")
            #else
            message("Touch and hold this widget, then choose Edit Widget to select a deck.")
            #endif
        }
    }

    private func message(_ text: String) -> some View {
        Text(verbatim: text)
            .font(.footnote)
            .foregroundStyle(.secondary)
            .minimumScaleFactor(0.7)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .padding(.bottom, 5)
    }
}

/// A page may change even if the selected symbol survives a lesson edit.
private struct CardPresentation: Hashable {
    let symbol: String?
    let revealed: Bool
    let position: Int
    let total: Int

    init(_ card: WidgetDeckDisplay) {
        symbol = card.symbol
        revealed = card.revealed
        position = card.index
        total = card.count
    }
}

/// The reading and meaning are never present in the hidden face's accessibility
/// tree. The symbol is a single, unbroken label even when it contains two kana.
private struct CardFace: View {
    let symbol: String
    let card: WidgetDeckDisplay
    let controls: DeckControls?

    @Environment(\.widgetFamily) private var family

    private var spokenAnswer: String {
        guard card.revealed else { return "" }
        return [
            card.meaning,
            card.on.isEmpty && card.kun.isEmpty ? card.reading : "",
            card.on.isEmpty ? "" : "On’yomi: " + card.on.joined(separator: ", "),
            card.kun.isEmpty ? "" : "Kun’yomi: " + card.kun.joined(separator: ", ")
        ].filter { !$0.isEmpty }.joined(separator: ". ")
    }

    var body: some View {
        VStack(spacing: 1) {
            Group {
                if let controls {
                    Button(intent: TurnCardIntent(controls: controls, action: .toggle)) { face }
                        .buttonStyle(.plain)
                        .accessibilityLabel(Text(verbatim: symbol))
                        .accessibilityValue(Text(verbatim: spokenAnswer))
                        .accessibilityHint(card.revealed ? "Hide answer" : "Show answer")
                } else {
                    face
                }
            }
            .padding(.horizontal, card.count > 1 ? 44 : 10)
            if card.revealed {
                answer
                    .font(.caption)
                    .minimumScaleFactor(0.8)
                    .padding(.horizontal, 9)
                    .layoutPriority(1)
                    .accessibilityHidden(true)
            }
        }
    }

    // Keep the intent's label concrete. A GeometryReader here can route taps to the app.
    private var face: some View {
        Text(verbatim: symbol)
            .font(.custom("HiraginoSans-W3", fixedSize: 82))
            .lineLimit(1)
            .minimumScaleFactor(0.1)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .contentShape(Rectangle())
    }

    private var answer: some View {
        VStack(spacing: 1) {
            if card.on.isEmpty && card.kun.isEmpty {
                if !card.reading.isEmpty && card.reading != symbol {
                    Text(verbatim: card.reading).lineLimit(1)
                }
                if !card.meaning.isEmpty { Text(verbatim: card.meaning).lineLimit(2) }
            } else {
                if !card.meaning.isEmpty { Text(verbatim: card.meaning).lineLimit(1) }
                ViewThatFits(in: .horizontal) {
                    if family == .systemMedium {
                        readings(limit: 3)
                        readings(limit: 2)
                    }
                    readings(limit: 1)
                    VStack(spacing: 0) {
                        reading("On", variants: card.on, limit: 1)
                        reading("Kun", variants: card.kun, limit: 1)
                    }
                }
            }
        }
    }

    private func readings(limit: Int) -> some View {
        HStack(spacing: 8) {
            reading("On", variants: card.on, limit: limit)
            reading("Kun", variants: card.kun, limit: limit)
        }
        .fixedSize(horizontal: true, vertical: false)
    }

    @ViewBuilder
    private func reading(_ label: String, variants: [String], limit: Int) -> some View {
        if !variants.isEmpty {
            HStack(spacing: 3) {
                Text(verbatim: label).foregroundStyle(.secondary).fontWeight(.medium)
                Text(verbatim: variants.prefix(limit).joined(separator: "、"))
            }
            .lineLimit(1)
        }
    }
}

/// A small glyph in a full-sized target on each edge. Neither changes height on reveal.
private struct CardArrows: View {
    let controls: DeckControls?

    var body: some View {
        HStack(spacing: 0) {
            arrow("chevron.left", title: "Previous card", action: .previous)
            Spacer(minLength: 0)
            arrow("chevron.right", title: "Next card", action: .next)
        }
    }

    @ViewBuilder
    private func arrow(_ icon: String, title: LocalizedStringKey, action: WidgetDeckAction) -> some View {
        let label = Image(systemName: icon)
            .font(.system(size: 13, weight: .medium))
            .foregroundStyle(.secondary)
            .frame(width: 44, height: 44)
            .contentShape(Rectangle())
        if let controls {
            Button(intent: TurnCardIntent(controls: controls, action: action)) { label }
                .buttonStyle(.plain)
                .accessibilityLabel(title)
        } else {
            label
        }
    }
}
