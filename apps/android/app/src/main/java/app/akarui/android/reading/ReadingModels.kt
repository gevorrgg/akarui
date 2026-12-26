package app.akarui.android.reading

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
data class ReadingForm(val vocabularyId: Int?, val surface: String, val ruby: List<Ruby>, val confidence: Int?)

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
)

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
)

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
