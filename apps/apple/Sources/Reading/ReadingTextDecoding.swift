import Foundation

/// The structure of a text in the reading pack, decoded: where its paragraphs, words and the
/// source's own furigana are. Written by `tools/reading/pipeline/pack.ts` as a list of varints.
///
/// Positions are UTF-16 units of the text's body. Words and furigana are stored as gaps from the
/// end of the previous one, which keeps the numbers small.
struct PackedTextStructure: Sendable {
    struct Paragraph: Sendable {
        let length: Int
        let isHeading: Bool
    }

    /// One word of the text as the dictionary split it.
    struct Word: Sendable {
        let start: Int
        let length: Int
        /// The word's written form in the pack's `forms` table; -1 for none (punctuation, unknown).
        let formID: Int

        var end: Int { start + length }
        var hasForm: Bool { formID >= 0 }
    }

    /// Furigana the source text gives itself (Aozora Bunko's ruby).
    struct SourceFurigana: Sendable {
        let start: Int
        let length: Int
        /// 0 when the reading is exactly the source's own.
        let confidence: Int

        var end: Int { start + length }
    }

    var paragraphs: [Paragraph] = []
    var sentences: [Range<Int>] = []
    var words: [Word] = []
    var sourceFurigana: [SourceFurigana] = []

    /// Decodes the pack's structure blob.
    static func decode(_ data: Data) -> PackedTextStructure {
        var reader = VarintReader(data)
        var structure = PackedTextStructure()
        _ = reader.next() // The format's version.

        let paragraphCount = reader.next()
        for _ in 0..<paragraphCount {
            // The length times two, plus one for a heading.
            let value = reader.next()
            structure.paragraphs.append(Paragraph(length: value / 2, isHeading: value % 2 == 1))
        }

        var previousEnd = 0
        let sentenceCount = reader.next()
        for _ in 0..<sentenceCount {
            let start = previousEnd + reader.next()
            previousEnd = start + reader.next()
            structure.sentences.append(start..<previousEnd)
        }

        previousEnd = 0
        let wordCount = reader.next()
        for _ in 0..<wordCount {
            let start = previousEnd + reader.next()
            let length = reader.next()
            let formID = reader.next() - 1
            structure.words.append(Word(start: start, length: length, formID: formID))
            previousEnd = start + length
        }

        previousEnd = 0
        let furiganaCount = reader.next()
        for _ in 0..<furiganaCount {
            let start = previousEnd + reader.next()
            let length = reader.next()
            let confidence = reader.next()
            structure.sourceFurigana.append(SourceFurigana(start: start, length: length, confidence: confidence))
            previousEnd = start + length
        }

        return structure
    }
}

/// Builds the reader's paragraphs from a text's body, its decoded structure and its words' forms.
///
/// The body is split into paragraphs of pieces. A piece is a word, except that words under one
/// furigana of the source's own (a number compound, or a reading the source gives over two words)
/// are joined, so that the reading sits over all of them. Text between words (punctuation, spaces)
/// becomes pieces of its own.
struct ReadingParagraphBuilder {
    typealias Furigana = (offset: Int, length: Int, reading: String, isFromSource: Bool)

    /// The body in UTF-16 units, as the structure counts positions.
    let body: [UInt16]
    let structure: PackedTextStructure
    /// The source's furigana readings, in the order of `structure.sourceFurigana`.
    let sourceReadings: [String]
    /// The words' written forms, with the dictionary's furigana, by form id.
    let forms: [Int: ReadingForm]
    /// Nil is the original edition; an empty map is already entirely hiragana.
    var projection: [String: HiraganaSpelling]?
    private(set) var spellingChanges: [ReadingPassages.SpellingChange] = []

    private var pieces: [ReadingPiece] = []
    private var nextPieceID = 0

    init(body: [UInt16], structure: PackedTextStructure, sourceReadings: [String], forms: [Int: ReadingForm]) {
        self.body = body
        self.structure = structure
        self.sourceReadings = sourceReadings
        self.forms = forms
    }

    mutating func build() -> [ReadingParagraph] {
        var paragraphs: [ReadingParagraph] = []
        var wordIndex = 0
        var furiganaIndex = 0
        var paragraphStart = 0

        for (paragraphNumber, paragraph) in structure.paragraphs.enumerated() {
            let paragraphEnd = paragraphStart + paragraph.length
            pieces = []
            var position = paragraphStart

            while wordIndex < structure.words.count, structure.words[wordIndex].start < paragraphEnd {
                let word = structure.words[wordIndex]
                if word.start > position {
                    addPiece(from: position, to: word.start, form: nil, furigana: [])
                }

                // Skip the source furigana that end before this word.
                while furiganaIndex < structure.sourceFurigana.count, structure.sourceFurigana[furiganaIndex].end <= word.start {
                    furiganaIndex += 1
                }

                let piece = pieceStarting(at: wordIndex, furiganaIndex: furiganaIndex)
                let pieceEnd = min(piece.end, paragraphEnd)
                // A source reading can cover multiple words. Never present the first one's
                // gloss or mark identity as that of the entire printed phrase.
                let form = piece.lastWordIndex == wordIndex ? forms[word.formID] : nil
                addPiece(from: word.start, to: pieceEnd, form: form, furigana: piece.furigana)
                position = pieceEnd
                wordIndex = piece.lastWordIndex + 1
                furiganaIndex = piece.nextFuriganaIndex
            }

            if position < paragraphEnd {
                addPiece(from: position, to: paragraphEnd, form: nil, furigana: [])
            }

            paragraphs.append(ReadingParagraph(id: paragraphNumber, isHeading: paragraph.isHeading, pieces: pieces))
            // Paragraphs are separated by one line break in the body.
            paragraphStart = paragraphEnd + 1
        }

        return paragraphs
    }

    /// A piece that starts with a word: the word, or, under furigana of the source's own that reach
    /// past it, every word that furigana covers.
    private func pieceStarting(at firstWordIndex: Int, furiganaIndex firstFuriganaIndex: Int)
        -> (end: Int, furigana: [Furigana], lastWordIndex: Int, nextFuriganaIndex: Int) {
        let firstWord = structure.words[firstWordIndex]
        var pieceEnd = firstWord.end
        var furigana: [Furigana] = []
        var lastWordIndex = firstWordIndex
        var furiganaIndex = firstFuriganaIndex

        while furiganaIndex < structure.sourceFurigana.count, structure.sourceFurigana[furiganaIndex].start < pieceEnd {
            let sourceFurigana = structure.sourceFurigana[furiganaIndex]
            pieceEnd = max(pieceEnd, sourceFurigana.end)

            // Take in every word the furigana covers.
            while lastWordIndex + 1 < structure.words.count, structure.words[lastWordIndex + 1].start < pieceEnd {
                lastWordIndex += 1
                let coveredWord = structure.words[lastWordIndex]
                pieceEnd = max(pieceEnd, coveredWord.end)
            }

            let reading = furiganaIndex < sourceReadings.count ? sourceReadings[furiganaIndex] : ""
            furigana.append((sourceFurigana.start - firstWord.start, sourceFurigana.length, reading, sourceFurigana.confidence == 0))
            furiganaIndex += 1
        }

        // Without furigana of the source's own, the dictionary's readings of the word.
        if furigana.isEmpty, firstWord.hasForm, let form = forms[firstWord.formID] {
            furigana = form.ruby.map { ($0.offset, $0.length, $0.reading, false) }
        }

        return (pieceEnd, furigana, lastWordIndex, furiganaIndex)
    }

    private mutating func addPiece(from start: Int, to end: Int, form: ReadingForm?, furigana: [Furigana]) {
        guard end > start else {
            return
        }
        let pieceText = text(from: start, length: end - start)
        let spelling = projection?[String(start)]
        if let spelling {
            spellingChanges.append(.init(range: start..<end, text: spelling.text))
        }
        pieces.append(ReadingPiece(id: nextPieceID, start: start, text: pieceText,
                                   ruby: projection == nil ? furigana : [], form: form,
                                   kanji: Self.distinctKanji(in: pieceText), projection: spelling))
        nextPieceID += 1
    }

    private func text(from start: Int, length: Int) -> String {
        let end = min(body.count, start + length)
        return start < end ? String(decoding: body[start..<end], as: UTF16.self) : ""
    }

    /// The kanji of a text, each once, in order.
    private static func distinctKanji(in text: String) -> [String] {
        var seen = Set<String>()
        return text.unicodeScalars.filter(ReaderProfile.isKanji).map { String($0) }.filter { seen.insert($0).inserted }
    }
}
