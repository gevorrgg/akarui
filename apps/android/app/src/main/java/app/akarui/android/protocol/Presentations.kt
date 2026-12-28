package app.akarui.android.protocol

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement

// What the engine sends to draw cards, readings, words and strokes. See engine/interface/presentation.ts.

@Serializable
data class Choice(val value: JsonElement, val label: String) {
    /** The value as text, as buttons and lists compare it. */
    val valueText: String
        get() = value.toString().trim('"')
}

@Serializable
data class ReadingPresentation(
    val kind: String,
    val label: String,
    val stem: String,
    val okurigana: String = "",
    val spoken: String,
    val romaji: String = "",
    val isRare: Boolean = false,
)

@Serializable
data class FuriganaSegment(val text: String, val reading: String? = null, val isTarget: Boolean = false)

@Serializable
data class ExampleSentence(val segments: List<FuriganaSegment>, val translation: String)

@Serializable
data class WordSkill(val name: String, val state: String)

@Serializable
data class WordPresentation(
    val text: String,
    val reading: String,
    val meaning: String,
    val segments: List<FuriganaSegment> = emptyList(),
    val example: ExampleSentence? = null,
    val kanji: List<WordKanji> = emptyList(),
    val skills: List<WordSkill> = emptyList(),
    val strength: Double? = null,
    val meanings: List<String> = emptyList(),
    val mark: MarkState? = null,
)

@Serializable
data class KanaPresentation(val romaji: String)

@Serializable
data class CardPresentation(
    val symbol: String,
    val script: String,
    val meaning: String,
    val readings: List<ReadingPresentation> = emptyList(),
    val showsMeaning: Boolean = true,
    val showsReadings: Boolean = true,
    val showsRomaji: Boolean = false,
    val kana: KanaPresentation? = null,
    val words: List<WordPresentation> = emptyList(),
    val mainSound: String = "",
    val strokeCount: Int = 0,
    val facts: String = "",
    /** Only where the card is there to be learned from, and only for some simple kanji. */
    val picture: PicturePresentation? = null,
    /** Only where the card is there to be learned from, and only for kanji made of simpler parts. */
    val breakdown: KanjiBreakdown? = null,
) {
    val isKanji: Boolean
        get() = script == "kanji"
}

/** A simpler character or radical inside a kanji. The name may be empty. */
@Serializable
data class KanjiPartName(val symbol: String, val name: String)

/** The simpler parts a kanji is made of, and a line that joins them, which may be empty. */
@Serializable
data class KanjiBreakdown(val parts: List<KanjiPartName>, val explanation: String)

/** One shape of a picture, in the 109 by 109 box of KanjiVG: filled and outlined, or only a line. */
@Serializable
data class PictureShape(val path: String, val isFilled: Boolean)

/** A drawing that helps to remember a kanji: its shapes in order, then the strokes of the kanji on top. */
@Serializable
data class PicturePresentation(val hint: String, val shapes: List<PictureShape>, val strokes: List<String>)

/** The stars of a character, one for each thing the learner can do with it, and what comes next. */
@Serializable
data class Mastery(val starCount: Int, val mostStars: Int, val description: String)

@Serializable
data class StrokePoint(val x: Double, val y: Double)

@Serializable
data class StrokePresentation(
    val symbol: String,
    val paths: List<String>,
    val points: List<List<StrokePoint>>,
    val numberPositions: List<StrokePoint> = emptyList(),
)

@Serializable
data class QuestionResources(
    val cards: Map<String, CardPresentation> = emptyMap(),
    val words: Map<String, WordPresentation> = emptyMap(),
    val strokes: Map<String, StrokePresentation> = emptyMap(),
    val componentNames: Map<String, String> = emptyMap(),
)

// Home

@Serializable
data class ProfileSummary(val id: String, val name: String, val description: String, val isBuiltIn: Boolean = false)

@Serializable
data class TodaySummary(val answerCount: Int, val learnedCount: Int, val activeMilliseconds: Double, val text: String)

@Serializable
data class DaySquare(
    val key: String,
    val shade: Int,
    val answerCount: Int,
    val description: String,
    /** A day of the first or last week of a calendar year that falls outside it: left as a gap. */
    val isOutside: Boolean = false,
)

@Serializable
data class ActivitySquares(
    val weeks: List<List<DaySquare>>,
    val monthLabels: List<String> = emptyList(),
    val streakDays: Int,
    val streakText: String,
)

/** The offer to mark a whole alphabet as known, with the question to confirm it. */
@Serializable
data class KanaToConfirm(val script: String, val buttonLabel: String, val title: String, val question: String, val confirmLabel: String)

/** The remaining steps in the engine's automatic course. */
@Serializable
data class AutomaticRoute(val description: String)

@Serializable
data class HomeState(
    val script: String,
    val scripts: List<Choice>,
    val nextSymbol: String,
    val nextWordId: String? = null,
    val dueCount: Int,
    val newCount: Int,
    val workText: String,
    val profile: ProfileSummary,
    val hasReachedLimit: Boolean,
    val limitText: String,
    val today: TodaySummary,
    val activity: ActivitySquares,
    val hasStarted: Boolean,
    val practiceOnly: Boolean = false,
    val canStartSession: Boolean = true,
    val lessonName: String = "",
    val lessonPreview: String = "",
    val lessonProgress: Double = 0.0,
    val sessionText: String = "",
    val goalText: String = "",
    val goalProgress: Double = 0.0,
    val streakText: String = "",
    val quickPractice: List<Practice> = emptyList(),
    val quickPracticeLibrary: PracticeLibrary = PracticeLibrary(quickPractice, quickPractice),
    val automaticRoute: AutomaticRoute? = null,
    val kanaToConfirm: KanaToConfirm? = null,
)

// One character

@Serializable
data class ReadingChoice(val reading: ReadingPresentation, val isChosen: Boolean) {
    /** How the engine stores a reading: the okurigana after a dot. */
    val storedForm: String
        get() = if (reading.okurigana.isEmpty()) reading.stem else "${reading.stem}.${reading.okurigana}"
}

@Serializable
data class SkillPresentation(val skill: String, val name: String, val strength: Double, val nextReview: String, val nextReviewAt: Double? = null)

@Serializable
data class CharacterDetail(
    val card: CardPresentation,
    val strokes: StrokePresentation,
    val onReadingChoices: List<ReadingChoice> = emptyList(),
    val kunReadingChoices: List<ReadingChoice> = emptyList(),
    val words: List<WordPresentation> = emptyList(),
    val isIntroduced: Boolean,
    /** Nothing before the character was met. */
    val mastery: Mastery? = null,
    val isListed: Boolean,
    val mark: MarkState? = null,
    val skills: List<SkillPresentation> = emptyList(),
    val note: String = "",
)

/** A card on the page of difficult cards. [missText] says how often it was missed, or nothing. */
@Serializable
data class DifficultCard(val symbol: String, val meaning: String, val missText: String = "", val mark: MarkState? = null)

/** The cards marked "Repeat more often", and those the learner often misses without a mark. */
@Serializable
data class RepeatsState(
    val marked: List<DifficultCard>,
    val suggested: List<DifficultCard>,
    val confused: List<ConfusedPair> = emptyList(),
    val practiceSymbols: List<String> = emptyList(),
)

@Serializable
data class CharacterTile(val symbol: String, val isIntroduced: Boolean, val strength: Double)

/** One row of the kana chart, with only the sounds that match the current filter. */
@Serializable
data class KanaRow(val name: String, val groupName: String, val symbols: List<String>)

@Serializable
data class BrowseState(
    val script: String,
    val level: Int,
    val filter: String,
    val search: String,
    val levels: List<Choice>,
    val filters: List<Choice>,
    val countText: String,
    val tiles: List<CharacterTile>,
    val savedOnly: Boolean = false,
    val entries: List<CollectionEntry> = emptyList(),
    val matchedCount: Int = tiles.size,
    val emptyText: String = "",
    /** "0 of 79 learned", as on the other platforms; absent from older engines. */
    val learnedCount: Int? = null,
    val totalCount: Int? = null,
    /** Absent for kanji and for searches, whose results can span scripts. */
    val kanaRows: List<KanaRow>? = null,
    val lastExamText: String = "",
)

// Statistics

@Serializable
data class StatisticsTotals(
    val timeText: String,
    val learnedCount: Int,
    val startedCount: Int,
    val reviewCount: Int,
    val retention: Double? = null,
    val retentionText: String,
    val accuracy: Double? = null,
    val accuracyText: String,
)

@Serializable
data class ChartBar(val key: String, val title: String, val axisLabel: String, val value: Double, val valueText: String)

@Serializable
data class ActivityChart(
    val metric: String,
    val range: String,
    /** The last day the bars reach ("2026-12-23"), and whether that is today. */
    val endKey: String? = null,
    val isLatest: Boolean? = null,
    val bars: List<ChartBar>,
    val scaleTop: Double,
    val scaleTopText: String,
    val totalText: String,
    val caption: String,
)

@Serializable
data class LevelProgress(val name: String, val learnedCount: Int, val startedCount: Int, val totalCount: Int)

@Serializable
data class ForecastDay(val label: String, val count: Int)

@Serializable
data class SkillStrength(val skill: String, val name: String, val strength: Double, val quickId: String = "")

@Serializable
data class DifficultCharacter(val symbol: String, val missCount: Int, val weakestSkill: String)

@Serializable
data class TrapCount(val trap: String, val name: String, val advice: String, val count: Int)

@Serializable
data class StatisticsCoverage(
    val learnedCharacterCount: Int,
    val characterCount: Int,
    val readableWordCount: Int,
    val wordCount: Int,
)

@Serializable
data class StatisticsState(
    val coverage: StatisticsCoverage? = null,
    val totals: StatisticsTotals,
    val activity: ActivitySquares,
    /** The years with any study in them and this year, newest first: what the squares can show. */
    val activityYears: List<Int> = emptyList(),
    val chart: ActivityChart,
    val levels: List<LevelProgress> = emptyList(),
    val forecast: List<ForecastDay> = emptyList(),
    val skills: List<SkillStrength> = emptyList(),
    val difficultCharacters: List<DifficultCharacter> = emptyList(),
    val traps: List<TrapCount> = emptyList(),
    val streakText: String = "",
    val knownWordCount: Int = 0,
    val examHistory: List<ExamRecord> = emptyList(),
)

// Settings, profiles and data

@Serializable
data class SettingControl(
    val type: String,
    val choices: List<Choice>? = null,
    val atLeastOne: Boolean? = null,
    val minimum: Double? = null,
    val maximum: Double? = null,
    val step: Double? = null,
    val format: String? = null,
    val recommended: Double? = null,
)

@Serializable
data class SettingDescription(val group: String, val key: String, val title: String, val description: String = "", val control: SettingControl)

@Serializable
data class SettingsSection(
    val id: String,
    val title: String,
    val explanation: String = "",
    /** "application" (the Settings page) or "learning" (all sessions, on the Exercises page). */
    val scope: String = "learning",
    val settings: List<SettingDescription>,
) {
    val isForLearning: Boolean
        get() = scope == "learning"
}

@Serializable
data class ProfilesState(val activeProfileId: String, val profiles: List<ProfileSummary>)

@Serializable
data class ExerciseInfo(
    val id: String,
    val name: String,
    val category: String,
    val categoryName: String,
    val description: String = "",
    val trains: String = "",
    val answerMode: String = "",
    val cognitiveLoad: Double = 0.0,
    val needsAudio: Boolean = false,
    val isAvailable: Boolean? = null,
    /** Whether it can be asked with the chosen script (kana or kanji). */
    val suitsScript: Boolean = true,
    /** False when it needs a voice the device does not have. */
    val canBeHeard: Boolean = true,
    /** "like", "dislike" or "neutral": liked ones come more often in mixed sessions. */
    val preference: String = "neutral",
    /** Whether it is part of the learning plan for the chosen script; the others are extra. */
    val isCore: Boolean = false,
)

@Serializable
data class BackupExport(val fileName: String, val text: String, val characterCount: Int)

@Serializable
data class BackupInspection(val characterCount: Int, val reviewCount: Int, val exportedAt: String, val question: String)

@Serializable
data class SyncResult(
    val hasChanges: Boolean,
    val addedReviewCount: Int,
    val updatedCharacterCount: Int,
    val unreadableFileCount: Int,
    val deviceFileText: String,
    val home: HomeState,
)

@Serializable
data class TypedText(val kana: String = "", val reading: String = "")
