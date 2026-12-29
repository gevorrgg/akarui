import SwiftUI

/// Furigana shown over part of a word: where it starts and how far it reaches, in UTF-16 units of
/// the word, and the reading.
struct ShownFurigana {
    let offset: Int
    let length: Int
    let reading: String

    var end: Int { offset + length }
}

/// One paragraph: its words side by side, wrapping like text, each with the furigana the mode allows.
struct ReaderParagraph: View {
    let paragraph: ReadingParagraph
    let textSize: CGFloat
    let furiganaMode: FuriganaMode
    /// What the learner knows, for furigana over new kanji only.
    let learner: ReaderProfile
    let openCharacter: (String) -> Void
    @Binding var selection: PassageSelection?
    let select: (ReadingPiece) -> Void

    var body: some View {
        if paragraph.isBlank {
            Color.clear.frame(height: textSize * 0.4)
        } else {
            let furiganaOfEachPiece = paragraph.pieces.map(shownFurigana)

            WrappingRow(spacing: 0, lineSpacing: textSize * 0.25, isLeading: true, wrapsOversizedItems: true) {
                ForEach(JapaneseLineBreaking.unbreakableGroups(paragraph.pieces), id: \.first) { group in
                    // Pieces that may not be parted at a line end stay on one line together.
                    HStack(alignment: .bottom, spacing: 0) {
                        ForEach(group, id: \.self) { index in
                            FuriganaWord(
                                piece: paragraph.pieces[index],
                                textSize: paragraph.isHeading ? textSize * 1.25 : textSize,
                                furigana: furiganaOfEachPiece[index],
                                openCharacter: openCharacter,
                                selection: $selection, select: select
                            )
                        }
                    }
                }
            }
            .padding(.top, paragraph.isHeading ? textSize * 0.8 : 0)
        }
    }

    /// The furigana of a piece that the mode shows: all of them, none, or only those over a kanji
    /// the learner has not made strong yet.
    private func shownFurigana(_ piece: ReadingPiece) -> [ShownFurigana] {
        let allFurigana = piece.ruby.map { ShownFurigana(offset: $0.offset, length: $0.length, reading: $0.reading) }
        switch furiganaMode {
        case .none:
            return []
        case .all:
            return allFurigana
        case .newKanji:
            let units = Array(piece.text.utf16)
            return allFurigana.filter { furigana in
                let end = min(units.count, furigana.end)
                guard furigana.offset < end else {
                    return false
                }
                let textUnderFurigana = String(decoding: units[furigana.offset..<end], as: UTF16.self)
                return textUnderFurigana.unicodeScalars.contains { ReaderProfile.isKanji($0) && !learner.isStrong(String($0)) }
            }
        }
    }
}

/// Japanese line breaking (kinsoku): closing punctuation, small kana and closing brackets never
/// begin a line, and opening brackets never end one.
enum JapaneseLineBreaking {
    private static let neverAtLineStart: Set<Character> = Set("、。，．,.・：；？！?!ー〜」』）］｝〕〉》】ゝゞヽヾぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮ…‥")
    private static let neverAtLineEnd: Set<Character> = Set("「『（［｛〔〈《【")

    /// The pieces' indexes in groups that must stay on one line: each such character is kept with
    /// the piece it belongs to.
    static func unbreakableGroups(_ pieces: [ReadingPiece]) -> [[Int]] {
        var groups: [[Int]] = []
        var joinsNextPiece = false

        for (index, piece) in pieces.enumerated() {
            let mayNotStartLine = piece.displayText.first.map(neverAtLineStart.contains) ?? false
            if let lastGroup = groups.indices.last, joinsNextPiece || mayNotStartLine {
                groups[lastGroup].append(index)
            } else {
                groups.append([index])
            }
            joinsNextPiece = piece.displayText.last.map(neverAtLineEnd.contains) ?? false
        }
        return groups
    }
}

#if os(macOS)
extension EnvironmentValues {
    @Entry var readerHover: ReaderHover?
}

/// Scroll state must not invalidate every word in a long paragraph. Only the
/// word under the pointer has a highlight to clear when scrolling begins.
@MainActor
final class ReaderHover {
    private var scrolling = false
    private var active: (word: Int, highlight: Binding<Bool>)?

    func setScrolling(_ scrolling: Bool) {
        self.scrolling = scrolling
        if scrolling { clearHighlight() }
    }

    func update(word: Int, inside: Bool, highlight: Binding<Bool>) {
        guard !scrolling else { return }
        if inside {
            guard active?.word != word || !highlight.wrappedValue else { return }
            clearHighlight()
            active = (word, highlight)
            highlight.wrappedValue = true
        } else if active?.word == word {
            clearHighlight()
        }
    }

    func reset() {
        scrolling = false
        clearHighlight()
    }

    private func clearHighlight() {
        active?.highlight.wrappedValue = false
        active = nil
    }
}
#endif

/// A word with its furigana. Words with kanji, or known to the dictionary, open their details when
/// clicked.
private struct FuriganaWord: View {
    @Environment(\.akarui) private var akarui
    let piece: ReadingPiece
    let textSize: CGFloat
    let furigana: [ShownFurigana]
    let openCharacter: (String) -> Void
    @Binding var selection: PassageSelection?
    let select: (ReadingPiece) -> Void
    @State private var isShowingDetails = false
    @State private var isHovered = false
    #if os(macOS)
    @Environment(\.readerHover) private var hover
    @FocusState private var isWordFocused: Bool
    @State private var openedWithPointer = false
    #endif

    private var canBeLookedUp: Bool {
        piece.form != nil || !piece.kanji.isEmpty || piece.text.contains { $0.isLetter || $0.isNumber }
    }

    private var selected: Bool { selection?.range.overlaps(piece.range) == true }

    private func activate() {
        if let selection {
            self.selection = selection.through(piece)
        } else {
            isShowingDetails = true
        }
    }

    /// A successful hold must never also open the popover on release. No drag recognizer
    /// competes with vertical scrolling, and moving a finger cancels the hold.
    private var wordGesture: some Gesture {
        LongPressGesture(minimumDuration: 0.45, maximumDistance: 8)
            .exclusively(before: TapGesture())
            .onEnded { result in
                switch result {
                case .first: select(piece)
                case .second:
                    #if os(macOS)
                    openedWithPointer = selection == nil
                    #endif
                    activate()
                }
            }
    }

    var body: some View {
        if canBeLookedUp {
            textWithFurigana
                .contentShape(Rectangle())
                .background(RoundedRectangle(cornerRadius: 4).fill(selected || isHovered || isShowingDetails ? akarui.colors.accentSoft : .clear))
                .simultaneousGesture(wordGesture)
                .focusable()
                #if os(macOS)
                .focused($isWordFocused)
                .onChange(of: isShowingDetails) { _, isPresented in
                    // A popover can consume the outside click before it reaches the page.
                    // Return focus only for keyboard and accessibility lookups.
                    guard !isPresented, openedWithPointer else { return }
                    openedWithPointer = false
                    isHovered = false
                    isWordFocused = false
                }
                #endif
                .onKeyPress(.return) { activate(); return .handled }
                .onKeyPress(.space) { select(piece); return .handled }
                #if os(macOS)
                .onHover { inside in
                    hover?.update(word: piece.start, inside: inside, highlight: $isHovered)
                }
                #else
                .onHover { isHovered = $0 }
                #endif
                .popover(isPresented: $isShowingDetails, arrowEdge: .bottom) {
                    WordDetails(piece: piece, openCharacter: { symbol in
                        isShowingDetails = false
                        openCharacter(symbol)
                    })
                    // On iPhone the popover becomes a sheet: half the screen, which can be pulled up.
                    .presentationDetents([.medium, .large])
                    .presentationDragIndicator(.visible)
                }
                .help("Click for word details. Hold to select a sentence, then click the other end of a phrase.")
                .accessibilityElement(children: .ignore)
                .accessibilityAddTraits(.isButton)
                .accessibilityAddTraits(selected ? .isSelected : [])
                .accessibilityLabel(spokenText)
                .accessibilityIdentifier("reading.word.\(piece.start)")
                .accessibilityHint(selection == nil ? "Shows the word and its kanji" : "Set selection endpoint")
                .accessibilityAction { activate() }
                .accessibilityAction(named: "Select Sentence") { select(piece) }
        } else {
            textWithFurigana
                .background(selected ? akarui.colors.accentSoft : .clear)
        }
    }

    private var spokenText: String {
        furigana.isEmpty ? piece.displayText : "\(piece.displayText), \(furigana.map(\.reading).joined())"
    }

    private var textWithFurigana: some View {
        let parts = FuriganaLayout.split(piece.displayText, at: furigana)
        let furiganaSize = textSize * 0.48

        return HStack(alignment: .bottom, spacing: 0) {
            ForEach(Array(parts.enumerated()), id: \.offset) { index, part in
                // Allow overhang only within the same word, never outside its selectable bounds.
                let room = FuriganaLayout.RoomBeside(
                    beforeIsFree: index > 0 && parts[index - 1].reading == nil,
                    afterIsFree: index + 1 < parts.count && parts[index + 1].reading == nil,
                    textSize: textSize
                )
                let placement = FuriganaLayout.placement(text: part.text, reading: part.reading,
                                                         textSize: textSize, furiganaSize: furiganaSize, room: room)

                VStack(spacing: 0) {
                    Text(part.reading ?? " ")
                        .font(akarui.characterFont(size: furiganaSize))
                        .foregroundStyle(akarui.colors.muted)
                        .lineLimit(1)
                        .fixedSize()
                        .offset(x: placement?.sidewaysShift ?? 0)
                        .frame(width: placement?.width)
                    Text(part.text)
                        .font(akarui.characterFont(size: textSize))
                        .foregroundStyle(akarui.colors.ink)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
        }
    }
}

/// Where furigana go over a word.
enum FuriganaLayout {
    /// A stretch of a word, with the furigana over it, or nil for none.
    struct Part {
        let text: String
        let reading: String?
    }

    /// The word cut where its furigana start and end, each part with its reading.
    static func split(_ word: String, at furigana: [ShownFurigana]) -> [Part] {
        let units = Array(word.utf16)
        func text(_ range: Range<Int>) -> String {
            String(decoding: units[range], as: UTF16.self)
        }

        var parts: [Part] = []
        var position = 0
        for shown in furigana.sorted(by: { $0.offset < $1.offset }) where shown.offset >= position && shown.end <= units.count {
            if shown.offset > position {
                parts.append(Part(text: text(position..<shown.offset), reading: nil))
            }
            parts.append(Part(text: text(shown.offset..<shown.end), reading: shown.reading))
            position = shown.end
        }
        if position < units.count {
            parts.append(Part(text: text(position..<units.count), reading: nil))
        }
        return parts
    }

    /// How far furigana may run over the text beside them: a quarter of a character on each side
    /// where that text has no furigana of its own, as Japanese typesetting lets ruby run over kana.
    struct RoomBeside {
        let before: CGFloat
        let after: CGFloat

        init(beforeIsFree: Bool, afterIsFree: Bool, textSize: CGFloat) {
            before = beforeIsFree ? textSize * 0.25 : 0
            after = afterIsFree ? textSize * 0.25 : 0
        }
    }

    /// The width a part takes, and how far its furigana move sideways.
    ///
    /// The part keeps its own width, widened for a long reading only beyond the room the furigana
    /// may run over, so furigana neither open gaps between words nor cover each other. Japanese
    /// characters are full-width, so widths are counted in characters.
    /// - Returns: nil for a part without furigana, whose width is the text's own.
    static func placement(text: String, reading: String?, textSize: CGFloat, furiganaSize: CGFloat,
                          room: RoomBeside) -> (width: CGFloat, sidewaysShift: CGFloat)? {
        guard let reading else {
            return nil
        }
        let textWidth = CGFloat(text.count) * textSize
        let readingWidth = CGFloat(reading.count) * furiganaSize
        let width = max(textWidth, readingWidth - room.before - room.after)

        // Centred, the furigana would stick out by half the overflow on each side; each side takes
        // its share of the room instead.
        let overflow = max(0, readingWidth - width)
        let totalRoom = room.before + room.after
        guard overflow > 0, totalRoom > 0 else {
            return (width, 0)
        }
        let overflowBefore = overflow * room.before / totalRoom
        return (width, overflow / 2 - overflowBefore)
    }
}
