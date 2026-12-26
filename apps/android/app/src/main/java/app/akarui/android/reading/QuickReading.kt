package app.akarui.android.reading

import kotlin.math.abs
import kotlin.math.roundToInt

/** The learner's choices for Quick Reading. Nothing chosen means any topic, and a difficulty and length that suit the learner. */
data class QuickReadingSettings(
    val category: String? = null,
    val level: ReadingLevel? = null,
    val length: QuickReadingLength = QuickReadingLength.Automatic,
    /** Never widened: a learner who asks for kana only gets kana only. */
    val script: ReadingScript = ReadingScript.Any,
)

enum class QuickReadingLength(val raw: String, val label: String) {
    Automatic("automatic", "Automatic"),
    Short("short", "Short (up to 5 min)"),
    Medium("medium", "Medium (5–15 min)"),
    Long("long", "Long (15–45 min)");

    fun minutes(level: ReadingLevel): IntRange = when (this) {
        Short -> 1..5
        Medium -> 5..15
        Long -> 15..45
        Automatic -> when (level) {
            ReadingLevel.Beginner, ReadingLevel.N5 -> 1..4
            ReadingLevel.N4 -> 1..7
            ReadingLevel.N3 -> 2..12
            ReadingLevel.N2 -> 3..18
            ReadingLevel.N1, ReadingLevel.Advanced -> 5..25
        }
    }

    companion object {
        fun fromRaw(raw: String?): QuickReadingLength = entries.firstOrNull { it.raw == raw } ?: Automatic
    }
}

data class QuickReadingChoice(
    val text: ReadingTextSummary,
    val targetLevel: ReadingLevel,
    /** Kanji occurrences the learner knows, weighted by how well they know them. */
    val knownKanjiShare: Double,
    val newKanji: List<String>,
    val knownWordShare: Double,
    val isHarderThanWanted: Boolean,
    /** Why this text, in a sentence or two. */
    val reasons: List<String>,
    val relaxed: List<String>,
)

/**
 * Quick Reading: picks the best text of the library for this learner, now. It is deterministic: the
 * same library, progress, history and choices always give the same text, and nothing is generated.
 * The same rules as the Mac and iPhone (apps/apple/Sources/Reading/QuickReading.swift):
 *
 * 1. The learner's level comes from how many kanji are strong in Cards (JLPT-sized steps).
 * 2. Keep the chosen filters while any matching text remains. Automatic difficulty also accepts
 *    one level easier. Never change the script, even if that leaves no match.
 * 3. Each candidate is scored: known kanji 45%, known words 25%, level 15%, length 10%, topic 5%, and
 *    less for texts already finished (much less) or opened (a little).
 * 4. The best score wins; ties go to the lower id (the easier text).
 */
object QuickReading {
    private const val IDEAL_KANJI_SHARE = 0.95
    private const val IDEAL_WORD_SHARE = 0.9
    private const val CANDIDATE_COUNT = 300

    /** JLPT-sized steps of strong kanji: about 100 for N5, 300 for N4, 650 for N3, 1,000 for N2, 2,000 for N1. */
    fun learnerLevel(strongKanji: Int): ReadingLevel = when {
        strongKanji < 20 -> ReadingLevel.Beginner
        strongKanji < 100 -> ReadingLevel.N5
        strongKanji < 300 -> ReadingLevel.N4
        strongKanji < 650 -> ReadingLevel.N3
        strongKanji < 1000 -> ReadingLevel.N2
        strongKanji < 2000 -> ReadingLevel.N1
        else -> ReadingLevel.Advanced
    }

    /** The middle of AKARUI's difficulty band for each level (tools/reading/pipeline/difficulty.ts). */
    fun targetDifficulty(level: ReadingLevel): Double = when (level) {
        ReadingLevel.Beginner -> 6.0
        ReadingLevel.N5 -> 18.0
        ReadingLevel.N4 -> 28.0
        ReadingLevel.N3 -> 37.0
        ReadingLevel.N2 -> 47.0
        ReadingLevel.N1 -> 57.0
        ReadingLevel.Advanced -> 67.0
    }

    internal data class Attempt(val levels: Set<ReadingLevel>, val minutes: IntRange?, val category: String?)

    /** A pack query must include skipped texts in its limit so they cannot hide further exact matches. */
    internal class CandidateSearch(private val settings: QuickReadingSettings, target: ReadingLevel) {
        val minutes = settings.length.minutes(target)
        private val easier = ReadingLevel.fromStep(target.step - 1)
        private val harder = ReadingLevel.fromStep(target.step + 1)
        private val preferred = if (settings.level == null) setOf(target, easier) else setOf(target)
        private val nearby = setOf(target, easier, harder)

        // Try nearby levels before dropping a topic. At each distance try the topic before
        // omitting it, so we know whether the winning text really missed that preference.
        private val attempts = buildList {
            val topics = listOf(settings.category, null).distinct()
            for (topic in topics) {
                add(Attempt(preferred, minutes, topic))
                add(Attempt(preferred, null, topic))
                add(Attempt(nearby, null, topic))
            }
            for (topic in topics) add(Attempt(ReadingLevel.entries.toSet(), null, topic))
        }

        suspend fun find(
            skipped: Set<Int>,
            query: suspend (Attempt, Int) -> List<ReadingTextSummary>,
        ): Pair<List<ReadingTextSummary>, Attempt>? {
            for (attempt in attempts) {
                val found = query(attempt, CANDIDATE_COUNT + skipped.size)
                val candidates = found.asSequence().filter { it.id !in skipped }.take(CANDIDATE_COUNT).toList()
                if (candidates.isNotEmpty()) return candidates to attempt
            }
            return null
        }

        fun relaxed(text: ReadingTextSummary, attempt: Attempt): List<String> = buildList {
            if (text.readingMinutes !in minutes) add("length")
            if (text.level !in preferred) add("level")
            if (attempt.category != settings.category) add("topic")
        }
    }

    suspend fun choose(
        library: ReadingLibrary,
        profile: ReaderProfile,
        history: ReadingHistory.Snapshot,
        settings: QuickReadingSettings,
        skipped: Set<Int>,
    ): QuickReadingChoice? {
        val learnerLevel = learnerLevel(profile.strongKanjiCount)
        val target = settings.level ?: learnerLevel
        val search = CandidateSearch(settings, target)
        val (candidates, attempt) = search.find(skipped) { filters, limit ->
            library.candidates(filters.levels, filters.minutes, filters.category, settings.script, targetDifficulty(target), limit)
        } ?: return null

        val profiles = library.profiles(candidates.map { it.id }, withVocabulary = true)
        val words = library.vocabularyFactsTable()
        val likedCategories = recentlyFinishedCategories(history.newestFirst, library)
        val minutes = search.minutes

        var bestScore = Double.NEGATIVE_INFINITY
        var best: QuickReadingChoice? = null

        for (text in candidates) {
            val textProfile = profiles[text.id] ?: continue
            val (kanjiShare, newKanji) = kanjiShare(textProfile, profile)
            val wordShare = knownWordShare(textProfile, words, profile)
            val kanjiFit = fit(kanjiShare, IDEAL_KANJI_SHARE)
            val wordFit = fit(wordShare, IDEAL_WORD_SHARE)
            val levelFit = maxOf(0.0, 1 - abs(text.level.step - target.step) * 0.35) - if (text.level.step > target.step) 0.1 else 0.0
            val lengthFit = if (text.readingMinutes in minutes) 1.0 else maxOf(0.0, 1 - distance(text.readingMinutes, minutes).toDouble() / maxOf(5, minutes.last))
            val topicFit = if (text.primaryCategory != null && text.primaryCategory in likedCategories) 1.0 else 0.0
            var score = 0.45 * kanjiFit + 0.25 * wordFit + 0.15 * levelFit + 0.10 * lengthFit + 0.05 * topicFit

            history.byUid[text.uid]?.let { entry -> score -= if (entry.finishedAt != null) 0.6 else 0.15 }

            val current = best
            val isBetter = current == null || score > bestScore + 1e-9 || (abs(score - bestScore) <= 1e-9 && text.id < current.text.id)

            if (isBetter) {
                val isHarder = kanjiShare < IDEAL_KANJI_SHARE - 0.12 || text.level.step > target.step || wordShare < IDEAL_WORD_SHARE - 0.15
                bestScore = score
                best = QuickReadingChoice(
                    text = text, targetLevel = target, knownKanjiShare = kanjiShare, newKanji = newKanji, knownWordShare = wordShare,
                    isHarderThanWanted = isHarder,
                    reasons = reasons(text, target, settings.level == null, kanjiShare, newKanji, wordShare, learnerLevel),
                    relaxed = search.relaxed(text, attempt),
                )
            }
        }

        return best
    }

    /** 1 at the ideal; a text easier than ideal loses a little, a harder one loses quickly. */
    private fun fit(share: Double, ideal: Double): Double =
        if (share >= ideal) 1 - (share - ideal) * 0.5 else maxOf(0.0, 1 - (ideal - share) * 3)

    private fun distance(value: Int, range: IntRange): Int =
        if (value < range.first) range.first - value else maxOf(0, value - range.last)

    /**
     * The kanji occurrences the learner knows, weighted by familiarity; a text without kanji is all
     * known. Also the kanji the learner has not met, commonest in the text first.
     */
    fun kanjiShare(textProfile: ReadingLibrary.TextProfile, profile: ReaderProfile): Pair<Double, List<String>> {
        val total = textProfile.kanji.sumOf { it.second }
        if (total == 0) return 1.0 to emptyList()
        val known = textProfile.kanji.sumOf { (symbol, count) -> count * profile.familiarity(symbol) }
        val new = textProfile.kanji.filter { profile.strengths[it.first] == null }.sortedByDescending { it.second }.map { it.first }
        return known / total to new
    }

    /**
     * Content words the learner can be expected to know: an AKARUI word whose kanji they know, a common
     * word whose kanji they know, or a common word in kana. Particles and endings do not count.
     */
    private fun knownWordShare(textProfile: ReadingLibrary.TextProfile, words: Map<Int, ReadingLibrary.VocabularyFacts>, profile: ReaderProfile): Double {
        var total = 0
        var known = 0.0
        for ((id, count) in textProfile.vocabulary) {
            val word = words[id] ?: continue
            total += count
            val kanjiKnown = if (word.kanji.isEmpty()) 1.0 else word.kanji.minOf { profile.familiarity(it) }
            val isExpected = word.isAkaruiWord || word.isCommon
            val isKanaWord = word.isKanaOnly && word.isCommon
            known += count * when {
                isKanaWord -> 1.0
                isExpected -> kanjiKnown
                else -> kanjiKnown * 0.5
            }
        }
        return if (total > 0) known / total else 1.0
    }

    private suspend fun recentlyFinishedCategories(history: List<ReadingHistory.Entry>, library: ReadingLibrary): Set<String> {
        val categories = HashSet<String>()
        for (entry in history.asSequence().filter { it.finishedAt != null }.take(10)) {
            library.summary(entry.uid)?.let { categories += library.categories(it.id) }
        }
        return categories
    }

    private fun reasons(
        text: ReadingTextSummary,
        target: ReadingLevel,
        isAutomatic: Boolean,
        kanjiShare: Double,
        newKanji: List<String>,
        wordShare: Double,
        learnerLevel: ReadingLevel,
    ): List<String> = buildList {
        val percent = (kanjiShare * 100).roundToInt()
        if (text.uniqueKanji == 0) {
            add("Written in kana only.")
        } else {
            add("You know about $percent% of its kanji" + if (newKanji.isEmpty()) "." else "; ${newKanji.size} are new to you.")
        }
        add("About ${(wordShare * 100).roundToInt()}% of its words should be familiar.")
        when {
            isAutomatic -> add("Your estimated level is ${learnerLevel.label}, based on the kanji you know.")
            text.level == target -> add("At the level you chose (${target.label}).")
            else -> add("You chose ${target.label}; this text is ${text.level.label}.")
        }
    }
}
