import Foundation

// Questions and prompts, as the exercises generate them. See engine/questions/types.ts.

/// What a question shows: a card, a word, a sentence, a sound…
enum Prompt: Decodable, Hashable, Sendable {
    struct Card: Decodable, Hashable, Sendable {
        let symbol: String
        let askedRow: String?
        @DefaultFalse var showsRows: Bool
    }

    struct Text: Decodable, Hashable, Sendable {
        let text: String
        let isJapanese: Bool?
        let note: String?
    }

    struct SymbolAndText: Decodable, Hashable, Sendable {
        let symbol: String
        let text: String
    }

    struct Flash: Decodable, Hashable, Sendable {
        let symbol: String
        let visibleMilliseconds: Int
    }

    struct Audio: Decodable, Hashable, Sendable {
        let speech: String
        let wordText: String?
        let hiddenKanji: String?
        let note: String?
    }

    struct Word: Decodable, Hashable, Sendable {
        let wordText: String
        let highlight: String?
        let blank: String?
        let asKana: String?
        let showsReading: Bool?
        let showsKanjiMeanings: Bool?
        let note: String?
    }

    struct Sentence: Decodable, Hashable, Sendable {
        let segments: [FuriganaSegment]
        let translation: String
        let target: String
        let hidesTranslation: Bool?
        let note: String?
    }

    struct PartialKanji: Decodable, Hashable, Sendable {
        let symbol: String
        let hiddenStrokes: [Int]
        let note: String
    }

    struct Family: Decodable, Hashable, Sendable {
        let symbol: String
        let relatives: [String]
    }

    case card(Card)
    case text(Text)
    case pair(SymbolAndText)
    case flash(Flash)
    case audio(Audio)
    case word(Word)
    case sentence(Sentence)
    case partialKanji(PartialKanji)
    case family(Family)

    private enum CodingKeys: String, CodingKey { case kind }

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        let kind = try container.decode(String.self, forKey: .kind)

        switch kind {
        case "card": self = .card(try Card(from: decoder))
        case "text": self = .text(try Text(from: decoder))
        case "pair": self = .pair(try SymbolAndText(from: decoder))
        case "flash": self = .flash(try Flash(from: decoder))
        case "audio": self = .audio(try Audio(from: decoder))
        case "word": self = .word(try Word(from: decoder))
        case "sentence": self = .sentence(try Sentence(from: decoder))
        case "partial-kanji": self = .partialKanji(try PartialKanji(from: decoder))
        case "family": self = .family(try Family(from: decoder))
        default:
            let context = DecodingError.Context(codingPath: decoder.codingPath, debugDescription: "Unknown prompt kind \(kind).")
            throw DecodingError.dataCorrupted(context)
        }
    }
}

struct AnswerOption: Decodable, Hashable, Sendable, Identifiable {
    let value: String
    let label: String
    let explanation: String?
    @Default<Defaults.TextStyle> var style: String = "text"
    let symbol: String?
    let trap: String?

    var id: String { value }
}

struct WrongKindOfAnswer: Decodable, Hashable, Sendable {
    let answers: [String]
    let note: String
}

struct MatchingPair: Decodable, Hashable, Sendable, Identifiable {
    let id: String
    let symbol: String
    let left: String
    let right: String
}

struct ProofreadingRow: Decodable, Hashable, Sendable {
    let row: String
    let text: String
}

struct PassageLine: Decodable, Hashable, Sendable {
    let segments: [FuriganaSegment]
    let translation: String
}

struct PassageGoal: Decodable, Hashable, Sendable {
    let symbol: String
    let meaning: String
}

/// One piece of a word to write: a kanji the learner draws, or kana that is already in place.
struct WordPart: Decodable, Hashable, Sendable {
    let text: String
    let isDrawn: Bool
}

struct SprintWord: Decodable, Hashable, Sendable {
    let text: String
    let reading: String
    let meaning: String
}

/// The fields every kind of question shares.
struct QuestionBasics: Decodable, Hashable, Sendable {
    @DefaultText var symbol: String
    @DefaultText var skill: String
    @DefaultText var instruction: String
    let speech: String?
    let opensWithSpeech: Bool?
    let wordText: String?
    let note: String?
}

/// One question: the shared basics and what belongs to its kind. The views collect an answer in the
/// shape the engine expects (see `Answers`).
struct Question: Decodable, Hashable, Sendable {
    struct Choice: Decodable, Hashable, Sendable {
        let prompt: Prompt
        let options: [AnswerOption]
        let solution: String
        @Default<Defaults.ListLayout> var layout: String
        let timeLimitSeconds: Int?
        let revealedPrompt: Prompt?
    }

    struct Selection: Decodable, Hashable, Sendable {
        let prompt: Prompt
        let options: [AnswerOption]
        let solutions: [String]
    }

    struct Typing: Decodable, Hashable, Sendable {
        let prompt: Prompt
        let input: String
        let solution: String
        @DefaultList<String> var alsoAccepted: [String]
        let wrongKind: WrongKindOfAnswer?
        let synonyms: [String]?
    }

    struct Drawing: Decodable, Hashable, Sendable {
        let prompt: Prompt
        let guidance: String
        let studyMilliseconds: Int?
        let strokesToDraw: [Int]?
        @DefaultZeroNumber var difficulty: Double
    }

    /// A whole word to write by hand, one kanji after another. The prompt is a sentence with a gap for it.
    struct WordDrawing: Decodable, Hashable, Sendable {
        let meaning: String
        let prompt: Prompt
        let parts: [WordPart]
        let reading: String
        @DefaultZeroNumber var difficulty: Double
    }

    struct StrokeOrder: Decodable, Hashable, Sendable {
        let shownOrder: [Int]
        let swappedStrokes: [Int]
    }

    struct Pairing: Decodable, Hashable, Sendable {
        let pairs: [MatchingPair]
        let leftOrder: [String]
        let rightOrder: [String]
        @DefaultFalse var leftIsMarkup: Bool
        @DefaultFalse var showsReadings: Bool
        @DefaultFalse var rightIsJapanese: Bool
    }

    struct Tiles: Decodable, Hashable, Sendable {
        let prompt: Prompt
        let tiles: [String]
        let solution: [String]
        let orderMatters: Bool
        @DefaultFalse var showsComponentNames: Bool
    }

    struct CardRecall: Decodable, Hashable, Sendable {
        let rows: [String]
    }

    struct Proofreading: Decodable, Hashable, Sendable {
        let rows: [ProofreadingRow]
        let falseRow: String?
        let correctText: String
    }

    struct Passage: Decodable, Hashable, Sendable {
        let lines: [PassageLine]
        let goals: [PassageGoal]
    }

    struct WordSprint: Decodable, Hashable, Sendable {
        let goalCount: Int
        let timeLimitSeconds: Int?
        let acceptedWords: [SprintWord]
    }

    enum Kind: Hashable, Sendable {
        case choice(Choice)
        case selection(Selection)
        case typing(Typing)
        case drawing(Drawing)
        case wordDrawing(WordDrawing)
        case strokeOrder(StrokeOrder)
        case pairing(Pairing)
        case tiles(Tiles)
        case cardRecall(CardRecall)
        case proofreading(Proofreading)
        case passage(Passage)
        case wordSprint(WordSprint)
    }

    let basics: QuestionBasics
    let kind: Kind

    var symbol: String { basics.symbol }
    var instruction: String { basics.instruction }

    private enum CodingKeys: String, CodingKey { case kind }

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        let kindName = try container.decode(String.self, forKey: .kind)

        basics = try QuestionBasics(from: decoder)
        kind = try Self.decodeKind(named: kindName, from: decoder)
    }

    private static func decodeKind(named kindName: String, from decoder: Decoder) throws -> Kind {
        switch kindName {
        case "choice": return .choice(try Choice(from: decoder))
        case "selection": return .selection(try Selection(from: decoder))
        case "typing": return .typing(try Typing(from: decoder))
        case "drawing": return .drawing(try Drawing(from: decoder))
        case "word-drawing": return .wordDrawing(try WordDrawing(from: decoder))
        case "stroke-order": return .strokeOrder(try StrokeOrder(from: decoder))
        case "pairing": return .pairing(try Pairing(from: decoder))
        case "tiles": return .tiles(try Tiles(from: decoder))
        case "card-recall": return .cardRecall(try CardRecall(from: decoder))
        case "proofreading": return .proofreading(try Proofreading(from: decoder))
        case "passage": return .passage(try Passage(from: decoder))
        case "word-sprint": return .wordSprint(try WordSprint(from: decoder))
        default:
            let context = DecodingError.Context(codingPath: decoder.codingPath, debugDescription: "Unknown question kind \(kindName).")
            throw DecodingError.dataCorrupted(context)
        }
    }
}

// Session steps and feedback. See engine/interface/Engine.ts.

struct StepProgress: Decodable, Hashable, Sendable {
    let answeredCount: Int
    let totalCount: Int
    let share: Double
    let label: String
}

struct QuestionDrawing: Decodable, Hashable, Sendable {
    let mode: String
    let tolerance: Double
    let isTraced: Bool
}

struct CategoryResult: Decodable, Hashable, Sendable {
    let category: String
    let name: String
    let rightCount: Int
    let answerCount: Int
}

struct SessionSummary: Decodable, Hashable, Sendable {
    var emptyText: String? = nil
    @DefaultTrue var canContinue: Bool = true
    @DefaultText var accuracyText: String = ""
    @DefaultText var durationText: String = ""
    @DefaultList<String> var missedWords: [String] = []
    @DefaultZero var readableWordCount: Int = 0
    @DefaultFalse var isQuick: Bool = false
    var exam: ExamRecord? = nil
    let isEmpty: Bool
    let title: String
    let text: String
    @DefaultList<String> var newSymbols: [String]
    @DefaultList<String> var newWords: [String]
    @DefaultList<String> var missedSymbols: [String]
    @DefaultList<CategoryResult> var categories: [CategoryResult]
}

/// What comes next in a session: a new character or word, a question, the summary, or nothing.
struct SessionStep: Decodable, Hashable, Sendable {
    var mark: CardMark? = nil
    let kind: String
    let progress: StepProgress?
    /// What a new card is, above it; questions have none.
    let label: String?
    /// The name of a new card, or the one instruction of a question.
    let title: String?
    let card: CardPresentation?
    let word: WordPresentation?
    let exercise: ExerciseInfo?
    let question: Question?
    /// The check and the first counted question can have the same symbol and counter.
    let introductionCheck: String?
    @DefaultFalse var isRetry: Bool
    @DefaultFalse var isExam: Bool
    /// The engine identified one unambiguous target that can be skipped without grading.
    @DefaultFalse var canMarkKnown: Bool = false
    let resources: QuestionResources?
    let drawing: QuestionDrawing?
    let speakNow: String?
    var speakAfterMs: Int? = nil
    let summary: SessionSummary?

    var isIntroduction: Bool { kind == "introduction" }
    var isWordIntroduction: Bool { kind == "word-introduction" }
    var isQuestion: Bool { kind == "question" }
    var isSummary: Bool { kind == "summary" }
}

/// The word or character a question was about, shown after a miss.
struct CorrectAnswer: Decodable, Hashable, Sendable {
    let text: String
    @DefaultText var reading: String
    @DefaultText var meaning: String
    @DefaultText var speech: String
}

struct CharacterResult: Decodable, Hashable, Sendable {
    let symbol: String
    let skill: String
    let score: Double
}

struct Evaluation: Decodable, Hashable, Sendable {
    let score: Double
    @DefaultList<String> var traps: [String]
    @DefaultText var note: String
    @DefaultList<CharacterResult> var characterResults: [CharacterResult]
}

/// How an answer went. The correct answer and the explanation (one line, which may be empty) are for
/// a miss only: after a right answer nothing but the answer itself is shown.
struct Feedback: Decodable, Hashable, Sendable {
    var mark: CardMark? = nil
    @DefaultFalse var hidesMarkedTargets: Bool = false
    @DefaultList<MarkedTarget> var markedTargets: [MarkedTarget] = []
    let score: Double
    let isPassed: Bool
    let correctAnswer: CorrectAnswer
    @DefaultText var explanation: String
    /// Whether "I was right" is offered: after a miss that was typed.
    @DefaultFalse var canBeOverruled: Bool
    let speakNow: String?
    let soundEffect: String?
    let evaluation: Evaluation
    let progress: StepProgress
}


// Drawing

struct DrawingState: Decodable, Hashable, Sendable {
    let symbol: String
    let mode: String
    let tolerance: Double
    let isTraced: Bool
    let strokes: StrokePresentation
    let strokesToDraw: [Int]
    let nextStrokeIndex: Int?
    let showsGrid: Bool
    let showsDirection: Bool
    let canvasSize: String
    let clearsAutomatically: Bool
    /// Only offer a deliberate hint when the engine allows it (never in exams).
    @DefaultTrue var allowsHints: Bool

    var isFreehand: Bool { mode == "when-finished" }
    var isPractice: Bool { mode == "practice" }
}

struct StrokeVerdict: Decodable, Hashable, Sendable {
    let isAccepted: Bool
    let problem: String?
    @DefaultText var message: String
    let hintStrokeIndex: Int?
    let finishedDrawing: JSONValue?
    let drawnCount: Int
    let nextStrokeIndex: Int?
    let isFinished: Bool
}

struct HintResult: Decodable, Hashable, Sendable {
    let hintStrokeIndex: Int?
}

struct FreehandResult: Decodable, Hashable, Sendable {
    let drawing: JSONValue
    let acceptedStrokes: [Bool]
}

struct RestartResult: Decodable, Hashable, Sendable {
    let nextStrokeIndex: Int?
}
