import Foundation

// What the engine sends to draw cards, readings, words and strokes. See engine/interface/presentation.ts.

struct Choice: Codable, Hashable, Sendable {
    let value: JSONValue
    let label: String

    /// The value as text, as buttons and lists compare it.
    var valueText: String { value.text }
}

struct ReadingPresentation: Codable, Hashable, Sendable {
    let kind: String
    let label: String
    let stem: String
    @DefaultText var okurigana: String
    let spoken: String
    @DefaultText var romaji: String
    @DefaultFalse var isRare: Bool
}

struct FuriganaSegment: Codable, Hashable, Sendable {
    let text: String
    let reading: String?
    @DefaultFalse var isTarget: Bool = false
}

struct ExampleSentence: Codable, Hashable, Sendable {
    let segments: [FuriganaSegment]
    let translation: String
}

struct WordPresentation: Codable, Hashable, Sendable {
    var mark: CardMark? = nil
    @DefaultList<String> var meanings: [String] = []
    let text: String
    let reading: String
    let meaning: String
    @DefaultList<FuriganaSegment> var segments: [FuriganaSegment]
    let example: ExampleSentence?
    struct Part: Codable, Hashable, Sendable {
        let symbol: String
        let meaning: String
    }
    @DefaultList<Part> var kanji: [Part] = []
    struct Skill: Codable, Hashable, Sendable {
        let name: String
        let state: String
    }
    @DefaultList<Skill> var skills: [Skill] = []

    /// The word in pieces with their readings; as one piece when the engine sends none.
    var shownSegments: [FuriganaSegment] {
        if segments.isEmpty {
            return [FuriganaSegment(text: text, reading: reading, isTarget: false)]
        }

        return segments
    }
}

struct KanaPresentation: Codable, Hashable, Sendable {
    let romaji: String
}

struct CardPresentation: Codable, Hashable, Sendable {
    let symbol: String
    let script: String
    let meaning: String
    @DefaultList<ReadingPresentation> var readings: [ReadingPresentation]
    @DefaultTrue var showsMeaning: Bool
    @DefaultTrue var showsReadings: Bool
    @DefaultFalse var showsRomaji: Bool
    let kana: KanaPresentation?
    @DefaultList<WordPresentation> var words: [WordPresentation]
    @DefaultText var mainSound: String
    @DefaultZero var strokeCount: Int
    @DefaultText var facts: String
    /// Only where the card is there to be learned from, and only for some simple kanji.
    let picture: PicturePresentation?
    /// Only where the card is there to be learned from, and only for kanji made of simpler parts.
    let breakdown: KanjiBreakdown?

    var isKanji: Bool { script == "kanji" }
}

/// A simpler character or radical inside a kanji. The name may be empty.
struct KanjiPartName: Codable, Hashable, Sendable {
    let symbol: String
    let name: String
}

/// The simpler parts a kanji is made of, and a line that joins them, which may be empty.
struct KanjiBreakdown: Codable, Hashable, Sendable {
    let parts: [KanjiPartName]
    let explanation: String
}

/// One shape of a picture, in the 109 by 109 box of KanjiVG: filled and outlined, or only a line.
struct PictureShape: Codable, Hashable, Sendable {
    let path: String
    let isFilled: Bool
}

/// A drawing that helps to remember a kanji: its shapes in order, then the strokes of the kanji on top.
struct PicturePresentation: Codable, Hashable, Sendable {
    let hint: String
    let shapes: [PictureShape]
    let strokes: [String]
}

/// The stars of a character, one for each thing the learner can do with it, and what comes next.
struct Mastery: Codable, Hashable, Sendable {
    let starCount: Int
    let mostStars: Int
    let description: String
}

struct StrokePoint: Codable, Hashable, Sendable {
    let x: Double
    let y: Double
}

struct StrokePresentation: Codable, Hashable, Sendable {
    let symbol: String
    let paths: [String]
    let points: [[StrokePoint]]
    @DefaultList<StrokePoint> var numberPositions: [StrokePoint]
}

struct QuestionResources: Codable, Hashable, Sendable {
    @DefaultMap<CardPresentation> var cards: [String: CardPresentation]
    @DefaultMap<WordPresentation> var words: [String: WordPresentation]
    @DefaultMap<StrokePresentation> var strokes: [String: StrokePresentation]
    @DefaultMap<String> var componentNames: [String: String]
}

// Home

struct ProfileSummary: Codable, Hashable, Sendable, Identifiable {
    let id: String
    let name: String
    let description: String
    @DefaultFalse var isBuiltIn: Bool
}

struct TodaySummary: Codable, Hashable, Sendable {
    let answerCount: Int
    let learnedCount: Int
    let activeMilliseconds: Double
    let text: String
}

struct DaySquare: Codable, Hashable, Sendable, Identifiable {
    let key: String
    let shade: Int
    let answerCount: Int
    let description: String
    /// A day of the first or last week of a calendar year that falls outside it: left as a gap.
    var isOutside: Bool? = nil

    var id: String { key }
}

struct ActivitySquares: Codable, Hashable, Sendable {
    let weeks: [[DaySquare]]
    @DefaultList<String> var monthLabels: [String]
    let streakDays: Int
    let streakText: String
}

/// The offer to mark a whole alphabet as known, with the question to confirm it.
struct KanaToConfirm: Codable, Hashable, Sendable {
    let script: String
    let buttonLabel: String
    let title: String
    let question: String
    let confirmLabel: String
}

/// The course reminder shown while the engine chooses the next alphabet.
struct AutomaticRoute: Codable, Hashable, Sendable {
    let description: String
}

struct HomeState: Codable, Hashable, Sendable {
    let script: String
    let scripts: [Choice]
    let nextSymbol: String
    let lessonName: String
    let lessonPreview: String
    let lessonProgress: Double
    let sessionText: String
    let goalText: String
    let goalProgress: Double
    let streakText: String
    var quickPractice: [PracticePin]
    var quickPracticeLibrary: PracticeMenu
    let dueCount: Int
    let newCount: Int
    let workText: String
    let profile: ProfileSummary
    let hasReachedLimit: Bool
    let limitText: String
    let today: TodaySummary
    let activity: ActivitySquares
    let hasStarted: Bool
    @DefaultFalse var practiceOnly: Bool = false
    @DefaultTrue var canStartSession: Bool = true
    let automaticRoute: AutomaticRoute?
    let kanaToConfirm: KanaToConfirm?
}

// One character

struct ReadingChoice: Codable, Hashable, Sendable {
    let reading: ReadingPresentation
    let isChosen: Bool

    /// How the engine stores a reading: the okurigana after a dot.
    var storedForm: String {
        let hasOkurigana = !reading.okurigana.isEmpty

        if hasOkurigana {
            return "\(reading.stem).\(reading.okurigana)"
        }

        return reading.stem
    }
}

struct SkillPresentation: Codable, Hashable, Sendable {
    let skill: String
    let name: String
    let strength: Double
    let nextReview: String
    let nextReviewAt: Double?
}

struct CharacterDetail: Codable, Hashable, Sendable {
    var mark: CardMark? = nil
    let card: CardPresentation
    let strokes: StrokePresentation
    @DefaultList<ReadingChoice> var onReadingChoices: [ReadingChoice]
    @DefaultList<ReadingChoice> var kunReadingChoices: [ReadingChoice]
    @DefaultList<WordPresentation> var words: [WordPresentation]
    let isIntroduced: Bool
    /// Nil before the character was met.
    let mastery: Mastery?
    let isListed: Bool
    /// Whether the learner marked it "Repeat more often".
    @DefaultFalse var isRepeatedOften: Bool
    @DefaultList<SkillPresentation> var skills: [SkillPresentation]
    @DefaultText var note: String
}

/// A card on the page of difficult cards. `missText` says how often it was missed, or nothing.
struct DifficultCard: Codable, Hashable, Sendable, Identifiable {
    var mark: CardMark? = nil
    let symbol: String
    let meaning: String
    @DefaultText var missText: String

    var id: String { symbol }
}

/// The cards marked "Repeat more often", and those the learner often misses without a mark.
struct RepeatsState: Codable, Hashable, Sendable {
    let marked: [DifficultCard]
    let suggested: [DifficultCard]
    @DefaultList<ConfusedPair> var confused: [ConfusedPair] = []
    @DefaultList<String> var practiceSymbols: [String] = []
}

struct CharacterTile: Codable, Hashable, Sendable, Identifiable {
    let symbol: String
    let isIntroduced: Bool
    let strength: Double

    var id: String { symbol }
}

/// A kana lesson in the card catalogue. A combined sound is a single tile identifier.
struct KanaCardRow: Codable, Hashable, Sendable {
    let name: String
    let groupName: String
    let symbols: [String]
}

struct BrowseState: Codable, Hashable, Sendable {
    @DefaultFalse var savedOnly: Bool = false
    @DefaultText var emptyText: String = ""
    @DefaultList<CardCollection.Entry> var entries: [CardCollection.Entry] = []
    var matchedCount: Int? = nil
    var resultCount: Int { matchedCount ?? tiles.count }
    @DefaultText var lastExamText: String = ""
    let script: String
    let level: Int
    let filter: String
    let search: String
    let levels: [Choice]
    let filters: [Choice]
    let countText: String
    /// Learned, of every character on the level or script (or found by the search), whatever the filter.
    var learnedCount: Int? = nil
    var totalCount: Int? = nil
    let tiles: [CharacterTile]
    let kanaRows: [KanaCardRow]?
}

// Statistics

struct StatisticsTotals: Codable, Hashable, Sendable {
    let timeText: String
    let learnedCount: Int
    let startedCount: Int
    let reviewCount: Int
    let retention: Double?
    let retentionText: String
    let accuracy: Double?
    let accuracyText: String
}

struct ChartBar: Codable, Hashable, Sendable, Identifiable {
    let key: String
    let title: String
    let axisLabel: String
    let value: Double
    let valueText: String

    var id: String { key }
}

struct ActivityChart: Codable, Hashable, Sendable {
    let metric: String
    let range: String
    /// The last day the bars reach ("2026-12-23"), and whether that is today.
    var endKey: String? = nil
    var isLatest: Bool? = nil
    let bars: [ChartBar]
    let scaleTop: Double
    let scaleTopText: String
    let totalText: String
    let caption: String
}

struct LevelProgress: Codable, Hashable, Sendable {
    let name: String
    let learnedCount: Int
    let startedCount: Int
    let totalCount: Int
}

struct ForecastDay: Codable, Hashable, Sendable {
    let label: String
    let count: Int
}

struct SkillStrength: Codable, Hashable, Sendable {
    @DefaultText var quickId: String = ""
    let skill: String
    let name: String
    let strength: Double
}

struct DifficultCharacter: Codable, Hashable, Sendable {
    let symbol: String
    let missCount: Int
    let weakestSkill: String
}

struct TrapCount: Codable, Hashable, Sendable {
    let trap: String
    let name: String
    let advice: String
    let count: Int
}

/// How much of the library is learned: its characters, and the words all of whose characters are.
struct StatisticsCoverage: Codable, Hashable, Sendable {
    let learnedCharacterCount: Int
    let characterCount: Int
    let readableWordCount: Int
    let wordCount: Int
}

struct StatisticsState: Codable, Hashable, Sendable {
    @DefaultText var streakText: String = ""
    @DefaultZero var knownWordCount: Int = 0
    @DefaultList<ExamRecord> var examHistory: [ExamRecord] = []
    var coverage: StatisticsCoverage? = nil
    let totals: StatisticsTotals
    let activity: ActivitySquares
    /// The years with any study in them and this year, newest first: what the squares can show.
    @DefaultList<Int> var activityYears: [Int]
    let chart: ActivityChart
    @DefaultList<LevelProgress> var levels: [LevelProgress]
    @DefaultList<ForecastDay> var forecast: [ForecastDay]
    @DefaultList<SkillStrength> var skills: [SkillStrength]
    @DefaultList<DifficultCharacter> var difficultCharacters: [DifficultCharacter]
    @DefaultList<TrapCount> var traps: [TrapCount]
}

// Settings, profiles and data

struct SettingControl: Codable, Hashable, Sendable {
    let type: String
    let choices: [Choice]?
    let atLeastOne: Bool?
    let minimum: Double?
    let maximum: Double?
    let step: Double?
    let format: String?
    let recommended: Double?
}

struct SettingDescription: Codable, Hashable, Sendable, Identifiable {
    let group: String
    let key: String
    let title: String
    @DefaultText var description: String
    let control: SettingControl

    var id: String { "\(group).\(key)" }
}

struct SettingsSection: Codable, Hashable, Sendable, Identifiable {
    let id: String
    let title: String
    /// "application": the app's settings. "learning": shown with the exercises.
    let scope: String
    @DefaultText var explanation: String
    let settings: [SettingDescription]

    var isForLearning: Bool { scope == "learning" }
}

struct ProfilesState: Codable, Hashable, Sendable {
    let activeProfileId: String
    let profiles: [ProfileSummary]
}

struct ExerciseInfo: Codable, Hashable, Sendable {
    let id: String
    let name: String
    let category: String
    let categoryName: String
    @DefaultText var description: String
    @DefaultText var trains: String
    @DefaultText var answerMode: String
    @DefaultZeroNumber var cognitiveLoad: Double
    @DefaultFalse var needsAudio: Bool
    let isAvailable: Bool?
    /// Used for the script studied now (kanji, hiragana or katakana).
    @DefaultTrue var suitsScript: Bool
    /// Needs no sound, or this device can speak Japanese.
    @DefaultTrue var canBeHeard: Bool
    /// Whether it is part of the learning plan for the chosen script; the others are extra.
    @DefaultFalse var isCore: Bool
    /// "like", "dislike", or "neutral" (also when an older engine says nothing).
    @DefaultText var preference: String
}

struct BackupExport: Codable, Hashable, Sendable {
    let fileName: String
    let text: String
    let characterCount: Int
}

struct BackupInspection: Codable, Hashable, Sendable {
    let characterCount: Int
    let reviewCount: Int
    let exportedAt: String
    let question: String
}

struct SyncResult: Codable, Hashable, Sendable {
    let hasChanges: Bool
    let addedReviewCount: Int
    let updatedCharacterCount: Int
    let unreadableFileCount: Int
    let deviceFileText: String
    let home: HomeState
}

struct TypedText: Codable, Hashable, Sendable {
    @DefaultText var kana: String
    @DefaultText var reading: String
}
