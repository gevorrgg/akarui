package app.akarui.android.reading

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** A visual wrap, ruby and identical spellings never change the selected occurrence. */
class ReadingPassageTest {
    private val body = "「はい。」\n「はい。」\n駅の前です。"
    private val sentences = listOf(0..4, 6..10, 12..17)
    private val passages = ReadingPassages(body, sentences, listOf(
        PassageTranslation(1..2, "Yes.", true),
        PassageTranslation(7..8, "Here you go.", true),
        PassageTranslation(12..16, "It's in front of the station.", true),
        PassageTranslation(12..14, "in front of the station", false),
    ))

    private fun word(start: Int, spelling: String) = ReadingPiece(start, spelling, emptyList(), null, emptyList(), start)

    @Test fun repeatedDialogueSelectsTheTappedOccurrenceAndOnlyCompleteSentencesJoin() {
        val selection = passages.select(word(7, "はい"))
        assertEquals("「はい。」", passages.excerpt(selection))
        assertEquals("Here you go.", passages.translation(selection))
        assertFalse(selection.includes(word(1, "はい")))
        assertTrue(selection.includes(word(7, "はい")))
        assertEquals("Yes. Here you go.", passages.translation(selection.through(word(1, "はい"))))
        assertNull(passages.translation(selection.through(word(12, "駅"))))
    }

    @Test fun reversedRangeStopsAtTheCorrectBoundaryAndNeverFallsBackToTheWholeText() {
        val selection = passages.select(word(14, "前"))
        assertEquals("It's in front of the station.", passages.translation(selection))
        val phrase = selection.through(word(12, "駅"))
        assertEquals("駅の前", passages.excerpt(phrase))
        assertEquals("in front of the station", passages.translation(phrase))
        assertNull(passages.translation(selection.through(word(13, "の"))))
        assertNull(ReadingPassages(body, sentences).translation(phrase))
    }
}
