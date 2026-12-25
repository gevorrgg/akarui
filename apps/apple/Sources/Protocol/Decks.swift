import Foundation

// The deck library (see engine/interface/commands/decks.ts and the deck commands in spec/ENGINE-PROTOCOL.md).
// A deck is only a list of characters: their progress is the same wherever they appear.

/// A deck in the library or among search results.
struct DeckSummary: Decodable, Hashable, Sendable, Identifiable {
    let id: String
    let name: String
    @DefaultText var description: String
    @DefaultFalse var isCustom: Bool
    /// "JLPT N4", or "My lesson".
    @DefaultText var levelName: String
    let count: Int
    let learnedCount: Int
    let learningCount: Int
    /// How many of its kanji are in the study list ("My list").
    let studyCount: Int
    @DefaultText var preview: String
    /// In search results: the kanji whose meaning matched.
    @DefaultText var matches: String
    /// The next new kanji of the learning plan is in this lesson.
    @DefaultFalse var isNext: Bool

    var isInStudy: Bool { count > 0 && studyCount == count }
}

/// One JLPT level (or Advanced) of the library, with its decks; the first holds the whole level.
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

/// The answer to decks: the library, or, after a search, what matched.
struct DeckLibrary: Decodable, Hashable, Sendable {
    let search: String
    let levels: [DeckLevel]?
    let custom: [DeckSummary]?
    let results: [DeckSummary]?
}

/// A kanji of a deck: what its tile shows.
struct DeckKanji: Decodable, Hashable, Sendable, Identifiable {
    let symbol: String
    @DefaultText var meaning: String
    @DefaultText var kunReading: String
    @DefaultText var onReading: String
    /// "new", "learning" or "learned", as Cards counts them (learned is Strong there).
    let state: String
    @DefaultZero var starCount: Int
    @DefaultZero var mostStars: Int

    var id: String { symbol }
}

/// The answer to deck and to the commands that change one.
struct DeckDetail: Decodable, Hashable, Sendable {
    let id: String
    let name: String
    @DefaultText var description: String
    @DefaultFalse var isCustom: Bool
    let count: Int
    let learnedCount: Int
    let learningCount: Int
    let studyCount: Int
    let kanji: [DeckKanji]
    /// Common words that use its kanji.
    @DefaultList<WordPresentation> var words: [WordPresentation]
    /// What the stars under each kanji stand for.
    @DefaultText var starsExplanation: String

    var isInStudy: Bool { count > 0 && studyCount == count }

    /// Some of its kanji are being learned or learned, so some of them have an outline.
    var hasStartedKanji: Bool { learnedCount + learningCount > 0 }
}
