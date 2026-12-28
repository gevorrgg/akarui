package app.akarui.android.widget

import kotlinx.serialization.Serializable

/** Symbols are opaque engine identifiers: in particular, きゃ is not two positions. */
@Serializable
internal data class WidgetSource(val id: String, val name: String, val symbols: List<String>, val words: Boolean = false)

@Serializable
internal data class WidgetAnswer(
    val reading: String = "",
    val meaning: String = "",
    val on: List<String> = emptyList(),
    val kun: List<String> = emptyList(),
) {
    val text: String get() = listOf(reading, meaning).filter(String::isNotBlank).joinToString(" · ")

    /** For a word already spelled entirely in kana, the face supplies its reading. */
    fun below(spelling: String): String = if (reading == spelling) meaning else text

    /** The catalogue supplies order and spelling. Only the available room limits secondary readings.
     * Old snapshots and vocabulary retain their whole-word reading, even for one kanji. */
    fun presentation(spelling: String, word: Boolean, wide: Boolean, revealed: Boolean): WidgetPresentation {
        if (!revealed) return WidgetPresentation()
        if (word || (on.isEmpty() && kun.isEmpty())) {
            return WidgetPresentation(meaning, reading.takeUnless { it == spelling }.orEmpty())
        }
        fun line(title: String, readings: List<String>): String? {
            if (readings.isEmpty()) return null
            val alternatives = readings.take(2).joinToString("、")
            val label = if (wide && alternatives.length <= 7) alternatives else readings.first()
            // A non-breaking space keeps the short label attached to the first syllable.
            return title + "\u00a0" + label
        }
        val readings = listOfNotNull(line("On", on), line("Kun", kun))
        val separator = if (!wide && readings.sumOf { it.length } > 12) "\n" else "   "
        val spoken = listOfNotNull(meaning.ifBlank { null }, line("On’yomi", on), line("Kun’yomi", kun))
        return WidgetPresentation(meaning, readings.joinToString(separator), spoken.joinToString(", "))
    }
}

/** Hidden faces deliberately have no answer text, including accessibility descriptions. */
internal data class WidgetPresentation(
    val meaning: String = "",
    val readings: String = "",
    val spoken: String = listOf(meaning, readings).filter(String::isNotBlank).joinToString(", "),
)

/** The private snapshot supplies only the words needed by actual collections. A one-character
 * word must never fall back to the character's reading or definition in the bundled table. */
@Serializable
internal data class WidgetDecks(
    val version: Int,
    val sources: List<WidgetSource>,
    val cards: Map<String, WidgetAnswer> = emptyMap(),
    val wordCards: Map<String, WidgetAnswer> = emptyMap(),
) {
    init { require(version == 1) { "Unsupported widget snapshot" } }

    fun answersFor(source: WidgetSource): Map<String, WidgetAnswer> = if (source.words) wordCards else cards
}

internal enum class DeckAction { BACK, NEXT, REVEAL }

/**
 * Only this small cursor is stored per appWidgetId. It never represents an answer to a study
 * question. The revision distinguishes a tap on a swiped page from queued taps on an old frame.
 */
@Serializable
internal data class DeckCursor(
    val sourceId: String,
    val answerByDefault: Boolean = false,
    val minutes: Int = 0,
    val symbol: String? = null,
    val position: Int = 0,
    val answerShown: Boolean = answerByDefault,
    val nextChange: Long = 0,
    val revision: Long = 0,
) {
    /** Preserve an existing symbol across reordering. If removed, prefer its next surviving neighbour. */
    fun reconcile(source: WidgetSource?, previous: WidgetSource? = null): DeckCursor {
        val symbols = source?.symbols.orEmpty()
        if (symbols.isEmpty()) return copy(symbol = null, position = 0, answerShown = answerByDefault)
        val current = symbols.indexOf(symbol)
        if (current >= 0) return copy(position = current)

        val original = previous?.symbols.orEmpty()
        val start = original.indexOf(symbol)
        if (start >= 0) {
            val survivors = symbols.toHashSet()
            for (offset in 1 until original.size) {
                val candidate = original[(start + offset) % original.size]
                if (candidate in survivors) return at(symbols, symbols.indexOf(candidate))
            }
        }
        return at(symbols, position % symbols.size)
    }

    private fun at(symbols: List<String>, index: Int): DeckCursor =
        copy(symbol = symbols[index], position = index, answerShown = answerByDefault)

    /** A StackView gesture is local to the launcher. Its visible child's intent supplies the anchor. */
    fun act(source: WidgetSource, action: DeckAction, visibleSymbol: String?, renderedRevision: Long): DeckCursor {
        if (source.symbols.isEmpty()) return reconcile(source)
        val index = source.symbols.indexOf(visibleSymbol)
        val anchor = if (renderedRevision == revision && index >= 0 && visibleSymbol != symbol) {
            at(source.symbols, index)
        } else {
            reconcile(source)
        }
        val size = source.symbols.size
        return when {
            action == DeckAction.REVEAL -> anchor.copy(answerShown = !anchor.answerShown)
            size == 1 -> anchor
            action == DeckAction.NEXT -> at(source.symbols, (anchor.position + 1) % size)
            else -> at(source.symbols, (anchor.position + size - 1) % size)
        }
    }

    /** A late, inexact alarm advances once, not through every missed interval. */
    fun schedule(source: WidgetSource?, now: Long, restart: Boolean): DeckCursor {
        if (minutes <= 0 || source == null || source.symbols.size < 2) return copy(nextChange = 0)
        if (!restart && nextChange > now) return this
        val due = !restart && nextChange != 0L
        val updated = if (due) act(source, DeckAction.NEXT, symbol, revision) else this
        return updated.copy(nextChange = now + minutes * 60_000L)
    }
}

/**
 * RemoteCollectionItems is sent in a bounded Binder transaction. Each arrow or reveal re-anchors
 * the swipe window. A large JLPT level is still fully reachable in each direction.
 */
internal fun swipeWindow(size: Int, position: Int): IntRange {
    val capacity = 105
    if (size <= capacity) return 0 until size
    val start = (position - capacity / 2).coerceIn(0, size - capacity)
    return start until start + capacity
}
