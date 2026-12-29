package app.akarui.android.reading

import java.io.ByteArrayOutputStream
import java.util.zip.Inflater

// How a text is stored in the reading pack, and how it is turned into paragraphs of words.
// The pack is written by tools/reading/pipeline/pack.ts; every format here mirrors that file.

/** Raw DEFLATE and unsigned LEB128 numbers, the two encodings of the pack. */
object PackDecoding {
    /** Unpacks raw DEFLATE data (no zlib header); empty data unpacks to nothing. */
    fun inflate(data: ByteArray?): ByteArray {
        if (data == null || data.isEmpty()) {
            return ByteArray(0)
        }

        val inflater = Inflater(true)

        try {
            inflater.setInput(data)
            val output = ByteArrayOutputStream(data.size * 4)
            val buffer = ByteArray(64 * 1024)

            while (!inflater.finished()) {
                val count = inflater.inflate(buffer)
                val isStuck = count == 0 && (inflater.needsInput() || inflater.needsDictionary())

                if (isStuck) {
                    break
                }

                output.write(buffer, 0, count)
            }

            return output.toByteArray()
        } finally {
            inflater.end()
        }
    }

    /**
     * The profiles and postings of the pack: a count N, then N pairs of (gap to the previous id, count).
     * Returns the (id, count) pairs.
     */
    fun counts(compressed: ByteArray?): List<Pair<Int, Int>> {
        val reader = VarintReader(inflate(compressed))
        val total = reader.next()
        val pairs = ArrayList<Pair<Int, Int>>(total)
        var id = 0

        repeat(total) {
            id += reader.next()
            pairs += id to reader.next()
        }

        return pairs
    }
}

/** Reads unsigned LEB128 numbers: seven bits at a time, lowest first, the top bit set on every byte but the last. */
class VarintReader(private val bytes: ByteArray) {
    private var position = 0

    fun next(): Int {
        var value = 0
        var shift = 0

        while (position < bytes.size) {
            val byte = bytes[position].toInt() and 0xFF
            position += 1
            value = value or ((byte and 0x7F) shl shift)

            val isLastByte = byte and 0x80 == 0

            if (isLastByte) {
                break
            }

            shift += 7
        }

        return value
    }
}

/**
 * The structure blob of a text: where its paragraphs, words and the source's own furigana lie in the
 * body. Offsets are UTF-16 units, as Kotlin strings count them.
 */
internal class PackedTextStructure {
    /** A paragraph's length in the body, and whether it is a heading. */
    data class Paragraph(val length: Int, val isHeading: Boolean)

    /** A word of the text, and the dictionary form it was matched to, if any. */
    data class Word(val start: Int, val length: Int, val formId: Int) {
        val end: Int
            get() = start + length

        val hasForm: Boolean
            get() = formId >= 0
    }

    /** Furigana the source itself gives over part of the text; confidence 0 marks it as the source's own reading. */
    data class SourceFurigana(val start: Int, val length: Int, val confidence: Int) {
        val end: Int
            get() = start + length
    }

    val paragraphs = mutableListOf<Paragraph>()
    val sentences = mutableListOf<IntRange>()
    val sentenceCount get() = sentences.size
    val words = mutableListOf<Word>()
    val sourceFurigana = mutableListOf<SourceFurigana>()

    companion object {
        /**
         * Decodes the blob: a version, the paragraphs (length × 2, plus 1 for a heading), the sentences
         * (gap and length), then the words and the source furigana, each as gap from the previous end, length and
         * one more number (form id + 1, or confidence).
         */
        fun decode(data: ByteArray): PackedTextStructure {
            val reader = VarintReader(data)
            val structure = PackedTextStructure()
            reader.next() // The format version.

            repeat(reader.next()) {
                val value = reader.next()
                structure.paragraphs += Paragraph(length = value / 2, isHeading = value % 2 == 1)
            }

            var previousEnd = 0
            repeat(reader.next()) {
                val start = previousEnd + reader.next()
                previousEnd = start + reader.next()
                structure.sentences += start until previousEnd
            }

            previousEnd = 0
            repeat(reader.next()) {
                val start = previousEnd + reader.next()
                val length = reader.next()
                structure.words += Word(start, length, formId = reader.next() - 1)
                previousEnd = start + length
            }

            previousEnd = 0
            repeat(reader.next()) {
                val start = previousEnd + reader.next()
                val length = reader.next()
                structure.sourceFurigana += SourceFurigana(start, length, confidence = reader.next())
                previousEnd = start + length
            }

            return structure
        }
    }
}

/**
 * Splits a text's body into paragraphs of pieces. A piece is a word, except that words under one
 * furigana of the source's own (a number compound, or a reading the source gives over two words) are
 * joined, so that the reading sits over all of them. Text between words becomes pieces of its own.
 *
 * - Parameter sourceReadings: the readings of the source furigana, in the same order.
 * - Parameter forms: the dictionary forms the words were matched to, by form id.
 */
internal class ReadingParagraphBuilder(
    private val bodyText: String,
    private val structure: PackedTextStructure,
    private val sourceReadings: List<String>,
    private val forms: Map<Int, ReadingForm>,
) {
    private val words = structure.words
    private val sourceFurigana = structure.sourceFurigana
    private var wordIndex = 0
    private var furiganaIndex = 0
    private var pieceNumber = 0

    /** Where a piece ends, the word it stands for, and the furigana over it. */
    private data class PieceSpan(val end: Int, val furigana: List<Ruby>)

    fun build(): List<ReadingParagraph> {
        val paragraphs = mutableListOf<ReadingParagraph>()
        var paragraphStart = 0

        for ((paragraphNumber, paragraph) in structure.paragraphs.withIndex()) {
            val paragraphEnd = paragraphStart + paragraph.length
            paragraphs += ReadingParagraph(paragraphNumber, paragraph.isHeading, piecesBetween(paragraphStart, paragraphEnd))
            // Paragraphs are separated by one line break in the body.
            paragraphStart = paragraphEnd + 1
        }

        return paragraphs
    }

    private fun piecesBetween(paragraphStart: Int, paragraphEnd: Int): List<ReadingPiece> {
        val pieces = mutableListOf<ReadingPiece>()
        var position = paragraphStart

        while (wordIndex < words.size && words[wordIndex].start < paragraphEnd) {
            val word = words[wordIndex]

            if (word.start > position) {
                pieces.addPiece(position, word.start, vocabularyId = null, furigana = emptyList())
            }

            skipSourceFuriganaEndingBefore(word.start)

            val piece = takePieceStartingWith(word)
            val pieceEnd = minOf(piece.end, paragraphEnd)
            val form = forms[word.formId]?.takeIf { word.end == pieceEnd }
            // An explicit source ruby may cover multiple words. Do not pass off the first lemma as the whole.
            pieces.addPiece(word.start, pieceEnd, form?.vocabularyId, piece.furigana, form)
            position = pieceEnd
        }

        if (position < paragraphEnd) {
            pieces.addPiece(position, paragraphEnd, vocabularyId = null, furigana = emptyList())
        }

        return pieces
    }

    private fun skipSourceFuriganaEndingBefore(offset: Int) {
        while (furiganaIndex < sourceFurigana.size && sourceFurigana[furiganaIndex].end <= offset) {
            furiganaIndex += 1
        }
    }

    /**
     * The piece that begins with [word]. Source furigana starting inside it widen it over every word they
     * cover; without any, the word gets its dictionary form's furigana. Moves past every word and source
     * furigana the piece takes in.
     */
    private fun takePieceStartingWith(word: PackedTextStructure.Word): PieceSpan {
        var pieceEnd = word.end
        val furigana = mutableListOf<Ruby>()
        var lastWordIndex = wordIndex

        while (furiganaIndex < sourceFurigana.size && sourceFurigana[furiganaIndex].start < pieceEnd) {
            val annotation = sourceFurigana[furiganaIndex]
            pieceEnd = maxOf(pieceEnd, annotation.end)

            while (lastWordIndex + 1 < words.size && words[lastWordIndex + 1].start < pieceEnd) {
                lastWordIndex += 1
                val coveredWord = words[lastWordIndex]
                pieceEnd = maxOf(pieceEnd, coveredWord.end)
            }

            val reading = sourceReadings.getOrElse(furiganaIndex) { "" }
            furigana += Ruby(annotation.start - word.start, annotation.length, reading, isFromSource = annotation.confidence == 0)
            furiganaIndex += 1
        }

        wordIndex = lastWordIndex + 1
        val shownFurigana = furigana.ifEmpty { dictionaryFurigana(word) }

        return PieceSpan(pieceEnd, shownFurigana)
    }

    private fun dictionaryFurigana(word: PackedTextStructure.Word): List<Ruby> = if (word.hasForm) forms[word.formId]?.ruby.orEmpty() else emptyList()

    private fun MutableList<ReadingPiece>.addPiece(start: Int, end: Int, vocabularyId: Int?, furigana: List<Ruby>, form: ReadingForm? = null) {
        if (end <= start) {
            return
        }

        val pieceText = textBetween(start, end)
        this += ReadingPiece(pieceNumber, pieceText, furigana, vocabularyId, ReaderProfile.kanjiIn(pieceText), start, form)
        pieceNumber += 1
    }

    private fun textBetween(start: Int, end: Int): String {
        val safeEnd = minOf(bodyText.length, end)
        return if (start < safeEnd) bodyText.substring(start, safeEnd) else ""
    }
}
