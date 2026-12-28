package app.akarui.android.widget

import app.akarui.android.protocol.EngineJson
import kotlinx.serialization.encodeToString
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class DeckCursorTest {
    private val lesson = WidgetSource("lesson:12", "My lesson", listOf("きゃ", "きゅ", "きょ"))
    private val initial = DeckCursor(lesson.id).reconcile(lesson)
    private fun DeckCursor.press(action: DeckAction) = act(lesson, action, symbol, revision)

    @Test fun navigationTreatsCombinationsAsSingleCardsAndStartsEachFaceClosed() {
        val revealed = initial.press(DeckAction.REVEAL)
        assertTrue(revealed.answerShown)
        assertEquals("きゃ", revealed.symbol)
        val previous = revealed.press(DeckAction.BACK)
        assertEquals("きょ", previous.symbol)
        assertFalse(previous.answerShown)
        assertEquals(initial, previous.press(DeckAction.NEXT))
        assertEquals("きゅ", initial.press(DeckAction.NEXT).symbol)
    }

    @Test fun eachWidgetRetainsItsOwnSourcePositionAndAnswerAfterRestart() {
        val separate = WidgetSource("katakana", "Katakana", listOf("キャ", "キュ"))
        val other = DeckCursor(separate.id, true).reconcile(separate)
        val saved = mapOf(11 to initial.press(DeckAction.NEXT), 17 to other)
        val restored = EngineJson.decodeFromString<Map<Int, DeckCursor>>(EngineJson.encodeToString(saved))
        assertEquals("きゅ", restored.getValue(11).symbol)
        assertEquals("キャ", restored.getValue(17).symbol)
        assertEquals(saved, restored)
        assertFalse(restored.getValue(11).answerShown)
        assertTrue(restored.getValue(17).answerShown)
    }

    @Test fun renamedOrReorderedLessonsKeepTheSameCardAndRemovalPrefersItsOldSuccessor() {
        val second = initial.press(DeckAction.NEXT).press(DeckAction.REVEAL)
        val renamed = lesson.copy(name = "Renamed", symbols = listOf("きゅ", "きゃ", "きょ"))
        val updated = second.reconcile(renamed, lesson)
        assertEquals("きゅ", updated.symbol)
        assertEquals(0, updated.position)
        assertTrue(updated.answerShown)
        val reduced = lesson.copy(symbols = listOf("きょ", "きゃ"))
        val afterRemoval = second.reconcile(reduced, lesson)
        assertEquals("きょ", afterRemoval.symbol)
        assertFalse(afterRemoval.answerShown)
    }

    @Test fun emptyRemovedAndSingleCardSourcesNeverSubstituteUnrelatedCards() {
        val empty = lesson.copy(symbols = emptyList())
        val only = lesson.copy(symbols = listOf("きゅ"))
        val singleton = initial.reconcile(only)
        assertEquals("きゅ", singleton.symbol)
        assertEquals(singleton, singleton.act(only, DeckAction.NEXT, singleton.symbol, 0))
        assertNull(initial.reconcile(null, lesson).symbol)
        assertNull(initial.act(empty, DeckAction.NEXT, initial.symbol, 0).symbol)
        assertEquals(initial, initial.reconcile(null).reconcile(lesson))
    }

    @Test fun aSwipeAnchorsTheNextActionAndQueuedOldIntentsDoNotJumpBack() {
        val first = initial.copy(revision = 10)
        val swiped = first.act(lesson, DeckAction.REVEAL, "きゅ", 10)
        assertTrue(swiped.answerShown)
        assertEquals("きゅ", swiped.symbol)
        val next = swiped.copy(revision = 11).act(lesson, DeckAction.NEXT, "きゅ", 10)
        val again = next.copy(revision = 12).act(lesson, DeckAction.NEXT, "きゅ", 10)
        assertEquals("きょ", next.symbol)
        assertEquals("きゃ", again.symbol)
    }

    @Test fun manualModeNeverAdvancesAndInexactUpdatesAdvanceOnlyOnce() {
        assertEquals(initial, initial.schedule(lesson, 100, false))
        val waiting = initial.copy(minutes = 30, answerByDefault = true).schedule(lesson, 100, true)
        assertEquals(1_800_100L, waiting.nextChange)
        assertEquals(waiting, waiting.schedule(lesson, 200, false))
        val advanced = waiting.schedule(lesson, 6_000_000, false)
        assertEquals("きゅ", advanced.symbol)
        assertTrue(advanced.answerShown)
        assertEquals(7_800_000L, advanced.nextChange)
        assertEquals(0L, advanced.schedule(null, 7_000_000, false).nextChange)
        assertEquals(0L, advanced.schedule(lesson.copy(symbols = listOf("きゅ")), 7_000_000, false).nextChange)
    }

    @Test fun largeCollectionsUseBoundedWindowsButEveryCardIsReachable() {
        assertEquals(0 until 104, swipeWindow(104, 34))
        for (position in 0 until 2783) {
            val window = swipeWindow(2783, position)
            assertTrue(position in window)
            assertTrue(window.first >= 0 && window.last < 2783)
            assertTrue(window.count() <= 105)
        }
    }

    @Test fun answersContainOnlyFieldsProvidedByTheOfflineCatalog() {
        assertEquals("kya", WidgetAnswer("kya", "").text)
        assertEquals("ひ · day", WidgetAnswer("ひ", "day").text)
        assertEquals("", WidgetAnswer("", "").text)
        assertEquals("hello", WidgetAnswer("こんにちは", "hello").below("こんにちは"))
        assertEquals("うつくしい · beautiful", WidgetAnswer("うつくしい", "beautiful").below("美しい"))
    }

    @Test fun revealedKanjiPrioritiseBothKindsOfReadingAndKeepTheOfflineOrder() {
        val kanji = WidgetAnswer("ひ", "sun", on = listOf("ニチ", "ジツ"), kun = listOf("ひ", "か"))
        val small = kanji.presentation("日", word = false, wide = false, revealed = true)
        assertEquals("On ニチ   Kun ひ", small.readings.replace('\u00a0', ' '))
        assertTrue(small.spoken.contains("On’yomi"))
        assertTrue(small.spoken.contains("Kun’yomi"))
        val medium = kanji.presentation("日", word = false, wide = true, revealed = true)
        assertTrue(medium.readings.contains("ニチ、ジツ"))
        assertTrue(medium.readings.contains("ひ、か"))
        assertEquals(WidgetPresentation(), kanji.presentation("日", word = false, wide = true, revealed = false))
        assertEquals("ひ", kanji.presentation("日", word = true, wide = true, revealed = true).readings)
        assertFalse(kanji.copy(on = emptyList()).presentation("日", false, true, true).readings.contains("On"))
        assertFalse(kanji.copy(kun = emptyList()).presentation("日", false, true, true).readings.contains("Kun"))
        assertEquals("sun", WidgetAnswer(meaning = "sun").presentation("日", false, true, true).spoken)
        val old = EngineJson.decodeFromString<WidgetAnswer>("""{"reading":"kya","meaning":""}""")
        assertEquals("kya", old.presentation("きゃ", false, false, true).spoken)
    }

    @Test fun wordsKeepTheirWholeSpellingAndNeverUseTheSameLookingCharacterAsAnAnswer() {
        val characters = WidgetSource("saved-characters", "Characters", listOf("美", "日"))
        val words = WidgetSource("saved-words", "Words", listOf("美しい", "日", "美"), words = true)
        val decks = WidgetDecks(
            1, listOf(words, characters),
            cards = mapOf("日" to WidgetAnswer("ニチ", "sun"), "美" to WidgetAnswer("ビ", "beauty")),
            wordCards = mapOf("日" to WidgetAnswer("ひ", "day"), "美しい" to WidgetAnswer("うつくしい", "beautiful")),
        )
        val saved = EngineJson.decodeFromString<WidgetDecks>(EngineJson.encodeToString(decks))
        val wordCursor = DeckCursor(words.id).reconcile(words)
        assertEquals("美しい", wordCursor.symbol)
        assertEquals("ひ · day", saved.answersFor(words)["日"]?.text)
        assertEquals("ニチ · sun", saved.answersFor(characters)["日"]?.text)
        assertNull(saved.answersFor(words)["美"])
        val last = wordCursor.act(words, DeckAction.BACK, wordCursor.symbol, 0)
        assertEquals("美", last.symbol)
        assertEquals("美しい", wordCursor.symbol)
        assertEquals(0, DeckCursor(characters.id).reconcile(characters).position)
    }
}
