package app.akarui.android.reading

import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.StudyReadingChoice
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
    fun onlyExhaustedFiltersAreRelaxed() = runBlocking {
        val texts = listOf(text(1), text(2), text(3, ReadingLevel.N5))
        suspend fun candidates(skipped: Set<Int>) = search.find(skipped) { attempt, limit ->
            texts.filter { it.level in attempt.levels }.take(limit)
        }

        val (exact, preferred) = checkNotNull(candidates(setOf(1)))
        assertEquals(2, exact.single().id)
        assertEquals(emptyList<String>(), search.relaxed(exact.single(), preferred))
        val (fallback, wider) = checkNotNull(candidates(setOf(1, 2)))
        assertEquals(3, fallback.single().id)
        assertEquals(listOf("level"), search.relaxed(fallback.single(), wider))
        assertNull(candidates(setOf(1, 2, 3)))
    }

    @Test
    fun skippedTextsDoNotUseUpTheQueryLimit() = runBlocking {
        val (candidates, attempt) = checkNotNull(search.find((1..300).toSet()) { _, limit ->
            (1..301).take(limit).map { text(it) }
        })
        assertEquals(301, candidates.single().id)
        assertEquals(emptyList<String>(), search.relaxed(candidates.single(), attempt))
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
