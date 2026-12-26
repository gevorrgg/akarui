import Foundation

// The deck library (see engine/interface/commands/decks.ts and the deck commands in spec/ENGINE-PROTOCOL.md).
// A deck is only a list of characters: their progress is the same wherever they appear.

/// A deck in the library or among search results.
struct DeckSummary: Decodable, Hashable, Sendable, Identifiable {
    @DefaultText var state: String = ""
    @DefaultZero var dueCount: Int = 0
    let id: String
    let name: String
    @DefaultText var description: String
    @DefaultFalse var isCustom: Bool
    @DefaultFalse var isKana: Bool
    let countText: String?
    /// "JLPT N4", "Hiragana · Basic" or "My lesson".
    @DefaultText var levelName: String
    let count: Int
    let learnedCount: Int
    let learningCount: Int
    /// How many of its kanji are in the study list ("My list").
    let studyCount: Int
    @DefaultText var preview: String
    /// In search results: the kanji whose meaning matched.
    @DefaultText var matches: String
    /// The next new character of the learning plan is in this lesson.
    @DefaultFalse var isNext: Bool

    var isInStudy: Bool { count > 0 && studyCount == count }
}

/// One JLPT level or kana group of the library, with its lessons.
struct DeckLevel: Decodable, Hashable, Sendable, Identifiable {
    let level: Int
    let name: String
    @DefaultText var description: String
    /// Learned, as Cards counts it, of the level's kanji, each once.
    var learnedCount: Int? = nil
    var totalCount: Int? = nil
    let decks: [DeckSummary]

    var id: Int { level }
}

/// The engine describes which symbols the editor accepts, including combined sounds.
struct LessonEditorText: Decodable, Hashable, Sendable {
    let label: String
    let placeholder: String
    let hint: String
}

/// The answer to decks: the library, or, after a search, what matched.
struct DeckLibrary: Decodable, Hashable, Sendable {
    let script: String
    let editor: LessonEditorText
    @DefaultFalse var isKana: Bool
    let search: String
    let levels: [DeckLevel]?
    let custom: [DeckSummary]?
    let results: [DeckSummary]?
}

/// A lesson tile. Its symbol can be a combined sound like きゃ.
struct DeckKanji: Decodable, Hashable, Sendable, Identifiable {
    let symbol: String
    @DefaultText var meaning: String
    @DefaultText var kunReading: String
    @DefaultText var onReading: String
    /// "new", "learning" or "learned": known kana, or strong kanji.
    let state: String
    @DefaultZero var starCount: Int
    @DefaultZero var mostStars: Int

    var id: String { symbol }
}

/// The answer to deck and to the commands that change one.
struct DeckDetail: Decodable, Hashable, Sendable {
    @DefaultText var actionLabel: String = "Start Lesson"
    @DefaultList<String> var difficultSymbols: [String] = []
    let id: String
    let script: String
    let editor: LessonEditorText
    let name: String
    @DefaultText var description: String
    @DefaultFalse var isCustom: Bool
    @DefaultFalse var isKana: Bool
    let countText: String?
    let count: Int
    let learnedCount: Int
    let learningCount: Int
    let studyCount: Int
    let kanji: [DeckKanji]
    /// In a kana family, each base or marked row starts on a new line.
    @DefaultList<Int> var kanaRowLengths: [Int]
    /// Common words that use its kanji.
    @DefaultList<WordPresentation> var words: [WordPresentation]
    /// What the stars under each kanji stand for.
    @DefaultText var starsExplanation: String

    var isInStudy: Bool { count > 0 && studyCount == count }

    /// Some of its kanji are being learned or learned, so some of them have an outline.
    var hasStartedKanji: Bool { learnedCount + learningCount > 0 }
}
