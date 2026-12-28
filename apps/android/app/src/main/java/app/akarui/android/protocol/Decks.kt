package app.akarui.android.protocol

import kotlinx.serialization.Serializable

// The deck library (see engine/interface/commands/decks.ts and the deck commands in spec/ENGINE-PROTOCOL.md).
// A lesson references dictionary entries or characters without duplicating their progress.

/** A deck in the library or among search results. */
@Serializable
data class DeckSummary(
    val id: String,
    val name: String,
    val description: String = "",
    val isCustom: Boolean = false,
    val isKana: Boolean = false,
    val countText: String? = null,
    /** "JLPT N4", "Hiragana · Basic" or "My lesson". */
    val levelName: String = "",
    val count: Int,
    val learnedCount: Int,
    val learningCount: Int,
    /** How many of its kanji are in the study list ("My list"). */
    val studyCount: Int,
    val preview: String = "",
    val script: String = "kanji",
    /** Only present on personal word lessons, so the append menu can show existing membership. */
    val wordIds: List<String> = emptyList(),
    /** In search results: the kanji whose meaning matched. */
    val matches: String = "",
    /** The next new character of the learning plan is in this lesson. */
    val isNext: Boolean = false,
    /** The active Learn lesson, independent of due work or partial completion. */
    val isCurrent: Boolean = false,
    val isMarkedKnown: Boolean = false,
    val state: String = "new",
    val dueCount: Int = 0,
    val actionLabel: String = "Start lesson",
    val difficultSymbols: List<String> = emptyList(),
    /** Static caption on the first lesson in a path topic, not another disclosure level. */
    val topicHeading: String? = null,
    /** The eligible part of the current word lesson. The full library keeps its own address. */
    val pathTurnId: String? = null,
) {
    val isInStudy: Boolean get() = count > 0 && studyCount == count

    /** Use the same address for Peek and details, but always retain [id] for scrolling. */
    val detailId: String get() = pathTurnId ?: id
}

/** A path section, vocabulary topic, JLPT level or kana group. Only path sections can be current. */
@Serializable
data class DeckLevel(
    val level: Int,
    val name: String,
    val description: String = "",
    /** Learned, as Cards counts it, of the level's kanji, each once. */
    val learnedCount: Int? = null,
    val totalCount: Int? = null,
    val decks: List<DeckSummary>,
    val progressText: String? = null,
    val isCurrent: Boolean = false,
)

/** The name of the script and how to enter characters for a lesson in it. */
@Serializable
data class DeckEditorLabels(val label: String, val placeholder: String, val hint: String)

/** Ready-to-display stage or shelf summary. The engine chooses both the cohort and denominator. */
@Serializable
data class LibraryProgress(val label: String, val fraction: Double, val explanation: String)

/** A course-wide lesson count, including shelves that are not currently visible. */
@Serializable
data class OverallCourseProgress(
    val completed: Int,
    val total: Int,
    val percent: Double,
    val label: String,
    val detail: String,
)

/** The answer to decks: the library, or, after a search, what matched. */
@Serializable
data class DeckLibrary(
    val script: String,
    val editor: DeckEditorLabels,
    val overall: OverallCourseProgress,
    val isKana: Boolean = false,
    val search: String = "",
    val progress: LibraryProgress? = null,
    val levels: List<DeckLevel>? = null,
    val custom: List<DeckSummary>? = null,
    val results: List<DeckSummary>? = null,
)

/** A lesson tile. Its symbol can be a combined sound like きゃ. */
@Serializable
data class DeckKanji(
    val symbol: String,
    val meaning: String = "",
    val kunReading: String = "",
    val onReading: String = "",
    /** "new", "learning" or "learned": known kana, or strong kanji. */
    val state: String,
    val starCount: Int = 0,
    val mostStars: Int = 0,
)

/** The answer to deck and to the commands that change one. */
@Serializable
data class DeckDetail(
    val id: String,
    val name: String,
    val script: String,
    val editor: DeckEditorLabels,
    val description: String = "",
    val isCustom: Boolean = false,
    val isKana: Boolean = false,
    val countText: String? = null,
    val count: Int,
    val learnedCount: Int,
    val learningCount: Int,
    val studyCount: Int,
    val kanji: List<DeckKanji>,
    /** Dictionary identities in lesson order; empty for character lessons. */
    val wordIds: List<String> = emptyList(),
    /** Vocabulary to study, or examples using the characters in a character lesson. */
    val words: List<WordPresentation> = emptyList(),
    /** What the stars under each kanji stand for. */
    val starsExplanation: String = "",
    /** Boundaries between a lesson's base row and its related rows. Each combined sound is one tile. */
    val kanaRowLengths: List<Int> = emptyList(),
    val isMarkedKnown: Boolean = false,
    val state: String = "new",
    val dueCount: Int = 0,
    val actionLabel: String = "Start lesson",
    val difficultSymbols: List<String> = emptyList(),
) {
    val isInStudy: Boolean get() = count > 0 && studyCount == count

    /** Includes partial progress in character and word lessons. */
    val hasStarted: Boolean get() = learnedCount + learningCount > 0

    /** Preserve every tile even when reading a lesson from an engine without row boundaries. */
    val kanaRows: List<List<DeckKanji>>
        get() {
            if (kanaRowLengths.any { it <= 0 } || kanaRowLengths.sum() != kanji.size) return listOf(kanji)

            var start = 0
            return kanaRowLengths.map { length ->
                val row = kanji.subList(start, start + length)
                start += length
                row
            }
        }
}
