import SwiftUI
import WidgetKit

/// Both families use the same column: a heading, one tappable character and
/// two page controls. The medium family gets room for longer names and answers.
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
                        if card.count > 1 { CardArrows(controls: entry.controls) }
                    } else {
                        message(card.message ?? "No cards in this deck.")
                    }
                }
                .privacySensitive()
                // Replace the counter and face as one unit. Reusing separate
                // animated text layers can leave the medium widget a card behind.
                .id(CardPresentation(card))
                .transition(reduceMotion ? .identity : .opacity)
            } else {
                setup
            }
        }
        .multilineTextAlignment(.center)
        .padding(.horizontal, family == .systemSmall ? 11 : 16)
        .padding(.top, 11)
        .padding(.bottom, 4)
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

    private var answer: String {
        [card.reading, card.meaning].filter { !$0.isEmpty }.joined(separator: " · ")
    }

    var body: some View {
        if let controls {
            Button(intent: TurnCardIntent(controls: controls, action: .toggle)) {
                face
            }
            .buttonStyle(.plain)
            .accessibilityLabel(Text(verbatim: symbol))
            .accessibilityValue(Text(verbatim: card.revealed ? answer : ""))
            .accessibilityHint(card.revealed ? "Hide answer" : "Show answer")
        } else {
            face
        }
    }

    /// Keep a concrete label in the archived button. With a GeometryReader as
    /// its root, SpringBoard can route taps to the app despite a correct AX frame.
    private var face: some View {
        VStack(spacing: 0) {
            Text(verbatim: symbol)
                .font(.custom("HiraginoSans-W3", fixedSize: 82))
                .lineLimit(1)
                .minimumScaleFactor(0.22)
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            if card.revealed && !answer.isEmpty {
                Text(verbatim: answer)
                    .font(.footnote)
                    .lineLimit(2)
                    .minimumScaleFactor(0.65)
                    .layoutPriority(1)
                    .padding(.bottom, 2)
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .contentShape(Rectangle())
    }
}

/// Generous hit targets with small, system-tint chevrons. A one-card deck
/// has no navigation row, leaving more space for the answer.
private struct CardArrows: View {
    let controls: DeckControls?

    var body: some View {
        HStack(spacing: 10) {
            arrow("chevron.left", title: "Previous card", action: .previous)
            arrow("chevron.right", title: "Next card", action: .next)
        }
        .frame(maxWidth: 180)
    }

    @ViewBuilder
    private func arrow(_ icon: String, title: LocalizedStringKey, action: WidgetDeckAction) -> some View {
        let label = Image(systemName: icon)
            .font(.body.weight(.semibold))
            .foregroundStyle(.tint)
            .widgetAccentable()
            .frame(maxWidth: .infinity)
            .frame(height: 29)
            .background(.tint.opacity(0.10), in: Capsule())
            .frame(height: 40)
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
