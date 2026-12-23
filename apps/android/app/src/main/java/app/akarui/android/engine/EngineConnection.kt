package app.akarui.android.engine

import android.content.res.AssetManager
import app.cash.quickjs.QuickJs
import app.akarui.android.data.ProgressChange
import app.akarui.android.data.ProgressDao
import app.akarui.android.protocol.EngineJson
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.asCoroutineDispatcher
import kotlinx.coroutines.withContext
import kotlinx.serialization.DeserializationStrategy
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.buildJsonArray
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.put
import java.util.concurrent.Executors

/** What the engine may ask of the app: study material and the saved reviews. Called from JavaScript. */
interface EngineHostFunctions {
    fun readContent(fileName: String): String
    fun readReviews(): String
}

/** The engine object as JavaScript exposes it. */
interface EngineFunctions {
    fun handle(requestJson: String): String
}

class EngineException(val code: String, message: String) : Exception(message)

/**
 * The learning engine (engine-dist/akarui-engine.js, the same file every platform runs), in QuickJS
 * on a thread of its own so that the interface never waits for it. Requests are handled one after
 * another, and the progress changes of each are saved before its result is returned.
 */
class EngineConnection private constructor(
    private val assets: AssetManager,
    private val progress: ProgressDao,
    private val readClock: () -> Long,
) {
    /** QuickJS must only ever be touched from the thread that made it, with room for deep JSON. */
    private val engineThread: CoroutineDispatcher = Executors.newSingleThreadExecutor { work ->
        Thread(null, work, "Akarui engine", ENGINE_STACK_BYTES)
    }.asCoroutineDispatcher()

    private lateinit var quickJs: QuickJs
    private lateinit var engine: EngineFunctions

    private val host = object : EngineHostFunctions {
        override fun readContent(fileName: String): String = readContentFile(fileName)
        override fun readReviews(): String = readReviewsAsJson()
    }

    private fun load() {
        val bundle = assets.open("engine/akarui-engine.js").bufferedReader().use { it.readText() }

        quickJs = QuickJs.create()
        quickJs.evaluate(bundle, "akarui-engine.js")
        quickJs.set("akaruiHost", EngineHostFunctions::class.java, host)
        quickJs.evaluate(
            """
            var akaruiEngine = AkaruiEngine.create({
                readContent: function (fileName) { return akaruiHost.readContent(fileName); },
                readReviews: function () { return akaruiHost.readReviews(); }
            });
            """.trimIndent(),
            "host.js",
        )
        engine = quickJs.get("akaruiEngine", EngineFunctions::class.java)
    }

    /** Only plain file names are read, and only from the content folder. */
    private fun readContentFile(fileName: String): String {
        val isPlainFileName = !fileName.contains('/') && fileName.endsWith(".json")
        require(isPlainFileName) { "\"$fileName\" is not a content file." }

        return assets.open("content/$fileName").bufferedReader().use { it.readText() }
    }

    private fun readReviewsAsJson(): String {
        val reviews = buildJsonArray {
            for (review in progress.allReviews()) {
                add(buildJsonObject {
                    put("symbol", review.symbol)
                    put("skill", review.skill)
                    put("exerciseId", review.exerciseId)
                    put("score", review.score)
                    put("reviewedAt", review.reviewedAt)
                })
            }
        }

        return reviews.toString()
    }

    /** Sends a request and returns its result, after its changes have been saved. */
    suspend fun send(command: String, arguments: JsonObject = JsonObject(emptyMap())): JsonElement {
        return withContext(engineThread) { handle(command, arguments) }
    }

    suspend fun <Result> send(command: String, arguments: JsonObject, reader: DeserializationStrategy<Result>): Result {
        val result = send(command, arguments)

        return EngineJson.decodeFromJsonElement(reader, result)
    }

    private fun handle(command: String, arguments: JsonObject): JsonElement {
        val request = JsonObject(arguments + mapOf("command" to JsonPrimitive(command), "now" to JsonPrimitive(readClock())))
        val responseJson = engine.handle(request.toString())
        val response = EngineJson.parseToJsonElement(responseJson).jsonObject

        saveChanges(response.getValue("changes").jsonArray)

        val isSuccessful = response.getValue("ok").jsonPrimitive.content == "true"

        if (!isSuccessful) {
            throw readError(response.getValue("error").jsonObject)
        }

        return response.getValue("result")
    }

    private fun saveChanges(changes: JsonArray) {
        if (changes.isEmpty()) {
            return
        }

        progress.applyTogether(ProgressChange.readAll(changes))
    }

    private fun readError(error: JsonObject): EngineException {
        val code = error["code"]?.jsonPrimitive?.content ?: "internal"
        val message = error["message"]?.jsonPrimitive?.content ?: "The engine failed."

        return EngineException(code, message)
    }

    companion object {
        private const val ENGINE_STACK_BYTES = 16L * 1024 * 1024

        /** Loads the engine and opens it with the saved progress. */
        suspend fun start(assets: AssetManager, progress: ProgressDao, hasAudio: Boolean): Pair<EngineConnection, JsonElement> {
            val connection = EngineConnection(assets, progress) { System.currentTimeMillis() }
            val home = withContext(connection.engineThread) {
                connection.load()
                connection.handle("open", connection.readSavedProgress(hasAudio))
            }

            return connection to home
        }
    }

    private fun readSavedProgress(hasAudio: Boolean): JsonObject {
        val characters = progress.allCharacters().map { EngineJson.parseToJsonElement(it.progress) }
        val general = progress.general()?.let { EngineJson.parseToJsonElement(it.data) }

        return buildJsonObject {
            put("characters", JsonArray(characters))
            put("general", general ?: kotlinx.serialization.json.JsonNull)
            put("hasAudio", hasAudio)
        }
    }
}
