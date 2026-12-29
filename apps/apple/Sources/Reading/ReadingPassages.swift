import Foundation

/// A hold selects a sentence. Tapping another word sets the other endpoint relative to
/// the held word, even if that word has since moved to another line.
struct PassageSelection: Equatable, Sendable {
    let anchor: Range<Int>
    var range: Range<Int>

    func through(_ piece: ReadingPiece) -> PassageSelection {
        let start = min(anchor.lowerBound, piece.range.lowerBound)
        let end = max(anchor.upperBound, piece.range.upperBound)
        return PassageSelection(anchor: anchor, range: start..<end)
    }
}

/// All coordinates refer to the opened edition's original UTF-16 body, not rendered
/// text, ruby annotations or a substring search that could find the wrong occurrence.
struct ReadingPassages: Sendable {
    struct Alignment: Decodable, Sendable {
        let start: Int
        let end: Int
        let translation: String
        let sentence: Bool
    }

    struct SpellingChange: Sendable {
        let range: Range<Int>
        let text: String
    }

    let body: [UInt16]
    let sentences: [Range<Int>]
    let alignments: [Alignment]
    var changes: [SpellingChange] = []

    func select(_ piece: ReadingPiece) -> PassageSelection {
        let sentence = sentences.first { $0.contains(piece.start) }
        return PassageSelection(anchor: piece.range, range: sentence ?? piece.range)
    }

    func excerpt(_ range: Range<Int>) -> String {
        guard !changes.isEmpty else { return original(range) }
        var display = ""
        var start = range.lowerBound
        for change in changes where change.range.overlaps(range) {
            if change.range.lowerBound > start {
                display += original(start..<change.range.lowerBound)
            }
            display += change.text
            start = change.range.upperBound
        }
        if start < range.upperBound { display += original(start..<range.upperBound) }
        return display
    }

    private func original(_ range: Range<Int>) -> String {
        String(decoding: body[range.clamped(to: body.indices)], as: UTF16.self)
    }

    /// Only return translations for an exact span or a run of whole translated sentences.
    /// Ignoring outer punctuation allows a tap on the last word to include a final quote.
    func translation(_ range: Range<Int>) -> String? {
        guard !alignments.isEmpty else { return nil }
        let selected = original(range)
        guard let first = selected.firstIndex(where: { !Self.isSeparator($0) }),
              let last = selected.lastIndex(where: { !Self.isSeparator($0) }) else { return nil }
        let start = range.lowerBound + selected[..<first].utf16.count
        let end = start + selected[first...last].utf16.count
        if let exact = alignments.first(where: { $0.start == start && $0.end == end }) {
            return exact.translation
        }

        var translations: [String] = []
        var position = start
        for passage in alignments where passage.sentence && passage.start >= start && passage.end <= end {
            guard passage.start >= position, original(position..<passage.start).allSatisfy(Self.isSeparator) else {
                return nil
            }
            translations.append(passage.translation)
            position = passage.end
        }
        return position == end ? translations.joined(separator: " ") : nil
    }

    private static func isSeparator(_ character: Character) -> Bool {
        character.isWhitespace || character.isPunctuation
    }
}
