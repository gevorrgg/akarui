import Foundation

/// AKARUI's reading levels, the same numbers as kanji levels with 6 for kana only. These are AKARUI's
/// estimates (or the level a text was written for), never an official JLPT classification.
enum ReadingLevel: Int, CaseIterable, Identifiable, Sendable, Comparable {
    case beginner = 6
    case n5 = 5
    case n4 = 4
    case n3 = 3
    case n2 = 2
    case n1 = 1
    case advanced = 0

    var id: Int { rawValue }

    var name: String {
        switch self {
        case .beginner: return "Beginner"
        case .n5: return "N5"
        case .n4: return "N4"
        case .n3: return "N3"
        case .n2: return "N2"
        case .n1: return "N1"
        case .advanced: return "Advanced"
        }
    }

    /// 0 for the easiest, 6 for the hardest: for distances and ordering.
    var step: Int { ReadingLevel.allCases.firstIndex(of: self) ?? 0 }

    static func < (first: ReadingLevel, second: ReadingLevel) -> Bool { first.step < second.step }

    init(step: Int) {
        self = ReadingLevel.allCases[max(0, min(ReadingLevel.allCases.count - 1, step))]
    }
}

/// One text in a list: everything shown without opening it.
struct ReadingTextSummary: Identifiable, Hashable, Sendable {
    let id: Int
    let uid: String
    let title: String
    let subtitle: String?
    let titleEnglish: String?
    let author: String
    let origin: String
    let level: ReadingLevel
    let assignedLevel: ReadingLevel?
    let difficulty: Double
    let characters: Int
    let readingMinutes: Int
    let uniqueKanji: Int
    let primaryCategory: String?
    let excerpt: String
    /// The kana edition is a rendering of the same text. The badge, source
    /// difficulty, vocabulary and progress still describe the original.
    var hiraganaLevel: ReadingLevel? = nil
    var isHiraganaEdition: Bool { hiraganaLevel != nil }
}

/// What the library list shows: a search, a level, a category, newest pages loaded as it scrolls.
struct ReadingFilter: Hashable, Sendable {
    var search = ""
    var level: ReadingLevel?
    var category: String?
    var script: ReadingScript = .any
}

/// Which writing a text may use: any, hiragana alone, or hiragana and katakana without kanji.
enum ReadingScript: String, CaseIterable, Identifiable, Hashable, Sendable {
    case any
    case hiragana
    case kana

    var id: String { rawValue }

    var name: String {
        switch self {
        case .any: return "Any Script"
        case .hiragana: return "Hiragana Only"
        case .kana: return "Hiragana and Katakana"
        }
    }

    /// The condition on the pack's texts, nil for any. Texts in hiragana alone are kana texts too.
    var condition: String? {
        switch self {
        case .any: return nil
        case .hiragana: return "script = 'hiragana'"
        case .kana: return "script IN ('hiragana', 'kana')"
        }
    }
}

struct ReadingCategory: Identifiable, Hashable, Sendable {
    let id: String
    let name: String
    let textCount: Int
}

/// Where a text comes from and under which terms, as the pack records it.
struct ReadingProvenance: Hashable, Sendable {
    let sourceName: String
    let sourceUrl: String
    let textUrl: String
    let licence: String
    let attribution: String
    let origin: String
    let publication: [String: String]
    let processingNotes: [String]
    let importedAt: String
    let difficultyNote: String
}

/// A word as it is written in one place, with its own furigana.
struct ReadingForm: Sendable {
    let vocabularyId: Int?
    let surface: String
    /// Offsets in UTF-16 units within the word.
    let ruby: [(offset: Int, length: Int, reading: String)]
    /// 0 source, 1 dictionary, 2 analyzer.
    let confidence: Int?
    /// These belong to the occurrence, not to the headword used for progress and bookmarks.
    let pronunciation: String?
    let romaji: String?
    let meaning: String?
}

struct ReadingVocabulary: Identifiable, Hashable, Sendable {
    let id: Int
    let lemma: String
    let reading: String?
    let partOfSpeech: String
    let gloss: String?
    let isAkaruiWord: Bool
    let isCommon: Bool
    let kanji: [String]
}

/// One piece of a paragraph as the reader draws it: a word (or punctuation), and the furigana over
/// parts of it. Offsets are UTF-16 units within the piece.
struct ReadingPiece: Identifiable, Sendable {
    let id: Int
    let start: Int
    let text: String
    let ruby: [(offset: Int, length: Int, reading: String, isFromSource: Bool)]
    let form: ReadingForm?
    let kanji: [String]
    var projection: HiraganaSpelling?

    var displayText: String { projection?.text ?? text }
    var romaji: String? { projection?.romaji ?? form?.romaji }
    var range: Range<Int> { start..<(start + text.utf16.count) }
    var vocabularyId: Int? { form?.vocabularyId }

    /// Do not read out an infinitive for a conjugated form or part of a source ruby group.
    var pronunciation: String? {
        if let projection { return projection.text }
        if let reading = ruby.first, reading.offset == 0, reading.length == text.utf16.count,
           !reading.reading.isEmpty, reading.isFromSource || form?.pronunciation == nil {
            return reading.reading
        }
        return form?.pronunciation
    }
}

struct ReadingParagraph: Identifiable, Sendable {
    let id: Int
    let isHeading: Bool
    let pieces: [ReadingPiece]
    var isBlank: Bool { pieces.isEmpty }
}

/// An opened text: its paragraphs in pieces, ready to draw.
struct ReadingDocument: Sendable {
    let summary: ReadingTextSummary
    let kanji: [String]
    let lemmas: [String]
    let practiceWords: [String]
    let paragraphs: [ReadingParagraph]
    let sentenceCount: Int
    let provenance: ReadingProvenance
    let keywords: [String]
    let categories: [String]
    let translation: String?
    let passages: ReadingPassages
}

/// What the learner knows, from the engine (`reading.profile`).
struct ReaderProfile: Sendable {
    /// Characters met, with their strength from 0 to 1.
    let strengths: [String: Double]
    let strongStrength: Double

    static let empty = ReaderProfile(strengths: [:], strongStrength: 0.8)

    func isStrong(_ symbol: String) -> Bool { (strengths[symbol] ?? 0) >= strongStrength }

    /// 1 for a learned kanji, a share of that while it is being learned, 0 for one never met.
    func familiarity(_ symbol: String) -> Double {
        guard let strength = strengths[symbol] else {
            return 0
        }

        return strength >= strongStrength ? 1 : 0.4 + 0.6 * strength / strongStrength
    }

    var strongKanjiCount: Int {
        strengths.filter { symbol, strength in strength >= strongStrength && symbol.unicodeScalars.first.map(Self.isKanji) == true }.count
    }

    static func isKanji(_ scalar: Unicode.Scalar) -> Bool {
        (0x4E00...0x9FFF).contains(scalar.value) || (0x3400...0x4DBF).contains(scalar.value) || (0xF900...0xFAFF).contains(scalar.value) || (0x20000...0x3134F).contains(scalar.value)
    }
}

struct ReaderProfileResult: Decodable, Sendable {
    struct Character: Decodable, Sendable {
        let symbol: String
        let strength: Double
    }

    let characters: [Character]
    let strongStrength: Double
    var knownWords: [String]? = nil
}
