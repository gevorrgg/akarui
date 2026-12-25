import SwiftUI

/// The kanji of a deck in rows that wrap with the window, the last row centred under the others.
/// A deck holds at most a couple of dozen kanji, so every one is laid out at once. The arrow keys
/// move along them, and Return or Space opens the kanji, as clicking does.
///
/// The focus ring shows only while the keyboard is used, as with the system's own controls: a click
/// also gives the grid focus, but a ring that stays behind on the clicked kanji only gets in the way.
struct DeckKanjiGrid: View {
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    let kanji: [DeckKanji]
    let open: (String) -> Void
    /// Takes a kanji out of the deck; nil for the app's own decks, which cannot change.
    let remove: ((String) -> Void)?
    @State private var focusedIndex = 0
    @FocusState private var isFocused: Bool
    @State private var isUsingKeyboard = false

    var body: some View {
        CenteredFlowLayout(spacing: 6, lineSpacing: 10) {
            ForEach(Array(kanji.enumerated()), id: \.element.id) { index, oneKanji in
                DeckKanjiButton(kanji: oneKanji, isFocused: showsFocusRing && index == focusedIndex) {
                    focusedIndex = index
                    isUsingKeyboard = false
                    if peek?.shouldOpen(oneKanji.symbol) ?? true {
                        open(oneKanji.symbol)
                    }
                }
                #if os(macOS)
                // On iPhone and iPad holding a kanji shows its card; a kanji is taken out with Edit.
                .contextMenu { contextMenu(for: oneKanji) }
                #endif
            }
        }
        .frame(maxWidth: .infinity)
        .focusable()
        .focused($isFocused)
        .focusEffectDisabled()
        .onChange(of: isFocused) { _, isFocused in
            isUsingKeyboard = isFocused && KeyboardFocus.isKeyPressBeingHandled
        }
        .onKeyPress(.leftArrow) { moveFocus(by: -1) }
        .onKeyPress(.rightArrow) { moveFocus(by: 1) }
        .onKeyPress(.return) { openFocusedKanji() }
        .onKeyPress(.space) { openFocusedKanji() }
        .accessibilityElement(children: .contain)
        .accessibilityLabel("Kanji of the lesson")
    }

    @ViewBuilder
    private func contextMenu(for oneKanji: DeckKanji) -> some View {
        Button("Open \(oneKanji.symbol)") { open(oneKanji.symbol) }
        if let remove {
            Button("Remove from Lesson", role: .destructive) { remove(oneKanji.symbol) }
        }
    }

    private var showsFocusRing: Bool {
        isFocused && isUsingKeyboard
    }

    private func moveFocus(by offset: Int) -> KeyPress.Result {
        isUsingKeyboard = true
        focusedIndex = min(max(0, focusedIndex + offset), kanji.count - 1)
        return .handled
    }

    private func openFocusedKanji() -> KeyPress.Result {
        guard kanji.indices.contains(focusedIndex) else {
            return .ignored
        }
        isUsingKeyboard = true
        open(kanji[focusedIndex].symbol)
        return .handled
    }
}

/// Tells focus that arrives by the keyboard (Tab) from focus that arrives by a click or a tap.
private enum KeyboardFocus {
    /// True while the app handles a key press, such as the Tab that moved the focus here.
    /// SwiftUI does not say why focus moved, so the Mac asks AppKit for the event being handled.
    /// On iPhone and iPad focus never arrives by the keyboard in this grid without an arrow key.
    static var isKeyPressBeingHandled: Bool {
        #if os(macOS)
        NSApp.currentEvent?.type == .keyDown
        #else
        false
        #endif
    }
}

/// One kanji, without a box: the character, its meaning and its kun reading (or its on reading when
/// it has none). A thin outline appears once it is being learned, green when learned.
private struct DeckKanjiButton: View {
    @Environment(\.akarui) private var akarui
    let kanji: DeckKanji
    let isFocused: Bool
    let open: () -> Void
    @State private var isHovered = false

    private let cornerRadius: CGFloat = 12

    var body: some View {
        Button(action: open) {
            VStack(spacing: 3) {
                JapaneseText(kanji.symbol, size: 40)
                    .frame(height: 50)

                Text(kanji.meaning)
                    .font(.caption.weight(.medium))
                    .foregroundStyle(akarui.colors.ink)
                    .lineLimit(1)
                    .minimumScaleFactor(0.75)

                JapaneseText(shownReading, size: 11, color: akarui.colors.muted)
                    .lineLimit(1)
                    .minimumScaleFactor(0.7)

                MasteryStars(starCount: kanji.starCount, mostStars: kanji.mostStars, size: 8)
            }
            .padding(.vertical, 8)
            .padding(.horizontal, 4)
            .frame(width: 92)
            .background(hoverBackground)
            .overlay { knowledgeOutline }
            .overlay { keyboardFocusRing }
            .contentShape(RoundedRectangle(cornerRadius: cornerRadius, style: .continuous))
            .onHover { isHovered = $0 }
        }
        .buttonStyle(PeekButtonStyle(symbol: kanji.symbol))
        .help(kanji.meaning)
        .accessibilityLabel(spokenDescription)
    }

    private var hoverBackground: some View {
        RoundedRectangle(cornerRadius: cornerRadius, style: .continuous)
            .fill(Color.primary.opacity(isHovered ? 0.06 : 0))
    }

    @ViewBuilder
    private var knowledgeOutline: some View {
        if let outlineColor {
            RoundedRectangle(cornerRadius: cornerRadius, style: .continuous)
                .strokeBorder(outlineColor, lineWidth: 1.5)
        }
    }

    @ViewBuilder
    private var keyboardFocusRing: some View {
        if isFocused {
            RoundedRectangle(cornerRadius: cornerRadius + 2, style: .continuous)
                .strokeBorder(Color.accentColor.opacity(0.6), lineWidth: 3)
                .padding(-3)
        }
    }

    private var hasKunReading: Bool { !kanji.kunReading.isEmpty }

    private var shownReading: String {
        hasKunReading ? kanji.kunReading : kanji.onReading
    }

    private var outlineColor: Color? {
        switch kanji.state {
        case "learned": akarui.colors.good
        case "learning": akarui.colors.accent.opacity(0.45)
        default: nil
        }
    }

    private var spokenDescription: String {
        let knowledge = switch kanji.state {
        case "learned": "learned"
        case "learning": "learning"
        default: "not started"
        }
        let readingKind = hasKunReading ? "kun reading" : "on reading"
        let stars = MasteryStars.spokenStars(kanji.starCount, of: kanji.mostStars)
        return "\(kanji.symbol), \(kanji.meaning), \(readingKind) \(shownReading), \(knowledge), \(stars)"
    }
}
