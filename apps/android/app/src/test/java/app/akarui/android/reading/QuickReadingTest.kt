package app.akarui.android.reading

import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.StudyReadingChoice
import app.akarui.android.ui.reading.QuickReadingSession
import androidx.compose.runtime.saveable.SaverScope
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

/** In-memory candidate queries keep these checks independent of Android SQLite and the optional pack. */
class QuickReadingTest {
    private val settings = QuickReadingSettings("food", ReadingLevel.Beginner, QuickReadingLength.Short, ReadingScript.Hiragana)
    private val search = QuickReading.CandidateSearch(settings, ReadingLevel.Beginner)

    private fun text(id: Int, level: ReadingLevel = ReadingLevel.Beginner) = ReadingTextSummary(
        id = id, uid = id.toString(), title = "Example", subtitle = null, titleEnglish = null, author = "", origin = "",
        level = level, assignedLevel = null, difficulty = 6.0, characters = 40, readingMinutes = 2, uniqueKanji = 0,
        primaryCategory = "food", excerpt = "",
    )

    @Test
    fun afterStudyBatchesUnopenedProfilesAndMapsTheEnginesIndexToTheFilteredList() = runBlocking {
        val texts = listOf(
            text(1).copy(excerpt = "開いた"),
            text(4).copy(excerpt = "山と日"),
            text(2).copy(excerpt = "missing profile"),
            text(3).copy(excerpt = "きゃくです"),
        )
        val history = ReadingHistory.Snapshot(listOf(ReadingHistory.Entry("1", "Example", 0, 0, 1, 0, null)))
        val reader = ReaderProfile(mapOf("日" to 0.8), 0.8)
        var batches = 0
        val suggestion = matchReading(
            texts, history, listOf("きゃ", "です"), reader,
            fetchProfiles = { ids ->
                batches++
                assertEquals(listOf(4, 2, 3), ids)
                mapOf(
                    3 to ReadingLibrary.TextProfile(emptyList(), emptyList()),
                    4 to ReadingLibrary.TextProfile(listOf("日" to 1, "山" to 3), emptyList()),
                )
            },
            select = { request ->
                val expected = """{"studied":["きゃ","です"],"excerpts":["山と日","きゃくです"],"kanjiShares":[0.25,1.0]}"""
                assertEquals(EngineJson.parseToJsonElement(expected), request)
                EngineJson.decodeFromString(StudyReadingChoice.serializer(), """{"index":1,"matches":["きゃ"]}""")
            },
        )
        assertEquals(1, batches)
        assertEquals(StudyReading(texts.last(), listOf("きゃ")), suggestion)
    }

    @Test
    fun afterStudyDoesNotInventAFallbackWhenThereIsNoChoice() = runBlocking {
        val texts = listOf(text(1).copy(excerpt = "あ"))
        val opened = ReadingHistory.Snapshot(listOf(ReadingHistory.Entry("1", "Example", 0, 0, 1, 0, null)))
        assertNull(matchReading(
            texts, opened, listOf("あ"), ReaderProfile.Empty,
            fetchProfiles = { error("No unopened texts") },
            select = { error("No candidates to send") },
        ))
        for (index in listOf(-1, 1)) {
            val result = matchReading(
                texts, ReadingHistory.Snapshot(), listOf("あ"), ReaderProfile.Empty,
                fetchProfiles = { mapOf(1 to ReadingLibrary.TextProfile(emptyList(), emptyList())) },
                select = { StudyReadingChoice(index, emptyList()) },
            )
            assertNull(result)
        }
    }

    @Test
    fun explicitLengthAndLevelNeverWiden() = runBlocking {
        val long = QuickReading.CandidateSearch(settings.copy(length = QuickReadingLength.Long), ReadingLevel.Beginner)
        val texts = listOf(
            text(1), text(2).copy(readingMinutes = 15), text(3, ReadingLevel.N3).copy(readingMinutes = 30),
            text(4).copy(readingMinutes = 45), text(5).copy(readingMinutes = 46),
        )
        suspend fun matching(skipped: Set<String>) = long.find(skipped) { minutes, limit ->
            assertEquals(15..45, minutes)
            texts.filter { it.level in long.levels && it.readingMinutes in checkNotNull(minutes) }.take(limit)
        }

        assertEquals(listOf("2", "4"), matching(emptySet()).map { it.uid })
        assertEquals(emptyList<ReadingTextSummary>(), matching(setOf("2", "4")))
    }

    @Test
    fun skippedUidsDoNotUseUpTheQueryLimit() = runBlocking {
        val candidates = search.find((1..300).map { "story-$it" }.toSet()) { _, limit ->
            (1..301).take(limit).map { text(500 - it).copy(uid = "story-$it") }
        }
        assertEquals("story-301", candidates.single().uid)
    }

    private fun suggestion(id: Int) = QuickReadingChoice(
        text(id).copy(uid = "story-$id"), ReadingLevel.Beginner, 1.0, emptyList(), 1.0, false, listOf("Good fit"),
    )

    @Test
    fun rotationRestoresChoiceAndOfferCycleButNotStaleWork() = runBlocking {
        val original = QuickReadingSession()
        original.find { suggestion(1) }
        val assisted = suggestion(2).let { choice ->
            choice.copy(text = choice.text.copy(level = ReadingLevel.N4, hiraganaLevel = ReadingLevel.Beginner))
        }
        original.find { assisted }
        val scope = object : SaverScope {
            override fun canBeSaved(value: Any) = true
        }
        val saved = with(QuickReadingSession.saver) { checkNotNull(scope.save(original)) }
        val restored = checkNotNull(QuickReadingSession.saver.restore(saved))
        assertEquals(assisted, restored.choice)
        restored.find { skipped ->
            if (skipped.isEmpty()) {
                suggestion(1)
            } else {
                assertEquals(setOf("story-1", "story-2"), skipped)
                null
            }
        }
        assertEquals(suggestion(1), restored.choice)
        restored.find { skipped ->
            assertEquals(setOf("story-1"), skipped)
            suggestion(2)
        }
    }

    @Test
    fun lateResultCannotReplaceANewChoiceAfterChangingFilters() = runBlocking {
        val session = QuickReadingSession()
        val started = CompletableDeferred<Unit>()
        val pending = CompletableDeferred<QuickReadingChoice>()
        val outdated = launch {
            session.find {
                started.complete(Unit)
                pending.await()
            }
        }
        started.await()
        session.reset()
        session.find { suggestion(2) }
        pending.complete(suggestion(1))
        outdated.join()
        assertEquals(suggestion(2), session.choice)
        session.reset()
        assertNull(session.choice)
    }

    @Test
    fun oldReadMarkerSurvivesTwoHundredNewerTexts() {
        val entries = (201 downTo 1).map { index ->
            ReadingHistory.Entry(index.toString(), "Example", 1L, index.toLong(), 1, 0, if (index == 1) 1L else null)
        }
        val snapshot = ReadingHistory.Snapshot(entries)

        assertEquals(201, snapshot.newestFirst.size)
        assertEquals(200, snapshot.inProgressCount)
        assertEquals(1, snapshot.finishedCount)
        assertEquals(1L, snapshot.byUid["1"]?.finishedAt)
    }
}
