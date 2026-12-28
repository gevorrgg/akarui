package app.akarui.android.ui

import app.akarui.android.protocol.DeckLevel
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.DeckSummary
import app.akarui.android.protocol.EngineJson
import app.akarui.android.ui.decks.PathSections
import org.junit.Assert.*
import org.junit.Test

/** The renderer consumes the current lesson decided by the engine; it never infers study order. */
class PathSectionsTest {
    private val kana = DeckLevel(11, "Hiragana", decks = listOf(lesson("A"), lesson("Ka")))
    private val current = DeckLevel(5, "JLPT N5", decks = List(12) { lesson("N5-$it", active = it == 8) }, isCurrent = true)
    private val advanced = DeckLevel(0, "Advanced", decks = listOf(lesson("last")))
    private val path = listOf(kana, current, advanced)

    @Test fun currentLessonIsVisibleAtFirstLayoutAndManualFoldsTakePriority() {
        val defaults = PathSections(path, emptyMap())
        assertTrue(defaults.expanded(current))
        assertFalse(defaults.expanded(kana))
        assertFalse(defaults.expanded(advanced))
        assertEquals(8, defaults.initialIndex()) // two headers, eight previous lessons, two rows of context

        val folded = PathSections(path, mapOf(11 to true, 5 to false))
        assertEquals(3, folded.initialIndex())
        assertEquals(3, folded.restoredIndex("N5-8", 9))
        assertTrue(folded.expanded(kana))
        assertFalse(folded.expanded(current))
    }

    @Test fun wordsInsertedAboveTheViewportPreserveTheSameFirstVisibleLesson() {
        val before = PathSections(path, emptyMap())
        val expanded = current.copy(decks = listOf(lesson("First words")) + current.decks)
        val after = PathSections(listOf(kana, expanded, advanced), emptyMap())
        assertEquals(9, before.restoredIndex("N5-7", 9))
        assertEquals(10, after.restoredIndex("N5-7", 9))
        assertEquals(15, after.restoredIndex("path-section-0", 14))
        assertEquals(15, after.restoredIndex("missing", 75))
        assertEquals(0, PathSections(emptyList(), emptyMap()).initialIndex())
    }

    @Test fun topicCaptionsAndEligibleTurnsKeepTheOriginalLessonAnchor() {
        val topic = EngineJson.decodeFromString(DeckSummary.serializer(), """
            {"id":"topic-words-school","name":"In the classroom","topicHeading":"School",
             "pathTurnId":"course-学生","script":"words","isCurrent":true,
             "count":1,"learnedCount":0,"learningCount":0,"studyCount":0}
        """.trimIndent())
        val stage = current.copy(decks = listOf(lesson("A").copy(topicHeading = "Numbers & Counters"), topic))
        val sections = PathSections(listOf(kana, stage), emptyMap())
        assertEquals("School", topic.topicHeading)
        assertEquals("course-学生", topic.detailId)
        assertEquals("topic-words-school", sections.currentId)
        assertEquals(3, sections.initialIndex(contextRows = 0))
        assertEquals(3, sections.restoredIndex(topic.id, 0))
        assertEquals(topic.id, topic.copy(pathTurnId = null).detailId)
    }

    @Test fun creatingTheFirstCustomLessonDoesNotHideItAboveAnUntouchedShelf() {
        val personal = DeckLevel(Int.MIN_VALUE, "My lessons", decks = listOf(lesson("My hiragana")))
        val shelf = PathSections(listOf(personal, kana), emptyMap(), inPath = false)
        assertEquals(0, shelf.restoredIndex("path-section-11", fallback = 0))
        assertEquals(2, shelf.restoredIndex("path-section-11", fallback = 0, offset = 20))
        assertEquals(3, shelf.restoredIndex("A", fallback = 1))
    }

    @Test fun currentAndNextAreIndependentOfDueWorkAndSectionTotals() {
        val page = EngineJson.decodeFromString(DeckLibrary.serializer(), """
            {"script":"path","editor":{"label":"","hint":"","placeholder":""},
            "overall":{"completed":1,"total":2500,"percent":0.04,"label":"0.04%","detail":"1 of 2500 lessons completed"},
            "levels":[
             {"level":11,"name":"Hiragana","isCurrent":true,"learnedCount":5,"totalCount":104,
              "decks":[{"id":"lesson-a","name":"A","count":5,"learnedCount":5,"learningCount":0,
              "studyCount":0,"isNext":true},{"id":"course-いいえ","name":"First words","count":1,
              "learnedCount":0,"learningCount":1,"studyCount":0,"isCurrent":true,"script":"words",
              "state":"review","dueCount":1}]}]}
        """.trimIndent())
        val section = page.levels!!.single()
        assertEquals("0.04%", page.overall.label)
        assertEquals(0.04, page.overall.percent, 0.00001)
        assertEquals(1, page.overall.completed)
        assertEquals(2500, page.overall.total)
        assertTrue(section.isCurrent)
        assertEquals(104, section.totalCount)
        assertTrue(section.decks.first().isNext)
        assertFalse(section.decks.first().isCurrent)
        assertTrue(section.decks.last().isCurrent)
        assertEquals("words", section.decks.last().script)
        assertEquals(1, section.decks.last().dueCount)
    }

    private fun lesson(name: String, active: Boolean = false) = DeckSummary(
        id = name, name = name, count = 5, learnedCount = 0, learningCount = 0, studyCount = 0, isCurrent = active,
    )
}
