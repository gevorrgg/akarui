package app.akarui.android.protocol

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement

// Questions and prompts, as the exercises generate them. See engine/questions/types.ts.

/** What a question shows: a card, a word, a sentence, a sound… */
@Serializable
sealed class Prompt {
    @Serializable
    @SerialName("card")
    data class Card(val symbol: String, val askedRow: String? = null, val showsRows: Boolean = false) : Prompt()

    @Serializable
    @SerialName("text")
    data class Text(val text: String, val isJapanese: Boolean? = null, val note: String? = null) : Prompt()

    @Serializable
    @SerialName("pair")
    data class Pair(val symbol: String, val text: String) : Prompt()

    @Serializable
    @SerialName("flash")
    data class Flash(val symbol: String, val visibleMilliseconds: Int) : Prompt()

    @Serializable
    @SerialName("audio")
    data class Audio(val speech: String, val wordText: String? = null, val hiddenKanji: String? = null, val note: String? = null) : Prompt()

    @Serializable
    @SerialName("word")
    data class Word(
        val wordText: String,
        val highlight: String? = null,
        val blank: String? = null,
        val asKana: String? = null,
        val showsReading: Boolean? = null,
        val showsKanjiMeanings: Boolean? = null,
        val note: String? = null,
    ) : Prompt()

    @Serializable
    @SerialName("sentence")
    data class Sentence(
        val segments: List<FuriganaSegment>,
        val translation: String,
        val target: String,
        val hidesTranslation: Boolean? = null,
        val note: String? = null,
    ) : Prompt()

    @Serializable
    @SerialName("partial-kanji")
    data class PartialKanji(val symbol: String, val hiddenStrokes: List<Int>, val note: String) : Prompt()

    @Serializable
    @SerialName("family")
    data class Family(val symbol: String, val relatives: List<String>) : Prompt()
}

@Serializable
data class AnswerOption(
    val value: String,
    val label: String,
    val explanation: String? = null,
    val style: String = "text",
    val symbol: String? = null,
    val trap: String? = null,
)

@Serializable
data class WrongKindOfAnswer(val answers: List<String>, val note: String)

@Serializable
data class Pair(val id: String, val symbol: String, val left: String, val right: String)

@Serializable
data class ProofreadingRow(val row: String, val text: String)

@Serializable
data class PassageLine(val segments: List<FuriganaSegment>, val translation: String)

@Serializable
data class PassageGoal(val symbol: String, val meaning: String)

/** One piece of a word to write: a kanji the learner draws, or kana that is already in place. */
@Serializable
data class WordPart(val text: String, val isDrawn: Boolean)

@Serializable
data class SprintWord(val text: String, val reading: String, val meaning: String)

/**
 * One question. Every kind shares the fields at the top; the rest belong to its kind. The views
 * collect an answer in the shape the engine expects (see [Answers]).
 */
@Serializable
sealed class Question {
    abstract val symbol: String
    abstract val skill: String
    abstract val instruction: String
    abstract val speech: String?
    abstract val opensWithSpeech: Boolean?
    abstract val wordText: String?
    abstract val note: String?

    @Serializable
    @SerialName("choice")
    data class Choice(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val prompt: Prompt,
        val options: List<AnswerOption>,
        val solution: String,
        val layout: String = "list",
        val timeLimitSeconds: Int? = null,
        val revealedPrompt: Prompt? = null,
    ) : Question()

    @Serializable
    @SerialName("selection")
    data class Selection(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val prompt: Prompt,
        val options: List<AnswerOption>,
        val solutions: List<String>,
    ) : Question()

    @Serializable
    @SerialName("typing")
    data class Typing(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val prompt: Prompt,
        val input: String,
        val solution: String,
        val alsoAccepted: List<String> = emptyList(),
        val wrongKind: WrongKindOfAnswer? = null,
        val synonyms: List<String>? = null,
    ) : Question()

    @Serializable
    @SerialName("drawing")
    data class Drawing(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val prompt: Prompt,
        val guidance: String,
        val studyMilliseconds: Int? = null,
        val strokesToDraw: List<Int>? = null,
        val difficulty: Double = 0.0,
    ) : Question()

    /** A whole word to write by hand, one kanji after another. The prompt is a sentence with a gap for it. */
    @Serializable
    @SerialName("word-drawing")
    data class WordDrawing(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val meaning: String,
        val prompt: Prompt,
        val parts: List<WordPart>,
        val reading: String,
        val difficulty: Double = 0.0,
    ) : Question()

    @Serializable
    @SerialName("stroke-order")
    data class StrokeOrder(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val shownOrder: List<Int>,
        val swappedStrokes: List<Int>,
    ) : Question()

    @Serializable
    @SerialName("pairing")
    data class Pairing(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val pairs: List<app.akarui.android.protocol.Pair>,
        val leftOrder: List<String>,
        val rightOrder: List<String>,
        val leftIsMarkup: Boolean = false,
        val showsReadings: Boolean = false,
        val rightIsJapanese: Boolean = false,
    ) : Question()

    @Serializable
    @SerialName("tiles")
    data class Tiles(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val prompt: Prompt,
        val tiles: List<String>,
        val solution: List<String>,
        val orderMatters: Boolean,
        val showsComponentNames: Boolean = false,
    ) : Question()

    @Serializable
    @SerialName("card-recall")
    data class CardRecall(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val rows: List<String>,
    ) : Question()

    @Serializable
    @SerialName("proofreading")
    data class Proofreading(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val rows: List<ProofreadingRow>,
        val falseRow: String? = null,
        val correctText: String,
    ) : Question()

    @Serializable
    @SerialName("passage")
    data class Passage(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val lines: List<PassageLine>,
        val goals: List<PassageGoal>,
    ) : Question()

    @Serializable
    @SerialName("word-sprint")
    data class WordSprint(
        override val symbol: String = "",
        override val skill: String = "",
        override val instruction: String = "",
        override val speech: String? = null,
        override val opensWithSpeech: Boolean? = null,
        override val wordText: String? = null,
        override val note: String? = null,
        val goalCount: Int,
        val timeLimitSeconds: Int? = null,
        val acceptedWords: List<SprintWord>,
    ) : Question()
}

// Session steps and feedback. See engine/interface/Engine.ts.

@Serializable
data class StepProgress(val answeredCount: Int, val totalCount: Int, val share: Double, val label: String)

@Serializable
data class QuestionDrawing(val mode: String, val tolerance: Double, val isTraced: Boolean)

@Serializable
data class CategoryResult(val category: String, val name: String, val rightCount: Int, val answerCount: Int)

@Serializable
data class SessionSummary(
    val canContinue: Boolean = true,
    val isEmpty: Boolean,
    val title: String,
    val text: String,
    val newSymbols: List<String> = emptyList(),
    val newWords: List<String> = emptyList(),
    val missedSymbols: List<String> = emptyList(),
    val categories: List<CategoryResult> = emptyList(),
    val accuracyText: String = "",
    val durationText: String = "",
    val readableWordCount: Int = 0,
    val missedWords: List<String> = emptyList(),
    val isQuick: Boolean = false,
    val exam: ExamRecord? = null,
    val emptyText: String = "",
)

/** What comes next in a session: a new character or word, a question, the summary, or nothing. */
@Serializable
data class SessionStep(
    val kind: String,
    val progress: StepProgress? = null,
    /** What a new card is, above it; questions have none. */
    val label: String? = null,
    /** The name of a new card, or the one instruction of a question. */
    val title: String? = null,
    val card: CardPresentation? = null,
    val word: WordPresentation? = null,
    val exercise: ExerciseInfo? = null,
    val question: Question? = null,
    val isRetry: Boolean = false,
    val isExam: Boolean = false,
    val introductionCheck: String? = null,
    val resources: QuestionResources? = null,
    val drawing: QuestionDrawing? = null,
    val speakNow: String? = null,
    val speakAfterMs: Long? = null,
    val summary: SessionSummary? = null,
    val mark: MarkState? = null,
    /** The engine identified one unambiguous target that can be skipped without grading. */
    val canMarkKnown: Boolean = false,
) {
    val isIntroduction: Boolean get() = kind == "introduction"
    val isWordIntroduction: Boolean get() = kind == "word-introduction"
    val isQuestion: Boolean get() = kind == "question"
    val isSummary: Boolean get() = kind == "summary"
}

/** The word or character a question was about, shown after a miss. */
@Serializable
data class CorrectAnswer(val text: String, val reading: String = "", val meaning: String = "", val speech: String = "")

@Serializable
data class CharacterResult(val symbol: String, val skill: String, val score: Double)

@Serializable
data class Evaluation(val score: Double, val traps: List<String> = emptyList(), val note: String = "", val characterResults: List<CharacterResult> = emptyList())

/**
 * How an answer went. The correct answer and the explanation (one line, which may be empty) are for
 * a miss only: after a right answer nothing but the answer itself is shown.
 */
@Serializable
data class Feedback(
    val score: Double,
    val isPassed: Boolean,
    val correctAnswer: CorrectAnswer,
    val explanation: String = "",
    val canBeOverruled: Boolean = false,
    val speakNow: String? = null,
    val soundEffect: String? = null,
    val evaluation: Evaluation,
    val progress: StepProgress,
    val mark: MarkState? = null,
    val hidesMarkedTargets: Boolean = false,
    val markedTargets: List<MarkedTarget> = emptyList(),
)

// Drawing

@Serializable
data class DrawingState(
    val symbol: String,
    val mode: String,
    val tolerance: Double,
    val isTraced: Boolean,
    val strokes: StrokePresentation,
    val strokesToDraw: List<Int>,
    val nextStrokeIndex: Int? = null,
    val showsGrid: Boolean,
    val showsDirection: Boolean,
    val canvasSize: String,
    val clearsAutomatically: Boolean,
    /** Exams have no hints; a blank independent attempt can request one explicitly. */
    val allowsHints: Boolean = true,
) {
    val isFreehand: Boolean get() = mode == "when-finished"
    val isPractice: Boolean get() = mode == "practice"
}

@Serializable
data class StrokeVerdict(
    val isAccepted: Boolean,
    val problem: String? = null,
    val message: String = "",
    val hintStrokeIndex: Int? = null,
    val finishedDrawing: JsonElement? = null,
    val drawnCount: Int,
    val nextStrokeIndex: Int? = null,
    val isFinished: Boolean,
)

@Serializable
data class HintResult(val hintStrokeIndex: Int? = null)

@Serializable
data class FreehandResult(val drawing: JsonElement, val acceptedStrokes: List<Boolean>)

@Serializable
data class RestartResult(val nextStrokeIndex: Int? = null)

@Serializable
data class UndoResult(val nextStrokeIndex: Int? = null, val drawnCount: Int)
