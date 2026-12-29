import SwiftUI

/// What a held tile or row shows. The word carries the row's existing presentation.
enum PeekItem: Hashable {
    case character(String)
    case deck(String)
    case word(WordPeek)
}

/// A single hold owns the preview. Releasing or cancelling ends the interaction
/// immediately; the host fades the outgoing presentation without blocking a new press.
@MainActor @Observable
final class CharacterPeek {
    nonisolated static let space = "character-peek"
    static let holdTime: Duration = .milliseconds(200)

    private(set) var item: PeekItem?
    private(set) var sourceFrame: CGRect = .zero
    private var pressed: PeekItem?
    private var suppressClick: PeekItem?
    private var holding: Task<Void, Never>?

    func pressChanged(_ isPressed: Bool, item: PeekItem, frame: CGRect) {
        guard isPressed else {
            if pressed == item { cancel() }
            return
        }
        cancel()
        pressed = item
        suppressClick = nil
        holding = Task { [weak self] in
            try? await Task.sleep(for: CharacterPeek.holdTime)
            guard !Task.isCancelled, let self, pressed == item else { return }
            suppressClick = item
            sourceFrame = frame
            self.item = item
        }
    }

    /// A native Button can deliver the release click before or after isPressed changes.
    func shouldOpen(_ item: PeekItem) -> Bool {
        guard suppressClick == item else { return true }
        suppressClick = nil
        return false
    }

    func shouldOpen(_ symbol: String) -> Bool {
        shouldOpen(.character(symbol))
    }

    func cancel() {
        holding?.cancel()
        holding = nil
        pressed = nil
        item = nil
        guard let released = suppressClick else { return }
        // A drag out of a button cancels its click entirely. Let the current native event
        // finish, but never swallow an unrelated tap or keyboard activation afterwards.
        Task { @MainActor [weak self] in
            guard let self, pressed == nil, suppressClick == released else { return }
            suppressClick = nil
        }
    }

    #if DEBUG
    /// For checking the card's look: `-AkaruiPeekDeck <id>` holds that deck open from the start.
    func showForChecking(_ item: PeekItem) {
        sourceFrame = CGRect(x: 0, y: 0, width: 80, height: 40)
        self.item = item
    }
    #endif
}

extension View {
    /// The scrim belongs to the window, not a scroll view or a split column.
    /// Keep the card centred on the content column even when the sidebar is visible.
    func characterPeekWindow(columnWidth: CGFloat? = nil) -> some View {
        modifier(CharacterPeekHost(columnWidth: columnWidth))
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

    init(word: WordPeek) {
        item = .word(word)
    }

    func makeBody(configuration: Configuration) -> some View {
        PeekPressedLabel(configuration: configuration, item: item)
    }
}

private struct PeekPressedLabel: View {
    @Environment(CharacterPeek.self) private var peek: CharacterPeek?
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.akarui) private var akarui
    let configuration: ButtonStyleConfiguration
    let item: PeekItem
    @State private var frame: CGRect = .zero
    @Environment(\.isShownPage) private var isShown

    var body: some View {
        configuration.label
            .scaleEffect(configuration.isPressed && !reduceMotion ? 0.97 : 1)
            .animation(reduceMotion ? nil : akarui.animation(.spring(duration: 0.25)), value: configuration.isPressed)
            .onGeometryChange(for: CGRect.self) { $0.frame(in: .named(CharacterPeek.space)) } action: { frame = $0 }
            .onChange(of: configuration.isPressed) { _, isPressed in
                peek?.pressChanged(isPressed, item: item, frame: frame)
            }
            .onChange(of: isShown) { if !isShown { endPress() } }
            .onDisappear(perform: endPress)
    }

    private func endPress() {
        peek?.pressChanged(false, item: item, frame: frame)
    }
}

private struct CharacterPeekHost: ViewModifier {
    let columnWidth: CGFloat?
    @State private var peek = CharacterPeek()
    @Environment(Navigator.self) private var navigator
    @Environment(\.scenePhase) private var scenePhase
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.akarui) private var appearance

    private var fadesOnRelease: Bool {
        !reduceMotion && appearance.usesAnimations && scenePhase == .active
    }

    func body(content: Content) -> some View {
        content
            .environment(peek)
            // Keyboard navigation can replace or cover a row while the mouse is down.
            .onChange(of: navigator.page) { peek.cancel() }
            .onChange(of: navigator.study?.id) { peek.cancel() }
            .onChange(of: scenePhase) { if scenePhase != .active { peek.cancel() } }
            .onDisappear { peek.cancel() }
            .coordinateSpace(.named(CharacterPeek.space))
            .overlay {
                // Animate only the outgoing overlay, not the pressed row or the rest of the
                // page. Its backing, shadow and card disappear as one non-interactive layer.
                ZStack {
                    if let item = peek.item {
                        PeekOverlay(peek: peek, item: item, columnWidth: columnWidth)
                            .id(item)
                            .transition(.asymmetric(insertion: .identity,
                                                    removal: fadesOnRelease ? .opacity : .identity))
                    }
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .allowsHitTesting(false)
                .animation(fadesOnRelease && peek.item == nil ? .easeOut(duration: 0.15) : nil, value: peek.item)
            }
            #if os(iOS)
            // The tap the finger feels when the card comes up, as with any preview in iOS.
            .sensoryFeedback(.impact(weight: .light), trigger: peek.item) { old, new in old == nil && new != nil }
            #endif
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

/// The dimmed page and the card. The card's place is the middle of the page; while it opens
/// it is moved and shrunk onto the tile it came from.
private struct PeekOverlay: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let peek: CharacterPeek
    let item: PeekItem
    let columnWidth: CGFloat?
    @State private var isOpen = false
    @State private var cardSize = CGSize(width: PeekCard.width, height: 260)

    private static let opening = Animation.spring(duration: 0.26, bounce: 0.16)

    var body: some View {
        GeometryReader { geometry in
            let size = geometry.size
            let sidebar = max(0, size.width - (columnWidth ?? size.width))
            let center = CGPoint(x: (size.width + sidebar) / 2, y: size.height / 2)
            let source = peek.sourceFrame
            let hasOrigin = !reduceMotion && !source.isEmpty
            let scale = max(0.05, min(source.width / cardSize.width, source.height / cardSize.height))

            ZStack {
                Color.black.opacity(isOpen ? 0.12 : 0)
                    // Dim behind the transparent unified toolbar as well. Expanding
                    // the card's coordinate space would move its origin during the hold.
                    .ignoresSafeArea(.container, edges: .top)
                    .accessibilityHidden(true)

                card
                    .padding(16)
                    .onGeometryChange(for: CGSize.self) { $0.size } action: { cardSize = $0 }
                    // Reserve transparent pixels *inside* the moving layer. The outer
                    // negative inset restores the original layout proposal and centre.
                    .padding(PeekSurface.bleed)
                    .compositingGroup()
                    .padding(-PeekSurface.bleed)
                    .scaleEffect(isOpen || !hasOrigin ? 1 : scale)
                    .offset(
                        x: isOpen || !hasOrigin ? 0 : source.midX - center.x,
                        y: isOpen || !hasOrigin ? 0 : source.midY - center.y
                    )
                    .opacity(isOpen ? 1 : 0)
                    .padding(.leading, sidebar)
            }
            .frame(width: size.width, height: size.height)
        }
        #if os(iOS)
        // Over the whole screen, the bars included, with the card in its middle.
        .ignoresSafeArea()
        #endif
        // Let the originating native button receive its own release, including a
        // drag outside the row. A preview is never an interactive sheet.
        .allowsHitTesting(false)
        .accessibilityHidden(true)
        .onAppear {
            withAnimation(reduceMotion ? nil : akarui.animation(Self.opening)) { isOpen = true }
        }
    }

    @ViewBuilder private var card: some View {
        switch item {
        case .character(let symbol): PeekCard(symbol: symbol)
        case .deck(let id): DeckPeekCard(id: id)
        case .word(let word): WordPeekCard(word: word)
        }
    }
}

/// Glass owns its shadow. On opaque surfaces only the rounded shape casts one,
/// never separate silhouettes behind the text and controls.
struct PeekSurface: ViewModifier {
    // Four blur radii leave the falloff below an 8-bit alpha step, including the drop.
    static let bleed: CGFloat = 64
    @Environment(\.akarui) private var appearance

    func body(content: Content) -> some View {
        let shape = RoundedRectangle(cornerRadius: 24, style: .continuous)
        content.mobileGlass(in: shape, interactive: false) { face in
            face.background {
                // A shape's implicit shadow can be rasterised at its own rectangular
                // bounds during an opacity/scale transition. Give the blur a real canvas
                // of its own, with the rounded path inset on all four edges.
                Canvas { context, size in
                    let face = CGRect(origin: .zero, size: size).insetBy(dx: Self.bleed, dy: Self.bleed)
                    context.addFilter(.shadow(color: .black.opacity(0.14), radius: 16, y: 6))
                    context.fill(shape.path(in: face), with: .color(appearance.colors.surface))
                }
                .padding(-Self.bleed)
            }
            .overlay { shape.strokeBorder(appearance.colors.ghost, lineWidth: 1) }
        }
    }
}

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
        .frame(maxWidth: Self.shownWidth)
        .modifier(PeekSurface())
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
