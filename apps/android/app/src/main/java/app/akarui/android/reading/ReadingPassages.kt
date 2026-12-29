package app.akarui.android.reading

/** Absolute UTF-16 offsets are independent of layout, line wrapping and visible ruby. */
data class PassageTranslation(val range: IntRange, val translation: String, val sentence: Boolean)

data class PassageSelection(val anchor: IntRange, val range: IntRange) {
    fun through(piece: ReadingPiece) = copy(range = minOf(anchor.first, piece.start) until maxOf(anchor.last + 1, piece.end))
    fun includes(piece: ReadingPiece) = piece.start <= range.last && piece.end > range.first
}

/** Boundaries of this edition, never a substring search (identical quotes can mean different things). */
class ReadingPassages(
    private val body: String = "",
    private val sentences: List<IntRange> = emptyList(),
    private val translations: List<PassageTranslation> = emptyList(),
    private val replacements: List<ReadingPiece> = emptyList(),
) {
    fun select(piece: ReadingPiece): PassageSelection {
        val anchor = piece.start until piece.end
        val sentence = sentences.firstOrNull { piece.start in it } ?: anchor
        return PassageSelection(anchor, sentence)
    }

    fun displaying(pieces: List<ReadingPiece>) = ReadingPassages(body, sentences, translations, pieces)

    /** Render the selected quote in the same script, but match English on the original offsets. */
    fun excerpt(selection: PassageSelection): String = buildString {
        var position = selection.range.first
        val end = selection.range.last + 1
        for (piece in replacements) {
            if (piece.start >= end) break
            if (piece.start < position || piece.end > end) continue
            append(body, position, piece.start)
            append(piece.text)
            position = piece.end
        }
        append(body, position, end)
    }

    /** Only exact phrases or complete consecutive sentences are safe to join. */
    fun translation(selection: PassageSelection): String? {
        val range = selection.range
        val start = range.firstOrNull { body[it].isLetterOrDigit() } ?: return null
        val end = range.last { body[it].isLetterOrDigit() }
        translations.firstOrNull { it.range == start..end }?.let { return it.translation }
        val sentences = translations.filter { it.sentence && it.range.first >= start && it.range.last <= end }
        if (sentences.firstOrNull()?.range?.first != start || sentences.lastOrNull()?.range?.last != end) return null
        if (sentences.zipWithNext().any { (left, right) ->
                body.substring(left.range.last + 1, right.range.first).any { it.isLetterOrDigit() }
            }) return null
        return sentences.joinToString(" ") { it.translation }
    }
}
