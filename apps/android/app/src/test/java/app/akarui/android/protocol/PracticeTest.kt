package app.akarui.android.protocol

import kotlinx.serialization.json.*
import org.junit.Assert.*
import org.junit.Test

class PracticeTest {
    @Test
    fun practiceScopesNeverSplitKanaOrWordsAndNeverVoteForAnExercise() {
        val sounds = listOf("きゃ", "ぎゃ")
        assertEquals(arguments("symbols" to null, "compare" to sounds), SessionFocus(compare = sounds).request(null))
        val words = listOf("きょう", "きゃく")
        assertEquals(arguments("symbols" to null, "words" to words), SessionFocus(words = words).request(null))
        assertEquals(arguments("symbols" to null, "quickId" to "words"), SessionFocus(quickId = "words").request(null))
    }

    @Test
    fun examUsesTheExactShelfAndRetakeDoesNotSendNewCriteria() {
        val shelf = CardShelf("hiragana", 5, "unseen", "kya")
        val query = arguments("script" to "hiragana", "level" to 5, "filter" to "unseen", "search" to "kya", "savedOnly" to false)
        assertEquals(query, shelf.request())
        for (count in listOf(0, 1, 10, 20, 50, 124)) {
            val exam = SessionFocus(exam = shelf.exam("writing", count)).request(null).getValue("exam")
            assertEquals(JsonObject(query + arguments("mode" to "writing", "questionCount" to count)), exam)
        }
        assertEquals(arguments("symbols" to null, "retake" to true), SessionFocus(retake = true).request(null))
        assertEquals(arguments("symbols" to null, "examMistakes" to true), SessionFocus(examMistakes = true).request(null))
    }

    @Test
    fun mistakesKeepActualAnswersIncludingTheFirstWrongMatch() {
        assertEquals(arguments("mistakenIds" to emptyList<String>()), Answers.pairing(emptyList()))
        val match = Answers.pairing(listOf("a"), mapOf("a" to "kya")).jsonObject
        assertEquals(JsonPrimitive("kya"), match.getValue("mistakenAnswers").jsonObject["a"])
        val step = EngineJson.decodeFromString(SessionStep.serializer(), """
            {"kind":"summary","summary":{"isEmpty":false,"title":"Exam Complete","text":"Hiragana","durationText":"20 s",
             "exam":{"date":"2026-01-01","category":"Hiragana","mode":"Recognition","questionCount":1,
             "rightCount":0,"scoreText":"0%","skills":[{"name":"Recognition","scoreText":"0%"}],
             "mistakes":[{"symbol":"ぎゃ","answer":"kya","correct":"gya"}]}}}
        """.trimIndent())
        val exam = checkNotNull(step.summary?.exam)
        assertEquals("20 s", step.summary.durationText)
        assertEquals(ExamMistake("ぎゃ", "kya", "gya"), exam.mistakes.single())
        assertEquals(ExamSkill("Recognition", "0%"), exam.skills.single())
    }

    @Test
    fun oldSummariesAndIndependentPracticePinsRemainReadable() {
        val summary = EngineJson.decodeFromString(SessionSummary.serializer(), """{"isEmpty":true,"text":"","title":"Nothing to ask"}""")
        assertNull(summary.exam)
        assertFalse(summary.isQuick)
        val menu = EngineJson.decodeFromString(PracticeLibrary.serializer(), """
            {"pinned":[{"id":"listening","name":"Listening","available":false}],"choices":[]}
        """.trimIndent())
        assertEquals("listening", menu.pinned.single().id)
        assertFalse(menu.pinned.single().available)
    }
}
