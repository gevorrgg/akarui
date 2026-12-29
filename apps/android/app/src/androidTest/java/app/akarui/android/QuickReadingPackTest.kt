package app.akarui.android

import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.reading.QuickReading
import app.akarui.android.reading.QuickReadingLength
import app.akarui.android.reading.QuickReadingSettings
import app.akarui.android.reading.ReaderProfile
import app.akarui.android.reading.ReadingFilter
import app.akarui.android.reading.ReadingHistory
import app.akarui.android.reading.ReadingLevel
import app.akarui.android.reading.ReadingLibrary
import app.akarui.android.reading.ReadingScript
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith

/** Exercise the actual packaged SQLite content, without opening a learner's history. */
@RunWith(AndroidJUnit4::class)
class QuickReadingPackTest {
    @Test
    fun eachInlineEditionHasCompleteKanaAndStableSourceCoordinates() = runBlocking {
        val library = ReadingLibrary.openBundled(InstrumentationRegistry.getInstrumentation().targetContext)
        try {
            val filter = ReadingFilter(script = ReadingScript.Hiragana)
            val seen = mutableSetOf<String>()
            do {
                val page = library.page(filter, seen.size, 25)
                assertTrue(page.texts.isNotEmpty())
                for (summary in page.texts) {
                    val uid = summary.uid
                    assertTrue(uid, seen.add(uid))
                    val source = library.document(uid).paragraphs.flatMap { it.pieces }
                    val display = library.document(uid, hiraganaOnly = true)
                    val visible = display.paragraphs.flatMap { it.pieces }
                    assertEquals(uid, source.size, visible.size)
                    for ((index, piece) in visible.withIndex()) {
                        assertEquals(uid, source[index].text, piece.originalText)
                        assertEquals(uid, source[index].vocabularyId, piece.vocabularyId)
                        assertEquals(uid, source[index].start, piece.start)
                        assertEquals(uid, source[index].end, piece.end)
                        assertTrue(uid, piece.ruby.isEmpty())
                        assertTrue(uid, piece.text.all { !it.isLetterOrDigit() || it in 'ぁ'..'ゖ' || it == 'ー' })
                    }
                }
            } while (seen.size < page.total)
            assertTrue("The test must include real mixed-script originals", "aozora:055356" in seen)
        } finally {
            library.close()
        }
    }

    @Test
    fun beginnerLongIncludesMultipleHiraganaTexts() = runBlocking {
        val library = ReadingLibrary.openBundled(InstrumentationRegistry.getInstrumentation().targetContext)
        try {
            val skipped = mutableSetOf<String>()
            for (level in listOf(null, ReadingLevel.Beginner)) {
                val settings = QuickReadingSettings(level = level, length = QuickReadingLength.Long, script = ReadingScript.Hiragana)
                val choice = checkNotNull(QuickReading.choose(library, ReaderProfile.Empty, ReadingHistory.Snapshot(), settings, skipped))
                assertTrue(skipped.add(choice.text.uid))
                assertEquals(ReadingLevel.Beginner, choice.text.level)
                assertEquals(ReadingLevel.Beginner, choice.text.hiraganaLevel)
                assertTrue(choice.text.readingMinutes in 15..45)
                val document = library.document(choice.text.uid, hiraganaOnly = true)
                val letters = document.paragraphs.flatMap { it.pieces }.joinToString("") { it.text }.filter { it.isLetter() }
                assertTrue(letters.isNotEmpty() && letters.all { it in 'ぁ'..'ゖ' || it == 'ー' })
            }
        } finally {
            library.close()
        }
    }

    @Test
    fun automaticBeginnerLongCanReadAnExistingN4StoryWithoutChangingItsSourceOrProfile() = runBlocking {
        val library = ReadingLibrary.openBundled(InstrumentationRegistry.getInstrumentation().targetContext)
        val uid = "aozora:055356"
        try {
            val source = checkNotNull(library.summary(uid))
            assertEquals(ReadingLevel.N4, source.level)
            val hiragana = ReadingScript.Hiragana
            for (level in listOf(ReadingLevel.Beginner, ReadingLevel.N4)) {
                val filter = ReadingFilter(search = "ひよりげた", level = level, script = hiragana)
                val result = library.page(filter, 0, 20).texts.single { it.uid == uid }
                assertEquals(source.level, result.level)
                assertEquals(ReadingLevel.Beginner, result.hiraganaLevel)
                assertEquals(25, result.readingMinutes)
                assertTrue("じょうふくいん" in result.excerpt)
            }

            val settings = QuickReadingSettings(length = QuickReadingLength.Long, script = hiragana)
            val candidates = library.candidates(listOf(ReadingLevel.Beginner), 15..45, null, hiragana, 6.0, 300)
            assertTrue(candidates.zipWithNext().all { (first, next) -> first.difficulty <= next.difficulty })
            val skipped = candidates.map { it.uid }.toSet() - uid
            val choice = checkNotNull(QuickReading.choose(library, ReaderProfile.Empty, ReadingHistory.Snapshot(), settings, skipped))
            assertEquals(uid, choice.text.uid)
            assertEquals(ReadingLevel.Beginner, choice.targetLevel)
            assertEquals(0.0, choice.knownKanjiShare, 0.0)
            assertTrue(choice.newKanji.isNotEmpty())

            val assisted = library.document(uid, hiraganaOnly = true)
            assertEquals(source, assisted.originalSummary)
            assertEquals(25, assisted.summary.readingMinutes)
            val pieces = assisted.paragraphs.flatMap { it.pieces }
            assertTrue(pieces.all { it.ruby.isEmpty() })
            assertTrue(pieces.joinToString("") { it.text }.all { !it.isLetterOrDigit() || it in 'ぁ'..'ゖ' || it == 'ー' })
            val original = library.document(uid).paragraphs.flatMap { it.pieces }
            assertEquals(original.map { it.text }, pieces.map { it.originalText })
            assertEquals(original.map { it.vocabularyId }, pieces.map { it.vocabularyId })
            assertEquals(original.map { it.start to it.end }, pieces.map { it.start to it.end })
            assertTrue(pieces.any { it.text != it.originalText })
            val moon = pieces.first { it.originalText == "月" }
            val sentence = assisted.passages.select(moon)
            assertTrue(assisted.passages.excerpt(sentence).startsWith("つきが"))
            assertEquals("When the moon came out, the wet bamboo leaves glistened.", assisted.passages.translation(sentence))
            assertEquals("tsuki", moon.form?.romaji)
            assertEquals(source, library.summary(uid))
        } finally {
            library.close()
        }
    }
}
