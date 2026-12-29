package app.akarui.android.reading

import org.json.JSONObject

/**
 * AKARUI's reading levels, the same numbers as kanji levels with 6 for kana only. These are AKARUI's
 * estimates (or the level a text was written for), never an official JLPT classification.
 */
enum class ReadingLevel(val raw: Int, val label: String) {
    Beginner(6, "Beginner"),
    N5(5, "N5"),
    N4(4, "N4"),
    N3(3, "N3"),
    N2(2, "N2"),
    N1(1, "N1"),
    Advanced(0, "Advanced");

    /** 0 for the easiest, 6 for the hardest: for distances and ordering. */
    val step: Int get() = ordinal

    companion object {
        fun fromRaw(raw: Int?): ReadingLevel? = entries.firstOrNull { it.raw == raw }
        fun fromStep(step: Int): ReadingLevel = entries[step.coerceIn(0, entries.size - 1)]
    }
}

/** One text in a list: everything shown without opening it. */
@kotlinx.serialization.Serializable
data class ReadingTextSummary(
    val id: Int,
    val uid: String,
    val title: String,
    val subtitle: String?,
    val titleEnglish: String?,
    val author: String,
    val origin: String,
    val level: ReadingLevel,
    val assignedLevel: ReadingLevel?,
    val difficulty: Double,
    val characters: Int,
    val readingMinutes: Int,
    val uniqueKanji: Int,
    val primaryCategory: String?,
    val excerpt: String,
    /** Level of the optional reading aid. The original level and profile never change. */
    val hiraganaLevel: ReadingLevel? = null,
)

/** Which writing a text may use: any, hiragana alone, or hiragana and katakana without kanji. */
enum class ReadingScript(val raw: String, val label: String, val condition: String?) {
    Any("any", "Any Script", null),
    Hiragana("hiragana", "Hiragana Only", "script = 'hiragana'"),
    Kana("kana", "Hiragana and Katakana", "script IN ('hiragana', 'kana')");

    companion object {
        fun fromRaw(raw: String?): ReadingScript = entries.firstOrNull { it.raw == raw } ?: Any
    }
}

/** What the library list shows: a search, a level, a category, a script. */
data class ReadingFilter(
    val search: String = "",
    val level: ReadingLevel? = null,
    val category: String? = null,
    val script: ReadingScript = ReadingScript.Any,
)

data class ReadingCategory(val id: String, val name: String, val textCount: Int)

/** Where a text comes from and under which terms, as the pack records it. */
data class ReadingProvenance(
    val sourceName: String,
    val sourceUrl: String,
    val textUrl: String,
    val licence: String,
    val attribution: String,
    val origin: String,
    val publication: Map<String, String>,
    val processingNotes: List<String>,
    val importedAt: String,
    val difficultyNote: String,
)

/** Furigana over part of a piece: offsets in UTF-16 units within the piece. */
data class Ruby(val offset: Int, val length: Int, val reading: String, val isFromSource: Boolean = false)

/** A word as it is written in one place, with its own furigana. */
data class ReadingForm(val vocabularyId: Int?, val surface: String, val ruby: List<Ruby>, val confidence: Int?,
    val pronunciation: String? = null, val romaji: String? = null, val meaning: String? = null,
)

data class ReadingVocabulary(
    val id: Int,
    val lemma: String,
    val reading: String?,
    val partOfSpeech: String,
    val gloss: String?,
    val isAkaruiWord: Boolean,
    val isCommon: Boolean,
    val kanji: List<String>,
)

/** One piece of a paragraph as the reader draws it: a word (or punctuation) and its furigana. */
data class ReadingPiece(
    val id: Int,
    val text: String,
    val ruby: List<Ruby>,
    val vocabularyId: Int?,
    val kanji: List<String>,
    val start: Int = 0,
    val form: ReadingForm? = null,
    /** Selection, practice and marks remain in the coordinates and spelling of the source. */
    val originalText: String = text,
) {
    val end: Int get() = start + originalText.length
}

data class ReadingParagraph(val id: Int, val isHeading: Boolean, val pieces: List<ReadingPiece>) {
    val isBlank: Boolean get() = pieces.isEmpty()
}

/** An opened text: its paragraphs in pieces, ready to draw. */
data class ReadingDocument(
    val summary: ReadingTextSummary,
    val paragraphs: List<ReadingParagraph>,
    val sentenceCount: Int,
    val provenance: ReadingProvenance,
    val keywords: List<String>,
    val categories: List<String>,
    val translation: String?,
    val passages: ReadingPassages = ReadingPassages(),
    val originalSummary: ReadingTextSummary = summary,
) {
    /** Apply the shared builder's words, never substitute kanji locally. Original spans
     * remain intact even when a two-character word expands to five kana. */
    fun inHiragana(title: String, excerpt: String, minutes: Int, projection: String): ReadingDocument {
        val spellings = JSONObject(projection)
        val replacements = mutableListOf<ReadingPiece>()
        val displayed = paragraphs.map { paragraph ->
            paragraph.copy(pieces = paragraph.pieces.map { piece ->
                val replacement = spellings.optJSONObject(piece.start.toString())
                if (replacement == null) {
                    piece.copy(ruby = emptyList())
                } else {
                    val spelling = replacement.getString("text")
                    val original = piece.form ?: ReadingForm(piece.vocabularyId, piece.text, emptyList(), null)
                    val form = original.copy(pronunciation = spelling, romaji = replacement.getString("romaji"))
                    piece.copy(text = spelling, form = form, ruby = emptyList()).also { replacements.add(it) }
                }
            })
        }
        check(replacements.size == spellings.length()) { "The hiragana edition does not match this text." }
        return copy(
            summary = summary.copy(title = title, subtitle = null, excerpt = excerpt, readingMinutes = minutes),
            paragraphs = displayed,
            passages = passages.displaying(replacements),
        )
    }
}

/** What the learner knows, from the engine (`reading.profile`). */
data class ReaderProfile(val strengths: Map<String, Double>, val strongStrength: Double, val knownWords: Set<String> = emptySet()) {
    fun isStrong(symbol: String): Boolean = (strengths[symbol] ?: 0.0) >= strongStrength

    /** 1 for a learned kanji, a share of that while it is being learned, 0 for one never met. */
    fun familiarity(symbol: String): Double {
        val strength = strengths[symbol] ?: return 0.0
        return if (strength >= strongStrength) 1.0 else 0.4 + 0.6 * strength / strongStrength
    }

    val strongKanjiCount: Int by lazy {
        strengths.count { (symbol, strength) -> strength >= strongStrength && isKanji(symbol.codePointAt(0)) }
    }

    companion object {
        val Empty = ReaderProfile(emptyMap(), 0.8)

        fun isKanji(codePoint: Int): Boolean =
            codePoint in 0x4E00..0x9FFF || codePoint in 0x3400..0x4DBF || codePoint in 0xF900..0xFAFF || codePoint in 0x20000..0x3134F

        /** The distinct kanji of a text, in order. */
        fun kanjiIn(text: String): List<String> {
            val found = LinkedHashSet<String>()
            var index = 0
            while (index < text.length) {
                val codePoint = text.codePointAt(index)
                if (isKanji(codePoint)) found.add(String(Character.toChars(codePoint)))
                index += Character.charCount(codePoint)
            }
            return found.toList()
        }
    }
}
