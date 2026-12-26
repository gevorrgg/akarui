package app.akarui.android.protocol

import kotlinx.serialization.Serializable

// The deck library (see engine/interface/commands/decks.ts and the deck commands in spec/ENGINE-PROTOCOL.md).
// A deck is only a list of characters: their progress is the same wherever they appear.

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
    /** In search results: the kanji whose meaning matched. */
    val matches: String = "",
    /** The next new character of the learning plan is in this lesson. */
    val isNext: Boolean = false,
    val state: String = "new",
    val dueCount: Int = 0,
    val actionLabel: String = "Start lesson",
    val difficultSymbols: List<String> = emptyList(),
) {
    val isInStudy: Boolean get() = count > 0 && studyCount == count
}

/** One JLPT level or kana group of the library, with its lessons. */
@Serializable
data class DeckLevel(
    val level: Int,
    val name: String,
    val description: String = "",
    /** Learned, as Cards counts it, of the level's kanji, each once. */
    val learnedCount: Int? = null,
    val totalCount: Int? = null,
    val decks: List<DeckSummary>,
)

/** The name of the script and how to enter characters for a lesson in it. */
@Serializable
data class DeckEditorLabels(val label: String, val placeholder: String, val hint: String)

/** The answer to decks: the library, or, after a search, what matched. */
@Serializable
data class DeckLibrary(
    val script: String,
    val editor: DeckEditorLabels,
    val isKana: Boolean = false,
    val search: String = "",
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
    /** Common words that use its kanji. */
    val words: List<WordPresentation> = emptyList(),
    /** What the stars under each kanji stand for. */
    val starsExplanation: String = "",
    /** Boundaries between a lesson's base row and its related rows. Each combined sound is one tile. */
    val kanaRowLengths: List<Int> = emptyList(),
    val state: String = "new",
    val dueCount: Int = 0,
    val actionLabel: String = "Start lesson",
    val difficultSymbols: List<String> = emptyList(),
) {
    val isInStudy: Boolean get() = count > 0 && studyCount == count

    /** Some of its kanji are being learned or learned, so some of them have an outline. */
    val hasStartedKanji: Boolean get() = learnedCount + learningCount > 0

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
