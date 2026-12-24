package app.akarui.android.reading

import android.content.Context
import android.database.Cursor
import android.database.sqlite.SQLiteDatabase
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.io.File
import java.util.zip.Inflater

/**
 * The reading library: the bundled pack (content-packs/reading/akarui-reading.sqlite, built by
 * `npm run reading`), read on a thread of its own so the interface never waits. Lists, filters and
 * searches read only the small indexed tables; a text's body is read and decoded when it is opened.
 *
 * SQLite cannot open a file inside the APK, so the pack is copied once into the app's files (kept out
 * of backups: it comes with the app). A new pack, of another size, replaces the copy.
 */
class ReadingLibrary private constructor(private val database: SQLiteDatabase) {
    private val kanjiSymbols = HashMap<Int, String>()
    private val kanjiIds = HashMap<String, Int>()
    private val akaruiKanjiLevels = HashMap<String, Int>()
    private var vocabularyFacts: Map<Int, VocabularyFacts>? = null
    private var cachedCategories: List<ReadingCategory>? = null

    /** What Quick Reading needs to know of each word to judge whether the learner can read it. */
    data class VocabularyFacts(val kanji: List<String>, val isAkaruiWord: Boolean, val isCommon: Boolean, val isKanaOnly: Boolean)

    data class TextProfile(val kanji: List<Pair<String, Int>>, val vocabulary: List<Pair<Int, Int>>)

    data class Page(val texts: List<ReadingTextSummary>, val total: Int)

    companion object {
        private const val ASSET = "reading/akarui-reading.sqlite"

        @OptIn(ExperimentalCoroutinesApi::class)
        private val thread = Dispatchers.IO.limitedParallelism(1)

        suspend fun openBundled(context: Context): ReadingLibrary = withContext(thread) {
            val size = context.assets.openFd(ASSET).use { it.length }
            val folder = File(context.noBackupFilesDir, "reading")
            val file = File(folder, "akarui-reading-$size.sqlite")

            if (!file.exists() || file.length() != size) {
                folder.mkdirs()
                folder.listFiles()?.forEach { it.delete() }
                val partial = File(folder, "copying.part")
                context.assets.open(ASSET).use { input -> partial.outputStream().use { output -> input.copyTo(output, 1 shl 20) } }
                check(partial.renameTo(file)) { "The reading library could not be prepared." }
            }

            ReadingLibrary(SQLiteDatabase.openDatabase(file.path, null, SQLiteDatabase.OPEN_READONLY or SQLiteDatabase.NO_LOCALIZED_COLLATORS))
        }

        private const val SUMMARY_COLUMNS = "id, uid, title, subtitle, title_english, author, origin, estimated_level, assigned_level, difficulty, " +
            "characters, reading_minutes, unique_kanji, primary_category, excerpt"

        private fun readSummary(row: Cursor) = ReadingTextSummary(
            id = row.getInt(0),
            uid = row.getString(1),
            title = row.getString(2),
            subtitle = row.optionalText(3),
            titleEnglish = row.optionalText(4),
            author = row.getString(5) ?: "",
            origin = row.getString(6) ?: "",
            level = ReadingLevel.fromRaw(row.getInt(7)) ?: ReadingLevel.Advanced,
            assignedLevel = if (row.isNull(8)) null else ReadingLevel.fromRaw(row.getInt(8)),
            difficulty = row.getDouble(9),
            characters = row.getInt(10),
            readingMinutes = row.getInt(11),
            uniqueKanji = row.getInt(12),
            primaryCategory = row.optionalText(13),
            excerpt = row.getString(14) ?: "",
        )

        private fun Cursor.optionalText(column: Int): String? = if (isNull(column)) null else getString(column)
    }

    private inline fun query(sql: String, values: List<Any> = emptyList(), readRow: (Cursor) -> Unit) {
        val arguments = values.map { it.toString() }.toTypedArray()
        database.rawQuery(sql, arguments).use { cursor ->
            while (cursor.moveToNext()) readRow(cursor)
        }
    }

    // Facts about the pack

    suspend fun textCount(): Int = withContext(thread) {
        var count = 0
        query("SELECT COUNT(*) FROM texts") { count = it.getInt(0) }
        count
    }

    suspend fun categories(): List<ReadingCategory> = withContext(thread) {
        cachedCategories ?: buildList {
            query("SELECT id, name, text_count FROM categories WHERE text_count > 0 ORDER BY name") { row ->
                add(ReadingCategory(row.getString(0), row.getString(1), row.getInt(2)))
            }
        }.also { cachedCategories = it }
    }

    private fun loadKanji() {
        if (kanjiSymbols.isNotEmpty()) return
        query("SELECT id, symbol, akarui_level FROM kanji") { row ->
            val symbol = row.getString(1)
            kanjiSymbols[row.getInt(0)] = symbol
            kanjiIds[symbol] = row.getInt(0)
            if (!row.isNull(2)) akaruiKanjiLevels[symbol] = row.getInt(2)
        }
    }

    /** Whether AKARUI teaches this kanji, so that it has a character page and can be studied. */
    suspend fun isAkaruiKanji(symbol: String): Boolean = withContext(thread) {
        loadKanji()
        akaruiKanjiLevels.containsKey(symbol)
    }

    // Lists

    private fun conditions(level: ReadingLevel?, category: String?, script: ReadingScript): Pair<List<String>, List<Any>> {
        val conditions = mutableListOf<String>()
        val values = mutableListOf<Any>()
        if (level != null) {
            conditions += "estimated_level = ?"
            values += level.raw
        }
        if (category != null) {
            conditions += "id IN (SELECT text_id FROM text_categories WHERE category = ?)"
            values += category
        }
        script.condition?.let { conditions += it }
        return conditions to values
    }

    /** One page of the library, easiest first, or of search results, best first. */
    suspend fun page(filter: ReadingFilter, offset: Int, limit: Int): Page = withContext(thread) {
        val search = filter.search.trim()

        if (search.isNotEmpty()) {
            val ranked = searchTextIds(search)
            val allowed = filteredIds(filter.level, filter.category, filter.script, ranked)
            val pageIds = allowed.drop(offset).take(limit)
            val summaries = summariesNow(pageIds)
            return@withContext Page(pageIds.mapNotNull { summaries[it] }, allowed.size)
        }

        val (conditions, values) = conditions(filter.level, filter.category, filter.script)
        val whereClause = if (conditions.isEmpty()) "" else "WHERE " + conditions.joinToString(" AND ")
        var total = 0
        query("SELECT COUNT(*) FROM texts $whereClause", values) { total = it.getInt(0) }

        val texts = mutableListOf<ReadingTextSummary>()
        // Ids follow difficulty, easiest first (see the build).
        query("SELECT $SUMMARY_COLUMNS FROM texts $whereClause ORDER BY id LIMIT ? OFFSET ?", values + listOf(limit, offset)) { texts += readSummary(it) }
        Page(texts, total)
    }

    private fun summariesNow(ids: List<Int>): Map<Int, ReadingTextSummary> {
        val found = HashMap<Int, ReadingTextSummary>()
        for (chunk in ids.chunked(500)) {
            val marks = chunk.joinToString(",") { "?" }
            query("SELECT $SUMMARY_COLUMNS FROM texts WHERE id IN ($marks)", chunk) { row ->
                val summary = readSummary(row)
                found[summary.id] = summary
            }
        }
        return found
    }

    private fun summaryNow(uid: String): ReadingTextSummary? {
        var found: ReadingTextSummary? = null
        query("SELECT $SUMMARY_COLUMNS FROM texts WHERE uid = ?", listOf(uid)) { found = readSummary(it) }
        return found
    }

    suspend fun summary(uid: String): ReadingTextSummary? = withContext(thread) { summaryNow(uid) }

    private fun filteredIds(level: ReadingLevel?, category: String?, script: ReadingScript, ranked: List<Int>): List<Int> {
        if (level == null && category == null && script == ReadingScript.Any) return ranked
        val (conditions, values) = conditions(level, category, script)
        val allowed = HashSet<Int>()
        query("SELECT id FROM texts WHERE " + conditions.joinToString(" AND "), values) { allowed += it.getInt(0) }
        return ranked.filter { it in allowed }
    }

    // Search: titles and authors, then the words and kanji the texts contain.

    /**
     * Texts that match every part of the search (parts are separated by spaces), best first: a match
     * in the title or author first, then by how often the words or kanji occur.
     */
    private fun searchTextIds(search: String): List<Int> {
        loadKanji()
        val parts = search.split(Regex("\\s+")).filter { it.isNotEmpty() }
        var scores = HashMap<Int, Double>()
        var isFirstPart = true

        for (part in parts) {
            val partScores = HashMap<Int, Double>()
            val pattern = "%$part%"

            query("SELECT id FROM texts WHERE title LIKE ? OR author LIKE ? OR title_english LIKE ? OR subtitle LIKE ? OR author_reading LIKE ?", List(5) { pattern }) { row ->
                partScores.merge(row.getInt(0), 1_000_000.0, Double::plus)
            }

            for (vocabularyId in matchingVocabulary(part)) {
                for ((id, count) in postings("vocabulary_postings", "vocabulary_id", vocabularyId)) {
                    partScores.merge(id, count.toDouble(), Double::plus)
                }
            }

            // A lone kanji, or kanji the words did not catch, are searched as characters.
            val kanji = ReaderProfile.kanjiIn(part)
            if (part.codePointCount(0, part.length) == 1 || partScores.isEmpty()) {
                for (symbol in kanji) {
                    val kanjiId = kanjiIds[symbol] ?: continue
                    for ((id, count) in postings("kanji_postings", "kanji_id", kanjiId)) {
                        partScores.merge(id, count.toDouble() / maxOf(1, kanji.size), Double::plus)
                    }
                }
            }

            if (isFirstPart) {
                scores = partScores
                isFirstPart = false
            } else {
                val kept = HashMap<Int, Double>()
                for ((id, score) in scores) partScores[id]?.let { kept[id] = score + it }
                scores = kept
            }
        }

        return scores.entries.sortedWith(compareByDescending<Map.Entry<Int, Double>> { it.value }.thenBy { it.key }).map { it.key }
    }

    /** Katakana to hiragana, as readings are stored. */
    private fun toHiragana(text: String): String = buildString {
        for (character in text) append(if (character in '\u30A1'..'\u30F6') character - 0x60 else character)
    }

    /** Words whose dictionary form, reading or a written form is the search, then those that begin with it. */
    private fun matchingVocabulary(part: String): List<Int> {
        val ids = LinkedHashSet<Int>()
        query("SELECT id FROM vocabulary WHERE lemma = ? OR reading = ? ORDER BY occurrences DESC LIMIT 30", listOf(part, toHiragana(part))) { ids += it.getInt(0) }
        query("SELECT DISTINCT vocabulary_id FROM forms WHERE surface = ? AND vocabulary_id IS NOT NULL LIMIT 30", listOf(part)) { ids += it.getInt(0) }
        if (ids.isEmpty() && part.codePointCount(0, part.length) >= 2) {
            query("SELECT id FROM vocabulary WHERE lemma >= ? AND lemma < ? ORDER BY occurrences DESC LIMIT 20", listOf(part, part + "\uDBFF\uDFFF")) { ids += it.getInt(0) }
        }
        return ids.toList()
    }

    private fun postings(table: String, column: String, id: Int): List<Pair<Int, Int>> {
        var data: ByteArray? = null
        query("SELECT texts FROM $table WHERE $column = ?", listOf(id)) { data = it.getBlob(0) }
        return data?.let(PackDecoding::counts) ?: emptyList()
    }

    // Profiles, for the share of known kanji and for Quick Reading

    suspend fun profiles(ids: List<Int>, withVocabulary: Boolean): Map<Int, TextProfile> = withContext(thread) {
        loadKanji()
        val profiles = HashMap<Int, TextProfile>()
        val columns = if (withVocabulary) "text_id, kanji, vocabulary" else "text_id, kanji"

        for (chunk in ids.chunked(500)) {
            val marks = chunk.joinToString(",") { "?" }
            query("SELECT $columns FROM text_profiles WHERE text_id IN ($marks)", chunk) { row ->
                val kanji = PackDecoding.counts(row.getBlob(1)).map { (id, count) -> (kanjiSymbols[id] ?: "") to count }
                val vocabulary = if (withVocabulary) PackDecoding.counts(row.getBlob(2)) else emptyList()
                profiles[row.getInt(0)] = TextProfile(kanji, vocabulary)
            }
        }
        profiles
    }

    /** Every content word's kanji and how common it is, read once. */
    suspend fun vocabularyFactsTable(): Map<Int, VocabularyFacts> = withContext(thread) {
        vocabularyFacts ?: HashMap<Int, VocabularyFacts>().also { facts ->
            query("SELECT id, kanji, is_akarui_word, is_common, is_kana_only FROM vocabulary WHERE is_content_word = 1") { row ->
                val kanji = row.getString(1) ?: ""
                facts[row.getInt(0)] = VocabularyFacts(ReaderProfile.kanjiIn(kanji), row.getInt(2) == 1, row.getInt(3) == 1, row.getInt(4) == 1)
            }
            vocabularyFacts = facts
        }
    }

    /** Quick Reading's candidates: texts of these levels, in this length and topic, nearest the target difficulty first. */
    suspend fun candidates(
        levels: Collection<ReadingLevel>,
        minutes: IntRange?,
        category: String?,
        script: ReadingScript,
        targetDifficulty: Double,
        limit: Int,
    ): List<ReadingTextSummary> = withContext(thread) {
        val conditions = mutableListOf("estimated_level IN (${levels.joinToString(",") { it.raw.toString() }})")
        val values = mutableListOf<Any>()
        if (minutes != null) {
            conditions += "reading_minutes BETWEEN ? AND ?"
            values.add(minutes.first); values.add(minutes.last)
        }
        if (category != null) {
            conditions += "id IN (SELECT text_id FROM text_categories WHERE category = ?)"
            values += category
        }
        script.condition?.let { conditions += it }

        val texts = mutableListOf<ReadingTextSummary>()
        val sql = "SELECT $SUMMARY_COLUMNS FROM texts WHERE ${conditions.joinToString(" AND ")} ORDER BY ABS(difficulty - ?), id LIMIT ?"
        query(sql, values + listOf(targetDifficulty, limit)) { texts += readSummary(it) }
        texts
    }

    private fun categoriesNow(id: Int): List<String> = buildList {
        query("SELECT category FROM text_categories WHERE text_id = ?", listOf(id)) { add(it.getString(0)) }
    }

    suspend fun categories(ofText: Int): List<String> = withContext(thread) { categoriesNow(ofText) }

    // Opening a text

    suspend fun vocabulary(id: Int): ReadingVocabulary? = withContext(thread) {
        var found: ReadingVocabulary? = null
        query("SELECT id, lemma, reading, part_of_speech, gloss, is_akarui_word, is_common, kanji FROM vocabulary WHERE id = ?", listOf(id)) { row ->
            found = ReadingVocabulary(
                id = row.getInt(0), lemma = row.getString(1), reading = row.optionalText(2), partOfSpeech = row.getString(3) ?: "",
                gloss = row.optionalText(4), isAkaruiWord = row.getInt(5) == 1, isCommon = row.getInt(6) == 1,
                kanji = ReaderProfile.kanjiIn(row.getString(7) ?: ""),
            )
        }
        found
    }

    suspend fun document(uid: String): ReadingDocument = withContext(thread) {
        val summary = summaryNow(uid) ?: error("This text is no longer in the library.")
        var body = ByteArray(0)
        var structure = ByteArray(0)
        var readings = ByteArray(0)
        var translation: String? = null

        query("SELECT body, structure, readings, translation FROM text_content WHERE text_id = ?", listOf(summary.id)) { row ->
            body = PackDecoding.inflate(row.getBlob(0))
            structure = PackDecoding.inflate(row.getBlob(1))
            readings = PackDecoding.inflate(row.getBlob(2))
            translation = row.optionalText(3)
        }

        val text = String(body, Charsets.UTF_8)
        val readingList = String(readings, Charsets.UTF_8).split('\u001F')
        val decoded = decodeStructure(structure)
        val forms = loadForms(decoded.tokens.map { it.form }.filter { it >= 0 }.toSet())
        val paragraphs = buildParagraphs(text, decoded, readingList, forms)

        ReadingDocument(
            summary = summary,
            paragraphs = paragraphs,
            sentenceCount = decoded.sentenceCount,
            provenance = provenance(summary.id),
            keywords = keywords(summary.id),
            categories = categoriesNow(summary.id),
            translation = translation,
        )
    }

    private fun keywords(id: Int): List<String> {
        var keywords = emptyList<String>()
        query("SELECT keywords FROM texts WHERE id = ?", listOf(id)) { row -> keywords = (row.getString(0) ?: "").split(' ').filter { it.isNotEmpty() } }
        return keywords
    }

    private fun provenance(id: Int): ReadingProvenance {
        var provenance: ReadingProvenance? = null
        val sql = """
            SELECT s.name, s.url, t.source_url, t.licence, t.attribution, t.origin, t.publication, t.processing_notes, t.imported_at,
                   t.difficulty, t.difficulty_version, t.assigned_level, s.notes
            FROM texts t JOIN sources s ON s.id = t.source_id WHERE t.id = ?
        """.trimIndent()

        query(sql, listOf(id)) { row ->
            val publication = runCatching {
                val json = JSONObject(row.getString(6) ?: "{}")
                json.keys().asSequence().associateWith { json.optString(it) }.filterValues { it.isNotEmpty() }
            }.getOrDefault(emptyMap())
            val notes = runCatching {
                val json = JSONArray(row.getString(7) ?: "[]")
                List(json.length()) { json.optString(it) }
            }.getOrDefault(emptyList()).toMutableList()
            row.optionalText(12)?.let { notes += it }
            val assigned = if (row.isNull(11)) null else ReadingLevel.fromRaw(row.getInt(11))
            val difficultyNote = "Difficulty ${Math.round(row.getDouble(9))} of 100 (AKARUI estimate, version ${row.getInt(10)})" +
                (assigned?.let { "; written for ${it.label}" } ?: "")

            provenance = ReadingProvenance(
                sourceName = row.getString(0) ?: "", sourceUrl = row.getString(1) ?: "", textUrl = row.getString(2) ?: "",
                licence = row.getString(3) ?: "", attribution = row.getString(4) ?: "", origin = row.getString(5) ?: "",
                publication = publication, processingNotes = notes, importedAt = row.getString(8) ?: "", difficultyNote = difficultyNote,
            )
        }

        return provenance ?: error("The text's source is missing from the library.")
    }

    private fun loadForms(ids: Set<Int>): Map<Int, ReadingForm> {
        val forms = HashMap<Int, ReadingForm>()
        for (chunk in ids.toList().chunked(500)) {
            val marks = chunk.joinToString(",") { "?" }
            query("SELECT id, vocabulary_id, surface, ruby, confidence FROM forms WHERE id IN ($marks)", chunk) { row ->
                val ruby = (row.optionalText(3) ?: "").split(';').mapNotNull { part ->
                    val fields = part.split(',', limit = 3)
                    val offset = fields.getOrNull(0)?.toIntOrNull()
                    val length = fields.getOrNull(1)?.toIntOrNull()
                    if (fields.size == 3 && offset != null && length != null) Ruby(offset, length, fields[2]) else null
                }
                forms[row.getInt(0)] = ReadingForm(
                    vocabularyId = if (row.isNull(1)) null else row.getInt(1),
                    surface = row.getString(2) ?: "",
                    ruby = ruby,
                    confidence = if (row.isNull(4)) null else row.getInt(4),
                )
            }
        }
        return forms
    }
}

/** Raw DEFLATE and unsigned LEB128 numbers, the two encodings of the pack (see tools/reading/pipeline/pack.ts). */
object PackDecoding {
    fun inflate(data: ByteArray?): ByteArray {
        if (data == null || data.isEmpty()) return ByteArray(0)
        val inflater = Inflater(true)
        try {
            inflater.setInput(data)
            val output = ByteArrayOutputStream(data.size * 4)
            val buffer = ByteArray(64 * 1024)
            while (!inflater.finished()) {
                val count = inflater.inflate(buffer)
                if (count == 0 && (inflater.needsInput() || inflater.needsDictionary())) break
                output.write(buffer, 0, count)
            }
            return output.toByteArray()
        } finally {
            inflater.end()
        }
    }

    /** N, then N × (id gap, count): the profiles and postings of the pack. */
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

/** Unsigned LEB128, seven bits at a time, lowest first. */
class VarintReader(private val bytes: ByteArray) {
    private var position = 0

    fun next(): Int {
        var value = 0
        var shift = 0
        while (position < bytes.size) {
            val byte = bytes[position].toInt() and 0xFF
            position += 1
            value = value or ((byte and 0x7F) shl shift)
            if (byte and 0x80 == 0) break
            shift += 7
        }
        return value
    }
}

// The structure blob (see tools/reading/pipeline/pack.ts)

internal class DecodedStructure {
    data class Paragraph(val length: Int, val isHeading: Boolean)
    data class Token(val start: Int, val length: Int, val form: Int)
    data class ExplicitRuby(val start: Int, val length: Int, val confidence: Int)

    val paragraphs = mutableListOf<Paragraph>()
    var sentenceCount = 0
    val tokens = mutableListOf<Token>()
    val explicitRuby = mutableListOf<ExplicitRuby>()
}

internal fun decodeStructure(data: ByteArray): DecodedStructure {
    val reader = VarintReader(data)
    val decoded = DecodedStructure()
    reader.next()

    repeat(reader.next()) {
        val value = reader.next()
        decoded.paragraphs += DecodedStructure.Paragraph(value / 2, value % 2 == 1)
    }

    decoded.sentenceCount = reader.next()
    repeat(decoded.sentenceCount) {
        reader.next()
        reader.next()
    }

    var end = 0
    repeat(reader.next()) {
        val start = end + reader.next()
        val length = reader.next()
        decoded.tokens += DecodedStructure.Token(start, length, reader.next() - 1)
        end = start + length
    }

    end = 0
    repeat(reader.next()) {
        val start = end + reader.next()
        val length = reader.next()
        decoded.explicitRuby += DecodedStructure.ExplicitRuby(start, length, reader.next())
        end = start + length
    }

    return decoded
}

/**
 * Splits the body into paragraphs of pieces. A piece is a word, except that words under one furigana of
 * their own (a number compound, or a reading the source gives over two words) are joined, so that the
 * reading sits over all of them. Offsets are UTF-16 units, as Kotlin strings count them.
 */
internal fun buildParagraphs(units: String, decoded: DecodedStructure, explicitReadings: List<String>, forms: Map<Int, ReadingForm>): List<ReadingParagraph> {
    fun text(start: Int, length: Int): String {
        val end = minOf(units.length, start + length)
        return if (start < end) units.substring(start, end) else ""
    }

    val paragraphs = mutableListOf<ReadingParagraph>()
    val tokens = decoded.tokens
    val explicitRuby = decoded.explicitRuby
    var tokenIndex = 0
    var rubyIndex = 0
    var paragraphStart = 0
    var pieceNumber = 0

    for ((paragraphNumber, paragraph) in decoded.paragraphs.withIndex()) {
        val paragraphEnd = paragraphStart + paragraph.length
        val pieces = mutableListOf<ReadingPiece>()
        var position = paragraphStart

        fun addPiece(start: Int, end: Int, vocabularyId: Int?, ruby: List<Ruby>) {
            if (end <= start) return
            val pieceText = text(start, end - start)
            pieces += ReadingPiece(pieceNumber, pieceText, ruby, vocabularyId, ReaderProfile.kanjiIn(pieceText))
            pieceNumber += 1
        }

        while (tokenIndex < tokens.size && tokens[tokenIndex].start < paragraphEnd) {
            val token = tokens[tokenIndex]

            if (token.start > position) addPiece(position, token.start, null, emptyList())

            while (rubyIndex < explicitRuby.size && explicitRuby[rubyIndex].start + explicitRuby[rubyIndex].length <= token.start) {
                rubyIndex += 1
            }

            var pieceEnd = token.start + token.length
            var pieceVocabulary = if (token.form >= 0) forms[token.form]?.vocabularyId else null
            var ruby = mutableListOf<Ruby>()
            var lastToken = tokenIndex
            var explicit = rubyIndex

            // Furigana of its own over this word: take in every word it covers.
            while (explicit < explicitRuby.size && explicitRuby[explicit].start < pieceEnd) {
                val annotation = explicitRuby[explicit]
                pieceEnd = maxOf(pieceEnd, annotation.start + annotation.length)

                while (lastToken + 1 < tokens.size && tokens[lastToken + 1].start < pieceEnd) {
                    lastToken += 1
                    pieceEnd = maxOf(pieceEnd, tokens[lastToken].start + tokens[lastToken].length)
                    if (pieceVocabulary == null && tokens[lastToken].form >= 0) pieceVocabulary = forms[tokens[lastToken].form]?.vocabularyId
                }

                val reading = explicitReadings.getOrElse(explicit) { "" }
                ruby += Ruby(annotation.start - token.start, annotation.length, reading, annotation.confidence == 0)
                explicit += 1
            }

            if (ruby.isEmpty() && token.form >= 0) {
                forms[token.form]?.let { form -> ruby = form.ruby.toMutableList() }
            }

            addPiece(token.start, minOf(pieceEnd, paragraphEnd), pieceVocabulary, ruby)
            position = minOf(pieceEnd, paragraphEnd)
            tokenIndex = lastToken + 1
            rubyIndex = explicit
        }

        if (position < paragraphEnd) addPiece(position, paragraphEnd, null, emptyList())

        paragraphs += ReadingParagraph(paragraphNumber, paragraph.isHeading, pieces)
        paragraphStart = paragraphEnd + 1
    }

    return paragraphs
}
