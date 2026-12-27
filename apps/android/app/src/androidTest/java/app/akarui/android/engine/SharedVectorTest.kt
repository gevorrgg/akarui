package app.akarui.android.engine

import androidx.room.Room
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.data.ProgressChange
import app.akarui.android.data.ProgressDao
import app.akarui.android.data.ProgressDatabase
import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.MarkLookup
import app.akarui.android.protocol.SessionStep
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.doubleOrNull
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import kotlin.math.abs
import kotlin.math.max

/**
 * Replays spec/vectors/study-scenario.json, recorded with the reference engine in Node, through
 * QuickJS on the device. Every response must match, so the same learning history gives the same
 * scheduling here as on every other platform.
 */
@RunWith(AndroidJUnit4::class)
class SharedVectorTest {
    private lateinit var database: ProgressDatabase
    private lateinit var engine: EngineConnection

    @Before
    fun openDatabase() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        database = Room.inMemoryDatabaseBuilder(context, ProgressDatabase::class.java).build()
    }

    @After
    fun closeDatabase() {
        if (::engine.isInitialized) runBlocking { engine.close() }
        database.close()
    }

    @Test
    fun aRolledBackChangeCannotLeakToLaterRequestsEvenIfReloadingFails() = runBlocking {
        val saved = database.progress()
        val progress = object : ProgressDao by saved {
            var canWrite = true
            var canRead = true

            override fun applyTogether(changes: List<ProgressChange>) {
                check(canWrite) { "Cannot save progress" }
                saved.applyTogether(changes)
            }

            override fun allWords() = saved.allWords().also { check(canRead) { "Cannot read progress" } }
        }
        val assets = InstrumentationRegistry.getInstrumentation().targetContext.assets
        engine = EngineConnection.start(assets, progress, hasAudio = true).first

        progress.canWrite = false
        val change = arguments("group" to "appearance", "key" to "palette", "value" to "red")
        val failedSave = runCatching { engine.send("settings.change", change) }
        assertEquals("Cannot save progress", failedSave.exceptionOrNull()?.message)

        progress.canWrite = true
        progress.canRead = false
        val failedReload = runCatching { engine.send("settings") }
        assertEquals("Cannot read progress", failedReload.exceptionOrNull()?.message)

        progress.canRead = true
        val settings = engine.send("settings").jsonObject.getValue("values").jsonObject
        assertEquals(JsonPrimitive("blue"), settings.getValue("appearance").jsonObject.getValue("palette"))
    }

    @Test
    fun failedMarkPreservesTheQuestionAndDoesNotChangeTheLearner() = runBlocking {
        val saved = database.progress()
        val progress = object : ProgressDao by saved {
            var canWrite = true

            override fun applyTogether(changes: List<ProgressChange>) {
                check(canWrite) { "Cannot save mark" }
                saved.applyTogether(changes)
            }
        }
        val assets = InstrumentationRegistry.getInstrumentation().targetContext.assets
        engine = EngineConnection.start(assets, progress, hasAudio = false).first
        val introduction = engine.send("session.start", arguments(), SessionStep.serializer())
        val mark = checkNotNull(introduction.mark)
        val before = saved.general()
        progress.canWrite = false
        val request = arguments("id" to mark.id, "field" to "difficult", "value" to true)
        val failedSave = runCatching { engine.send("marks.set", request) }
        assertEquals("Cannot save mark", failedSave.exceptionOrNull()?.message)
        progress.canWrite = true
        assertEquals(before, saved.general())
        assertEquals(mark, engine.send("marks.get", arguments("id" to mark.id), MarkLookup.serializer()).mark)
        val drawing = engine.send("session.continue", arguments(), SessionStep.serializer())
        assertTrue(drawing.isQuestion)
        assertEquals(mark, drawing.mark)
    }

    @Test
    fun everyResponseMatchesTheReferenceEngine() = runBlocking {
        val instrumentation = InstrumentationRegistry.getInstrumentation()
        val vectorsText = instrumentation.context.assets.open("study-scenario.json").bufferedReader().use { it.readText() }
        val exchanges = EngineJson.parseToJsonElement(vectorsText).jsonObject.getValue("exchanges").jsonArray
        assertTrue("The scenario should hold a whole study history.", exchanges.size > 50)

        engine = EngineConnection.load(instrumentation.targetContext.assets, database.progress())

        for ((index, exchange) in exchanges.withIndex()) {
            val request = exchange.jsonObject.getValue("request")
            val actual = engine.sendRaw(request.toString())
            val difference = findDifference(exchange.jsonObject.getValue("response"), actual, "response")
            val command = request.jsonObject["command"]?.jsonPrimitive?.content

            assertNull("Exchange $index ($command) differs: $difference", difference)
        }

        assertTrue("The scenario should have saved its reviews.", database.progress().reviewCount() > 50)
    }

    /**
     * Numbers may differ by a relative tolerance, as JavaScript engines may round the last bit of
     * floating-point results differently; a backup is a JSON document inside a string, compared the same way.
     */
    private fun findDifference(expected: JsonElement, actual: JsonElement, path: String): String? {
        if (expected is JsonObject && actual is JsonObject) {
            if (expected.keys != actual.keys) {
                return "$path: missing ${expected.keys - actual.keys}, extra ${actual.keys - expected.keys}"
            }

            return expected.keys.sorted().firstNotNullOfOrNull { key -> findDifference(expected.getValue(key), actual.getValue(key), "$path.$key") }
        }

        if (expected is JsonArray && actual is JsonArray) {
            if (expected.size != actual.size) {
                return "$path: ${expected.size} items ≠ ${actual.size}"
            }

            return expected.indices.firstNotNullOfOrNull { index -> findDifference(expected[index], actual[index], "$path[$index]") }
        }

        if (expected is JsonPrimitive && actual is JsonPrimitive && expected !is JsonNull && actual !is JsonNull) {
            val expectedNumber = if (expected.isString) null else expected.doubleOrNull
            val actualNumber = if (actual.isString) null else actual.doubleOrNull

            if (expectedNumber != null && actualNumber != null) {
                val scale = max(max(abs(expectedNumber), abs(actualNumber)), 1.0)
                return if (abs(expectedNumber - actualNumber) <= TOLERANCE * scale) null else "$path: $expectedNumber ≠ $actualNumber"
            }

            if (expected.isString && actual.isString && expected.content != actual.content) {
                val expectedDocument = parseDocument(expected.content)
                val actualDocument = parseDocument(actual.content)

                return if (expectedDocument != null && actualDocument != null) {
                    findDifference(expectedDocument, actualDocument, "$path<json>")
                } else {
                    "$path: \"${expected.content.take(80)}\" ≠ \"${actual.content.take(80)}\""
                }
            }
        }

        return if (expected == actual) null else "$path: $expected ≠ $actual"
    }

    private fun parseDocument(text: String): JsonElement? {
        val looksLikeDocument = text.startsWith("{") || text.startsWith("[")
        return if (looksLikeDocument) runCatching { EngineJson.parseToJsonElement(text) }.getOrNull() else null
    }

    private companion object {
        const val TOLERANCE = 1e-9
    }
}
