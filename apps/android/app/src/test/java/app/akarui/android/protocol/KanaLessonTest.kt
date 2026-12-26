package app.akarui.android.protocol

import app.akarui.android.ui.decks.DeckFields
import kotlinx.serialization.json.JsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Test

class KanaLessonTest {
    @Test
    fun aKanaCardNeedsOnlyItsOwnReading() {
        val card = EngineJson.decodeFromString(
            CardPresentation.serializer(),
            """{"symbol":"きゃ","script":"hiragana","meaning":"kya","kana":{"romaji":"kya"}}""",
        )

        assertEquals("kya", card.kana?.romaji)
    }

    @Test
    fun editingKeepsTheOriginalAlphabetAndSeparatesSoundsRatherThanCodePoints() {
        val deck = EngineJson.decodeFromString(
            DeckDetail.serializer(),
            """
            {"id":"deck-1","script":"hiragana","name":"Sounds","isCustom":true,"isKana":true,
             "editor":{"label":"Hiragana","placeholder":"Type or paste hiragana","hint":"One sound at a time."},
             "count":2,"learnedCount":0,"learningCount":0,"studyCount":0,
             "kanji":[{"symbol":"きゃ","state":"new"},{"symbol":"ぎゅ","state":"new"}]}
            """,
        )
        val fields = DeckFields.from(deck).copy(name = "Revised")
        val request = arguments("id" to deck.id, *fields.engineArguments())

        assertEquals(JsonPrimitive("hiragana"), request["script"])
        assertEquals(JsonPrimitive("きゃ ぎゅ"), request["symbols"])
        assertEquals(JsonPrimitive("Revised"), request["name"])
    }

    @Test
    fun aFamilyKeepsTheBoundariesTheEngineSuppliedAndNeverSplitsASound() {
        val rows = listOf(
            listOf("は", "ひ", "ふ", "へ", "ほ"),
            listOf("ば", "び", "ぶ", "べ", "ぼ"),
            listOf("ぱ", "ぴ", "ぷ", "ぺ", "ぽ"),
        )
        val combined = listOf(listOf("キャ", "キュ", "キョ"), listOf("ギャ", "ギュ", "ギョ"))

        for (family in listOf(rows, combined)) {
            val tiles = family.flatten().map { DeckKanji(it, state = "new") }
            val script = if (family == rows) "hiragana" else "katakana"
            val deck = DeckDetail(
                id = "lesson", name = "Family", isKana = true, count = tiles.size,
                script = script, editor = DeckEditorLabels(script, "", ""),
                learnedCount = 0, learningCount = 0, studyCount = 0, kanji = tiles,
                kanaRowLengths = family.map { it.size },
            )

            assertEquals(family, deck.kanaRows.map { row -> row.map { it.symbol } })
            assertEquals(listOf(tiles), deck.copy(kanaRowLengths = emptyList()).kanaRows)
        }
    }
}
