package app.akarui.android.protocol

import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import kotlinx.serialization.json.putJsonArray

/** The answers to each kind of question, in the shape the engine expects. */
object Answers {
    fun choice(value: String?): JsonElement = if (value == null) JsonNull else JsonPrimitive(value)

    fun selection(values: Collection<String>): JsonElement = texts(values)

    fun typing(text: String): JsonElement = JsonPrimitive(text)

    fun drawing(judgedDrawing: JsonElement): JsonElement = judgedDrawing

    /** A word written by hand: the judged drawing of each of its kanji, in order. */
    fun wordDrawing(judgedDrawings: List<JsonElement>, hasSeenReading: Boolean): JsonElement = buildJsonObject {
        put("drawings", JsonArray(judgedDrawings))
        put("hasSeenReading", hasSeenReading)
    }

    fun strokeOrder(strokeIndex: Int): JsonElement = JsonPrimitive(strokeIndex)

    fun pairing(mistakenPairIds: Collection<String>, mistakenAnswers: Map<String, String> = emptyMap()): JsonElement = buildJsonObject {
        putJsonArray("mistakenIds") { mistakenPairIds.forEach { add(JsonPrimitive(it)) } }
        if (mistakenAnswers.isNotEmpty()) put("mistakenAnswers", JsonObject(mistakenAnswers.mapValues { JsonPrimitive(it.value) }))
    }

    fun tiles(tilesInOrder: List<String>): JsonElement = texts(tilesInOrder)

    fun cardRecall(rememberedRows: Map<String, Boolean>): JsonElement =
        JsonObject(rememberedRows.mapValues { (_, isRemembered) -> JsonPrimitive(isRemembered) })

    fun proofreading(rowOrNone: String): JsonElement = JsonPrimitive(rowOrNone)

    fun passage(pickedSymbols: Map<String, String>): JsonElement =
        JsonObject(pickedSymbols.mapValues { (_, symbol) -> JsonPrimitive(symbol) })

    fun wordSprint(foundWords: Collection<String>): JsonElement = texts(foundWords)

    private fun texts(values: Collection<String>): JsonArray = JsonArray(values.map { JsonPrimitive(it) })
}

/** Builds request arguments without ceremony: `arguments("symbol" to "字")`. */
fun arguments(vararg entries: kotlin.Pair<String, Any?>): JsonObject = buildJsonObject {
    for ((key, value) in entries) {
        when (value) {
            null -> put(key, JsonNull)
            is JsonElement -> put(key, value)
            is String -> put(key, value)
            is Number -> put(key, value)
            is Boolean -> put(key, value)
            is Collection<*> -> put(key, JsonArray(value.map { toJson(it) }))
            else -> error("Cannot send ${value::class.simpleName} to the engine.")
        }
    }
}

private fun toJson(value: Any?): JsonElement = when (value) {
    null -> JsonNull
    is JsonElement -> value
    is String -> JsonPrimitive(value)
    is Number -> JsonPrimitive(value)
    is Boolean -> JsonPrimitive(value)
    is Collection<*> -> JsonArray(value.map { toJson(it) })
    else -> error("Cannot send ${value::class.simpleName} to the engine.")
}
