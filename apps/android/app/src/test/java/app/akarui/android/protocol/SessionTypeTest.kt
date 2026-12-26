package app.akarui.android.protocol

import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** A session type is edited as the engine's own JSON, so nothing this app does not know is lost. */
class SessionTypeTest {
    private val original = SessionType.from(
        EngineJson.parseToJsonElement(
            """
            {"id": "writer", "name": "Writer", "questionCount": 20, "categoryShares": {"writing": 60, "reading": 20},
             "disabledExerciseIds": ["a"], "exerciseFrequencies": {"b": "often"}, "aFieldFromANewerEngine": {"kept": true}}
            """,
        ),
    )

    @Test
    fun editingAProfileLeavesTheEnginesRecommendationsOutOfTheSave() {
        val detail = EngineJson.decodeFromString(
            SessionTypeDetail.serializer(),
            """
            {
              "profile": {"recallShare": 30, "categoryShares": {"writing": 20, "listening": 80}},
              "recommended": {"recallShare": 60, "categoryShares": {"writing": 100, "listening": 0}},
              "isBuiltIn": true, "categories": [], "skills": [],
              "choices": {"difficulty": [], "source": [], "order": [], "frequency": []}
            }
            """,
        )
        val edited = SessionType(detail.profile).with("recallShare", 80).withShare("writing", 40)

        assertEquals(80, edited.recallShare)
        assertEquals(60, detail.recommended.recallShare)
        assertEquals(100, detail.recommended.categoryShares.getValue("writing"))
        assertEquals(0, detail.recommended.categoryShares.getValue("listening"))
        assertFalse("recommended" in edited.json)
    }

    @Test
    fun aChangeKeepsFieldsTheAppDoesNotKnow() {
        val changed = original.with("questionCount", 10).withShare("writing", 30).withFrequency("c", "rarely")

        assertEquals(JsonPrimitive(true), changed.json.getValue("aFieldFromANewerEngine").jsonObject.getValue("kept"))
        assertEquals(10, changed.questionCount)
        assertEquals(30, changed.share("writing"))
        assertEquals(20, changed.share("reading"))
        assertEquals(50, changed.totalShare)
        assertEquals("often", changed.frequency("b"))
        assertEquals("rarely", changed.frequency("c"))
        assertEquals(20, original.questionCount)
    }

    @Test
    fun exercisesTurnOffAndOnAgain() {
        assertFalse(original.isEnabled("a"))
        assertTrue(original.withEnabled("a", true).isEnabled("a"))

        val bothOff = original.withEnabled("b", false)
        assertFalse(bothOff.isEnabled("a"))
        assertFalse(bothOff.isEnabled("b"))
        assertEquals(bothOff, bothOff.withEnabled("b", false).withEnabled("b", false))
    }

    @Test
    fun missingFieldsReadAsTheEngineDefaults() {
        assertEquals("adaptive", original.difficulty)
        assertEquals("normal", original.frequency("unknown"))
        assertEquals(0, original.exactCount("unknown"))
        assertEquals(0, original.share("listening"))
    }
}
