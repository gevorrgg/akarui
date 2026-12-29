package app.akarui.android.reading

import android.content.Context
import android.database.Cursor
import android.database.sqlite.SQLiteDatabase
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.util.zip.ZipFile

/**
 * The reading library: the bundled pack (content-packs/reading/akarui-reading.sqlite, built by
 * `npm run reading`), read on a thread of its own so the interface never waits. Lists, filters and
 * searches read only the small indexed tables; a text's body is read and decoded when it is opened.
 *
 * SQLite cannot open a file inside the APK, so the pack is copied once into the app's files (kept out
 * of backups: it comes with the app). The asset CRC also detects edits that fit in the same SQLite pages.
 */
class ReadingLibrary private constructor(private val database: SQLiteDatabase) {
    private val kanjiSymbols = HashMap<Int, String>()
    private val kanjiIds = HashMap<String, Int>()
    private val akaruiKanjiLevels = HashMap<String, Int>()
    private var vocabularyFacts: Map<Int, VocabularyFacts>? = null
    private var cachedCategories: List<ReadingCategory>? = null
    private val hasHiraganaReadings by lazy {
        database.rawQuery("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'hiragana_readings'", null)
            .use { it.moveToFirst() }
    }

    internal suspend fun close() = withContext(thread) { database.close() }

    /** What Quick Reading needs to know of each word to judge whether the learner can read it. */
    data class VocabularyFacts(val kanji: List<String>, val isAkaruiWord: Boolean, val isCommon: Boolean, val isKanaOnly: Boolean)

    data class TextProfile(val kanji: List<Pair<String, Int>>, val vocabulary: List<Pair<Int, Int>>)

    data class StudyVocabulary(val kanji: List<String>, val words: List<String>)

    data class Page(val texts: List<ReadingTextSummary>, val total: Int)

    companion object {
        private const val ASSET = "reading/akarui-reading.sqlite"

        @OptIn(ExperimentalCoroutinesApi::class)
        private val thread = Dispatchers.IO.limitedParallelism(1)

        suspend fun openBundled(context: Context): ReadingLibrary = withContext(thread) {
            val size = context.assets.openFd(ASSET).use { it.length }
            val folder = File(context.noBackupFilesDir, "reading")
            val apk = File(context.applicationInfo.sourceDir)
            val revision = ZipFile(apk).use { it.getEntry("assets/$ASSET")?.crc } ?: apk.lastModified()
            val file = File(folder, "akarui-reading-$size-$revision.sqlite")

            if (!file.exists() || file.length() != size) {
                folder.mkdirs()
                val partial = File(folder, "copying.part")
                context.assets.open(ASSET).use { input -> partial.outputStream().use { output -> input.copyTo(output, 1 shl 20) } }
                check(partial.length() == size && partial.renameTo(file)) { "The reading library could not be prepared." }
                folder.listFiles()?.filter { it != file && it.name.startsWith("akarui-reading-") && it.extension == "sqlite" }
                    ?.forEach { it.delete() }
            }

            ReadingLibrary(SQLiteDatabase.openDatabase(file.path, null, SQLiteDatabase.OPEN_READONLY or SQLiteDatabase.NO_LOCALIZED_COLLATORS))
        }

        private const val SUMMARY_COLUMNS = "id, uid, title, subtitle, title_english, author, origin, estimated_level, assigned_level, difficulty, " +
            "characters, reading_minutes, unique_kanji, primary_category, excerpt"
        private const val HIRAGANA_COLUMNS = "id, uid, h.title, NULL, title_english, author, origin, estimated_level, assigned_level, difficulty, " +
            "characters, h.minutes, unique_kanji, primary_category, h.excerpt, h.level"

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
            hiraganaLevel = if (row.columnCount > 15) ReadingLevel.fromRaw(row.getInt(15)) else null,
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

    /** Reading-1 has no alternate forms. Newer packs include one row per fully covered text,
     * including naturally hiragana stories. Do not load the projection JSON in list queries. */
    private inner class Selection(script: ReadingScript) {
        val projected = script == ReadingScript.Hiragana && hasHiraganaReadings
        val source = if (projected) "texts JOIN hiragana_readings h ON h.text_id = texts.id" else "texts"
        val columns = if (projected) HIRAGANA_COLUMNS else SUMMARY_COLUMNS
        val minutes = if (projected) "h.minutes" else "reading_minutes"
        val conditions = mutableListOf<String>()
        val values = mutableListOf<Any>()
        val whereClause get() = if (conditions.isEmpty()) "" else "WHERE " + conditions.joinToString(" AND ")

        init {
            if (!projected) script.condition?.let { conditions += it }
        }

        fun restrict(levels: Collection<ReadingLevel>, category: String?) {
            if (levels.isNotEmpty()) {
                val allowed = levels.joinToString(",") { it.raw.toString() }
                conditions += if (projected) "(h.level IN ($allowed) OR estimated_level IN ($allowed))" else "estimated_level IN ($allowed)"
            }
            if (category != null) {
                conditions += "id IN (SELECT text_id FROM text_categories WHERE category = ?)"
                values += category
            }
        }
    }

    /** One page of the library, easiest first, or of search results, best first. */
    suspend fun page(filter: ReadingFilter, offset: Int, limit: Int): Page = withContext(thread) {
        val search = filter.search.trim()
        val selection = Selection(filter.script)
        selection.restrict(listOfNotNull(filter.level), filter.category)

        if (search.isNotEmpty()) {
            val ranked = searchTextIds(search, selection)
            val allowed = filteredIds(selection, ranked)
            val pageIds = allowed.drop(offset).take(limit)
            val summaries = summariesNow(pageIds, selection)
            return@withContext Page(pageIds.mapNotNull { summaries[it] }, allowed.size)
        }

        val from = "FROM ${selection.source} ${selection.whereClause}"
        var total = 0
        query("SELECT COUNT(*) $from", selection.values) { total = it.getInt(0) }

        val texts = mutableListOf<ReadingTextSummary>()
        // Ids follow difficulty, easiest first (see the build).
        query("SELECT ${selection.columns} $from ORDER BY id LIMIT ? OFFSET ?", selection.values + listOf(limit, offset)) { texts += readSummary(it) }
        Page(texts, total)
    }

    private fun summariesNow(ids: List<Int>, selection: Selection): Map<Int, ReadingTextSummary> {
        val found = HashMap<Int, ReadingTextSummary>()
        for (chunk in ids.chunked(500)) {
            val marks = chunk.joinToString(",") { "?" }
            query("SELECT ${selection.columns} FROM ${selection.source} WHERE id IN ($marks)", chunk) { row ->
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

    private fun filteredIds(selection: Selection, ranked: List<Int>): List<Int> {
        if (selection.conditions.isEmpty() && !selection.projected) return ranked
        val allowed = HashSet<Int>()
        query("SELECT id FROM ${selection.source} ${selection.whereClause}", selection.values) { allowed += it.getInt(0) }
        return ranked.filter { it in allowed }
    }

    // Search: titles and authors, then the words and kanji the texts contain.

    /**
     * Texts that match every part of the search (parts are separated by spaces), best first: a match
     * in the title or author first, then by how often the words or kanji occur.
     */
    private fun searchTextIds(search: String, selection: Selection): List<Int> {
        loadKanji()
        val parts = search.split(Regex("\\s+")).filter { it.isNotEmpty() }
        var scores = HashMap<Int, Double>()
        var isFirstPart = true

        for (part in parts) {
            val partScores = HashMap<Int, Double>()
            val pattern = "%$part%"

            val titleFields = listOfNotNull("texts.title", "author", "title_english", "subtitle", "author_reading", if (selection.projected) "h.title" else null)
            val matches = titleFields.joinToString(" OR ") { "$it LIKE ?" }
            query("SELECT id FROM ${selection.source} WHERE $matches", List(titleFields.size) { pattern }) { row ->
                partScores.merge(row.getInt(0), 1_000_000.0, Double::plus)
            }
            if (selection.projected) {
                query("SELECT text_id FROM hiragana_readings WHERE excerpt LIKE ?", listOf(pattern)) { row ->
                    partScores.merge(row.getInt(0), 1.0, Double::plus)
                }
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
        if (levels.isEmpty()) return@withContext emptyList()
        val selection = Selection(script)
        selection.restrict(levels, category)
        if (minutes != null) {
            selection.conditions += "${selection.minutes} BETWEEN ? AND ?"
            selection.values.add(minutes.first)
            selection.values.add(minutes.last)
        }
        val texts = mutableListOf<ReadingTextSummary>()
        val order = if (selection.projected) "difficulty, id" else "ABS(difficulty - ?), id"
        if (!selection.projected) selection.values += targetDifficulty
        val sql = "SELECT ${selection.columns} FROM ${selection.source} ${selection.whereClause} ORDER BY $order LIMIT ?"
        query(sql, selection.values + limit) { texts += readSummary(it) }
        texts
    }

    private fun categoriesNow(id: Int): List<String> = buildList {
        query("SELECT category FROM text_categories WHERE text_id = ?", listOf(id)) { add(it.getString(0)) }
    }

    suspend fun categories(ofText: Int): List<String> = withContext(thread) { categoriesNow(ofText) }

    // Opening a text

    /** Content words in frequency order. Resolve a single text, not the whole dictionary. */
    suspend fun studyVocabulary(textId: Int): StudyVocabulary = withContext(thread) {
        val profile = profiles(listOf(textId), withVocabulary = true)[textId]
        val counts = profile?.vocabulary.orEmpty()
        val lemmas = mutableMapOf<Int, String>()
        for (chunk in counts.map { it.first }.chunked(500)) {
            val marks = chunk.joinToString(",") { "?" }
            query("SELECT id, lemma FROM vocabulary WHERE is_content_word = 1 AND id IN ($marks)", chunk) {
                lemmas[it.getInt(0)] = it.getString(1)
            }
        }
        val words = counts.sortedByDescending { it.second }.mapNotNull { lemmas[it.first] }.distinct()
        StudyVocabulary(profile?.kanji.orEmpty().map { it.first }, words)
    }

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

    suspend fun document(uid: String, hiraganaOnly: Boolean = false): ReadingDocument = withContext(thread) {
        val summary = summaryNow(uid) ?: error("This text is no longer in the library.")
        var body = ByteArray(0)
        var structure = ByteArray(0)
        var readings = ByteArray(0)
        var translation: String? = null
        var alignments: String? = null

        query("SELECT * FROM text_content WHERE text_id = ?", listOf(summary.id)) { row ->
            body = PackDecoding.inflate(row.getBlob(row.getColumnIndexOrThrow("body")))
            structure = PackDecoding.inflate(row.getBlob(row.getColumnIndexOrThrow("structure")))
            readings = PackDecoding.inflate(row.getBlob(row.getColumnIndexOrThrow("readings")))
            translation = row.optionalText(row.getColumnIndexOrThrow("translation"))
            alignments = row.getColumnIndex("alignments").takeIf { it >= 0 }?.let { row.optionalText(it) }
        }

        val bodyText = String(body, Charsets.UTF_8)
        // The source's readings are separated by the unit separator character.
        val sourceReadings = String(readings, Charsets.UTF_8).split('\u001F')
        val decoded = PackedTextStructure.decode(structure)
        val forms = loadForms(decoded.words.filter { it.hasForm }.map { it.formId }.toSet())
        val paragraphs = ReadingParagraphBuilder(bodyText, decoded, sourceReadings, forms).build()

        val original = ReadingDocument(
            summary = summary,
            paragraphs = paragraphs,
            sentenceCount = decoded.sentenceCount,
            provenance = provenance(summary.id),
            keywords = keywords(summary.id),
            categories = categoriesNow(summary.id),
            translation = translation,
            passages = ReadingPassages(bodyText, decoded.sentences, decodeTranslations(alignments)),
        )
        if (!hiraganaOnly) return@withContext original
        if (!hasHiraganaReadings) {
            var naturallyHiragana = false
            query("SELECT 1 FROM texts WHERE id = ? AND script = 'hiragana'", listOf(summary.id)) { naturallyHiragana = true }
            check(naturallyHiragana) { "This text needs a newer reading library for Hiragana Only." }
            return@withContext original
        }
        var projected: ReadingDocument? = null
        query("SELECT title, excerpt, minutes, projection, level FROM hiragana_readings WHERE text_id = ?", listOf(summary.id)) { row ->
            val display = original.inHiragana(row.getString(0), row.getString(1), row.getInt(2), row.getString(3))
            projected = display.copy(summary = display.summary.copy(hiraganaLevel = ReadingLevel.fromRaw(row.getInt(4))))
        }
        projected ?: error("This text is not available in Hiragana Only.")
    }

    private fun decodeTranslations(encoded: String?): List<PassageTranslation> {
        if (encoded == null) return emptyList()
        val entries = JSONArray(encoded)
        return List(entries.length()) { index ->
            val entry = entries.getJSONObject(index)
            PassageTranslation(entry.getInt("start") until entry.getInt("end"), entry.getString("translation"), entry.getBoolean("sentence"))
        }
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
            query("SELECT * FROM forms WHERE id IN ($marks)", chunk) { row ->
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
                    pronunciation = if (row.columnCount > 5) row.optionalText(5) else null,
                    romaji = if (row.columnCount > 6) row.optionalText(6) else null,
                    meaning = if (row.columnCount > 7) row.optionalText(7) else null,
                )
            }
        }
        return forms
    }
}
