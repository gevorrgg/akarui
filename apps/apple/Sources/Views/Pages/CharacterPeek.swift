import SwiftUI

/// What a held tile or row shows: a character, or a deck.
enum PeekItem: Hashable {
    case character(String)
    case deck(String)
}

/// A short look at a character (or a deck) while its tile is held down: the card grows out of the
/// tile, and folds back into it when the mouse button is let go. A click without holding opens it as
/// usual; holding never opens it.
@MainActor @Observable
final class CharacterPeek {
    nonisolated static let space = "character-peek"
    /// How long a tile is held before the card comes out.
    static let holdTime: Duration = .milliseconds(200)

    private(set) var item: PeekItem?
    private(set) var sourceFrame: CGRect = .zero
    private(set) var isClosing = false
    /// The tile whose hold showed the card: its click, which follows the release, opens nothing.
    private var peekedItem: PeekItem?
    private var holding: Task<Void, Never>?

    func pressChanged(_ isPressed: Bool, item: PeekItem, frame: CGRect) {
        holding?.cancel()

        guard isPressed else {
            close()
            return
        }

        peekedItem = nil
        holding = Task { [weak self] in
            try? await Task.sleep(for: CharacterPeek.holdTime)

            guard !Task.isCancelled, let self else {
                return
            }

            peekedItem = item
            sourceFrame = frame
            isClosing = false
            self.item = item
        }
    }

    /// Whether the click on this tile opens it: not when holding it showed the card.
    func shouldOpen(_ symbol: String) -> Bool {
        shouldOpen(.character(symbol))
    }

    func shouldOpen(_ item: PeekItem) -> Bool {
        guard peekedItem == item else {
            return true
        }

        peekedItem = nil
        return false
    }

    #if DEBUG
    /// For checking the card's look: `-AkaruiPeekDeck <id>` holds that deck open from the start.
    func showForChecking(_ item: PeekItem) {
        sourceFrame = CGRect(x: 0, y: 0, width: 80, height: 40)
        self.item = item
    }
    #endif

    func finishClosing() {
        if isClosing {
            item = nil
            isClosing = false
        }
    }

    private func close() {
        if item != nil {
            isClosing = true
        }
    }
}

#if os(macOS)
extension View {
    /// The page the held tiles are in: the card is drawn over it, growing from the tile it was held on.
    func characterPeekHost() -> some View {
        modifier(CharacterPeekHost())
    }
}

/// A tile that can be held to peek at its character. Clicking, Return and VoiceOver open it as a
/// plain button does.
struct PeekButtonStyle: ButtonStyle {
    let item: PeekItem

    init(symbol: String) {
        item = .character(symbol)
    }

    init(deck id: String) {
        item = .deck(id)
    }

    func makeBody(configuration: Configuration) -> some View {
        PeekPressedLabel(configuration: configuration, item: item)
    }
}

private struct PeekPressedLabel: View {
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    let configuration: ButtonStyleConfiguration
    let item: PeekItem
    @State private var frame: CGRect = .zero

    var body: some View {
        configuration.label
            .scaleEffect(configuration.isPressed ? 0.96 : 1)
            .animation(.spring(duration: 0.25), value: configuration.isPressed)
            .onGeometryChange(for: CGRect.self) { $0.frame(in: .named(CharacterPeek.space)) } action: { frame = $0 }
            .onChange(of: configuration.isPressed) { _, isPressed in
                peek?.pressChanged(isPressed, item: item, frame: frame)
            }
    }
}

private struct CharacterPeekHost: ViewModifier {
    @State private var peek = CharacterPeek()

    func body(content: Content) -> some View {
        content
            .environment(peek)
            .coordinateSpace(.named(CharacterPeek.space))
            .overlay {
                if let item = peek.item {
                    PeekOverlay(peek: peek, item: item)
                }
            }
            #if DEBUG
            .task {
                if let id = UserDefaults.standard.string(forKey: "AkaruiPeekDeck") {
                    try? await Task.sleep(for: .seconds(1.5))
                    peek.showForChecking(.deck(id))
                }
            }
            #endif
    }
}

#else
/// On iPhone and iPad a tile is touched and held as anywhere in iOS: the card comes up as the
/// preview of the tile's context menu, with Open in the menu. A tap opens it as a plain button does.
struct PeekButtonStyle: PrimitiveButtonStyle {
    let item: PeekItem

    init(symbol: String) {
        item = .character(symbol)
    }

    init(deck id: String) {
        item = .deck(id)
    }

    func makeBody(configuration: Configuration) -> some View {
        Button(action: configuration.trigger) {
            configuration.label
        }
        .buttonStyle(.plain)
        .contextMenu {
            Button("Open", systemImage: "arrow.up.forward.square", action: configuration.trigger)
        } preview: {
            switch item {
            case .character(let symbol): PeekCard(symbol: symbol)
            case .deck(let id): DeckPeekCard(id: id)
            }
        }
    }
}

extension View {
    /// The context menu shows the card itself on iPhone and iPad: there is nothing to draw over the page.
    func characterPeekHost() -> some View { self }
}
#endif

#if os(macOS)
/// The dimmed page and the card. The card's place is the middle of the page; while it opens and
/// closes it is moved and shrunk onto the tile it came from.
private struct PeekOverlay: View {
    @Environment(\.akarui) private var akarui
    let peek: CharacterPeek
    let item: PeekItem
    @State private var isOpen = false
    @State private var cardSize = CGSize(width: PeekCard.width, height: 260)

    private static let opening = Animation.spring(duration: 0.26, bounce: 0.16)
    private static let closing = Animation.spring(duration: 0.22, bounce: 0)

    var body: some View {
        GeometryReader { geometry in
            let size = geometry.size
            let center = CGPoint(x: size.width / 2, y: size.height / 2)
            let source = peek.sourceFrame
            let scale = max(0.05, min(source.width / cardSize.width, source.height / cardSize.height))

            ZStack {
                Color.black.opacity(isOpen ? 0.12 : 0)

                card
                    .onGeometryChange(for: CGSize.self) { $0.size } action: { cardSize = $0 }
                    .scaleEffect(isOpen ? 1 : scale)
                    .offset(
                        x: isOpen ? 0 : source.midX - center.x,
                        y: isOpen ? 0 : source.midY - center.y
                    )
                    .opacity(isOpen ? 1 : 0)
            }
            .frame(width: size.width, height: size.height)
        }
        .allowsHitTesting(false)
        .onAppear {
            withAnimation(Self.opening) { isOpen = true }
        }
        .onChange(of: peek.isClosing) { _, isClosing in
            guard isClosing else {
                return
            }

            withAnimation(Self.closing) {
                isOpen = false
            } completion: {
                peek.finishClosing()
            }
        }
        .accessibilityHidden(true)
    }

    @ViewBuilder private var card: some View {
        switch item {
        case .character(let symbol): PeekCard(symbol: symbol)
        case .deck(let id): DeckPeekCard(id: id)
        }
    }
}

#endif

/// The short description: the character, its meaning, its readings and how well it is known.
private struct PeekCard: View {
    static let width: CGFloat = 300
    static let shownWidth = width

    @Environment(AppState.self) private var state
    @Environment(\.akarui) private var akarui
    let symbol: String
    @State private var detail: CharacterDetail?

    var body: some View {
        VStack(spacing: 10) {
            JapaneseText(symbol, size: 84)
                .frame(height: 100)

            if let card = detail?.card {
                Text(card.meaning)
                    .font(.title3.weight(.semibold))
                    .foregroundStyle(akarui.colors.ink)
                    .multilineTextAlignment(.center)
                    .lineLimit(2)

                if !readings(of: card).isEmpty {
                    VStack(spacing: 4) {
                        ForEach(Array(readings(of: card).enumerated()), id: \.offset) { _, line in
                            HStack(alignment: .firstTextBaseline, spacing: 8) {
                                Text(line.label)
                                    .font(.caption.weight(.medium))
                                    .foregroundStyle(akarui.colors.muted)
                                JapaneseText(line.text, size: 15)
                                    .lineLimit(1)
                                    .minimumScaleFactor(0.7)
                            }
                        }
                    }
                }

                Text(summary(of: card))
                    .font(.caption)
                    .foregroundStyle(akarui.colors.muted)
            } else {
                ProgressView()
                    .controlSize(.small)
                    .frame(height: 40)
            }
        }
        .padding(20)
        .frame(width: Self.shownWidth)
        .background(RoundedRectangle(cornerRadius: 24, style: .continuous).fill(akarui.colors.surface))
        .overlay(RoundedRectangle(cornerRadius: 24, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
        .shadow(color: .black.opacity(0.18), radius: 24, y: 10)
        .task(id: symbol) {
            detail = await state.attempt("Opening \(symbol)") {
                try await state.engine.send("character", ["symbol": .string(symbol)], as: CharacterDetail.self)
            }
        }
    }

    private struct ReadingLine {
        let label: String
        let text: String
    }

    /// One line for each kind of reading, the common readings first.
    private func readings(of card: CardPresentation) -> [ReadingLine] {
        var lines: [ReadingLine] = []

        for reading in card.readings where !lines.contains(where: { $0.label == reading.label }) {
            let sameKind = card.readings.filter { $0.label == reading.label }
            let common = sameKind.filter { !$0.isRare }
            let shown = (common.isEmpty ? sameKind : common).prefix(3)
            let text = shown.map { $0.okurigana.isEmpty ? $0.stem : "\($0.stem)(\($0.okurigana))" }.joined(separator: "、")
            lines.append(ReadingLine(label: reading.label, text: text))
        }

        return lines
    }

    private func summary(of card: CardPresentation) -> String {
        var parts: [String] = []

        if card.strokeCount > 0 {
            parts.append(card.strokeCount == 1 ? "1 stroke" : "\(card.strokeCount) strokes")
        }

        if let detail, detail.isIntroduced, !detail.skills.isEmpty {
            let strength = detail.skills.map(\.strength).reduce(0, +) / Double(detail.skills.count)
            parts.append("\(Int((strength * 100).rounded()))% known")
        } else {
            parts.append("Not studied yet")
        }

        return parts.joined(separator: " · ")
    }
}

/// A deck at a glance: its name, what it is about, its kanji (outlined as on its page when learned
/// or being learned) and how many of them are learned.
private struct DeckPeekCard: View {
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

                CenteredFlowLayout(spacing: 6, lineSpacing: 6) {
                    ForEach(detail.kanji.prefix(Self.shownKanji)) { kanji in
                        JapaneseText(kanji.symbol, size: 24)
                            .frame(width: 40, height: 40)
                            .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(akarui.colors.page.opacity(0.6)))
                            .overlay {
                                if let outline = outline(of: kanji) {
                                    RoundedRectangle(cornerRadius: 10, style: .continuous).strokeBorder(outline, lineWidth: 1.5)
                                }
                            }
                    }
                }

                Text(summary(of: detail))
                    .font(.caption)
                    .foregroundStyle(akarui.colors.muted)
                    .monospacedDigit()
            } else {
                ProgressView()
                    .controlSize(.small)
                    .frame(height: 60)
            }
        }
        .padding(20)
        .frame(width: Self.shownWidth)
        .background(RoundedRectangle(cornerRadius: 24, style: .continuous).fill(akarui.colors.surface))
        .overlay(RoundedRectangle(cornerRadius: 24, style: .continuous).strokeBorder(akarui.colors.ghost, lineWidth: 1))
        .shadow(color: .black.opacity(0.18), radius: 24, y: 10)
        .task(id: id) {
            detail = await state.attempt("Opening the deck") {
                try await state.engine.send("deck", ["id": .string(id)], as: DeckDetail.self)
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

    private func summary(of detail: DeckDetail) -> String {
        var parts = [detail.count == 1 ? "1 kanji" : "\(detail.count) kanji"]

        if detail.count > Self.shownKanji {
            parts[0] += " (\(detail.count - Self.shownKanji) more)"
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
