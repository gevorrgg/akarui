package app.akarui.android.protocol

import app.akarui.android.ui.cards.CardQuery
import app.akarui.android.ui.decks.DeckFields
import app.akarui.android.ui.decks.LessonWord
import kotlinx.serialization.json.jsonObject
import org.junit.Assert.*
import org.junit.Test

/** Regression boundaries between the visible dictionary, lessons and examination requests. */
class WordLibraryTest {
    @Test fun savedComposesWithSearchAndTheExamCoversAllPages() {
        val visible = CardQuery(level = 4, filter = "studying", search = "美", savedOnly = true, offset = 60)
        val expected = arguments("script" to "words", "level" to 5, "filter" to "studying", "search" to "美", "savedOnly" to true)
        val shelf = visible.shelf("words")
        assertEquals(expected, shelf.request())
        val exam = SessionFocus(exam = shelf.exam("mixed", 0)).request(null).getValue("exam").jsonObject
        assertEquals(expected + arguments("mode" to "mixed", "questionCount" to 0), exam)
        assertFalse("offset" in exam || "limit" in exam)
        assertEquals(visible.copy(offset = 0), visible.forScript("kanji"))
    }

    @Test fun wordLessonsUseOrderedDictionaryIdentitiesInsteadOfSpellingOrCharacters() {
        val fields = DeckFields("words", "Museum", words = listOf(LessonWord("word:美術館", "美術館"), LessonWord("word:美", "美")))
        val request = arguments(*fields.copy(words = fields.words.reversed()).engineArguments())
        assertEquals(arguments("wordIds" to listOf("word:美", "word:美術館"))["wordIds"], request["wordIds"])
        assertFalse(request.containsKey("symbols"))
        assertEquals(arguments("symbols" to null, "wordId" to "word:美"), SessionFocus(wordId = "word:美").request(null))
        val lesson = SessionFocus(wordDeckId = "lesson-7", difficultOnly = true).request(null)
        assertEquals(arguments("symbols" to null, "wordDeckId" to "lesson-7", "difficultOnly" to true), lesson)
    }

    @Test fun dictionaryDetailsAndExamMistakesShareTheSameWordTarget() {
        val detail = EngineJson.decodeFromString(WordPresentation.serializer(), """
            {"text":"美しい","reading":"うつくしい","meaning":"beautiful",
             "skills":[{"name":"Reading","state":"Learning"}],"kanji":[{"symbol":"美","meaning":"beauty"}],
             "mark":{"id":"word:美しい","saved":true,"difficult":true}}
        """.trimIndent())
        val mistake = EngineJson.decodeFromString(ExamMistake.serializer(), """
            {"symbol":"美しい","wordId":"word:美しい","answer":"No answer","correct":"beautiful"}
        """.trimIndent())
        assertEquals("word:美しい", mistake.wordId)
        assertEquals(detail.mark?.id, mistake.wordId)
        assertEquals(WordSkill("Reading", "Learning"), detail.skills.single())
        assertEquals("美", detail.kanji.single().symbol)
    }
}
