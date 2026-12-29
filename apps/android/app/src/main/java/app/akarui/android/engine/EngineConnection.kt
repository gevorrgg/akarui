package app.akarui.android.engine

import android.content.res.AssetManager
import app.akarui.android.data.ProgressChange
import app.akarui.android.data.ProgressDao
import app.akarui.android.protocol.EngineJson
import com.dokar.quickjs.QuickJs
import com.dokar.quickjs.binding.function
import com.dokar.quickjs.evaluate
import kotlinx.coroutines.asCoroutineDispatcher
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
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
    /**
     * QuickJS must only ever be touched from one thread, with room for deep JSON. quickjs-kt (rather
     * than the older app.cash binding) is used because its native library is aligned for devices
     * with 16 KB memory pages, which Android 15 and later require.
     */
    private val engineThread = Executors.newSingleThreadExecutor { work ->
        Thread(null, work, "Akarui engine", ENGINE_STACK_BYTES)
    }.asCoroutineDispatcher()

    private lateinit var quickJs: QuickJs
    private val requestLock = Mutex()
    private var hasAudio = false
    private var needsReload = false
    private var readOnly = false
    private var afterCommit: ((EngineConnection) -> Unit)? = null

    /** Isolated learners own a native runtime and its executor, both confined to this connection. */
    internal suspend fun close() {
        try {
            withContext(engineThread) { requestLock.withLock { quickJs.close() } }
        } finally {
            engineThread.close()
        }
    }

    /** The request being handled, which JavaScript takes through the host instead of as source text. */
    private var pendingRequest: String = ""

    private suspend fun load() {
        val bundle = assets.open("engine/akarui-engine.js").bufferedReader().use { it.readText() }

        quickJs = QuickJs.create(engineThread).apply {
            maxStackSize = QUICKJS_STACK_BYTES
            function("akaruiReadContent") { arguments -> readContentFile(arguments.firstOrNull() as? String ?: "") }
            function("akaruiReadReviews") { _ -> readReviewsAsJson() }
            function("akaruiTakeRequest") { _ -> pendingRequest.also { pendingRequest = "" } }
        }
        quickJs.evaluate<Any?>(bundle, "akarui-engine.js")
        createEngine()
    }

    private suspend fun createEngine() {
        quickJs.evaluate<Any?>(
            """
            var akaruiEngine = AkaruiEngine.create({
                readContent: function (fileName) { return akaruiReadContent(fileName); },
                readReviews: function () { return akaruiReadReviews(); }
            });
            """.trimIndent(),
            "host.js",
        )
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
        return runRequest { handle(command, arguments) }
    }

    suspend fun <Result> send(command: String, arguments: JsonObject, reader: DeserializationStrategy<Result>): Result {
        val result = send(command, arguments)

        return EngineJson.decodeFromJsonElement(reader, result)
    }

    /**
     * QuickJS evaluation can suspend even on its own thread. Keep the request and save together,
     * releasing the lock there before dispatching the result back to a possibly paused UI.
     * If Room rolled back, reload before the next request unless the engine undid a mark in place.
     */
    private suspend fun <Result> runRequest(work: suspend () -> Result): Result = withContext(engineThread) {
        requestLock.withLock {
            if (needsReload) {
                val savedProgress = readSavedProgress(hasAudio)
                createEngine()
                handle("open", savedProgress)
                needsReload = false
            }

            work()
        }
    }

    private suspend fun handle(command: String, arguments: JsonObject): JsonElement {
        val request = JsonObject(arguments + mapOf("command" to JsonPrimitive(command), "now" to JsonPrimitive(readClock())))
        val response = respond(request.toString(), command)
        val isSuccessful = response.getValue("ok").jsonPrimitive.content == "true"

        if (!isSuccessful) {
            throw readError(response.getValue("error").jsonObject)
        }

        if (command == "open" || command == "audio.set") {
            hasAudio = arguments["hasAudio"] == JsonPrimitive(true)
        }

        return response.getValue("result")
    }

    /** Hands a whole request to the engine and saves the changes of its response, which it returns. */
    private suspend fun respond(requestJson: String, command: String? = null): JsonObject {
        val response = try {
            pendingRequest = requestJson
            val responseJson = quickJs.evaluate<String>("akaruiEngine.handle(akaruiTakeRequest())", "request.js")
            EngineJson.parseToJsonElement(responseJson).jsonObject
        } catch (error: Exception) {
            needsReload = true
            throw error
        }
        val changes = response.getValue("changes").jsonArray
        if (readOnly || changes.isEmpty()) return response
        try {
            progress.applyTogether(ProgressChange.readAll(changes))
        } catch (error: Exception) {
            // Still inside requestLock: nothing else can consume the engine's undo checkpoint.
            needsReload = when (command) {
                "marks.set" -> !undoRejectedWrite("marks.rollback", error)
                "identity.save" -> !undoRejectedWrite("identity.rollback", error)
                else -> true
            }
            throw error
        }
        // Identity alone cannot change a widget, the lesson plan or the cached dashboard.
        if (command != "identity.save") afterCommit?.invoke(this)
        return response
    }

    /** Restore exactly the change that Room rejected, without throwing away the active question. */
    private suspend fun undoRejectedWrite(rollback: String, original: Exception): Boolean {
        return try {
            handle(rollback, JsonObject(emptyMap())).jsonObject["rolledBack"] == JsonPrimitive(true)
        } catch (failure: Exception) {
            original.addSuppressed(failure)
            false
        }
    }

    /** Sends a request exactly as written, clock included, and returns the whole response; for the shared test vectors. */
    internal suspend fun sendRaw(requestJson: String): JsonObject = runRequest { respond(requestJson) }

    private fun readError(error: JsonObject): EngineException {
        val code = error["code"]?.jsonPrimitive?.content ?: "internal"
        val message = error["message"]?.jsonPrimitive?.content ?: "The engine failed."

        return EngineException(code, message)
    }

    companion object {
        private const val ENGINE_STACK_BYTES = 16L * 1024 * 1024
        private const val QUICKJS_STACK_BYTES = 8L * 1024 * 1024

        /** Loads the engine without opening it, so that a test can send every request itself. */
        internal suspend fun load(assets: AssetManager, progress: ProgressDao): EngineConnection {
            val connection = EngineConnection(assets, progress) { System.currentTimeMillis() }
            withContext(connection.engineThread) { connection.load() }

            return connection
        }

        /** Loads the engine and opens it with the saved progress. */
        suspend fun start(
            assets: AssetManager,
            progress: ProgressDao,
            hasAudio: Boolean,
            afterCommit: ((EngineConnection) -> Unit)? = null,
        ): Pair<EngineConnection, JsonElement> {
            val connection = EngineConnection(assets, progress) { System.currentTimeMillis() }
            val home = withContext(connection.engineThread) {
                connection.load()
                connection.handle("open", connection.readSavedProgress(hasAudio))
            }

            connection.afterCommit = afterCommit
            afterCommit?.invoke(connection)
            return connection to home
        }

        /**
         * The first widget can be added straight after an upgrade, before opening the app.
         * Even the normal first-open or migration changes must stay in this temporary runtime.
         */
        internal suspend fun readWidgetSnapshot(assets: AssetManager, progress: ProgressDao): JsonElement {
            val connection = load(assets, progress)
            try {
                return withContext(connection.engineThread) {
                    connection.readOnly = true
                    connection.handle("open", connection.readSavedProgress(false))
                    connection.handle("widget.snapshot", JsonObject(emptyMap()))
                }
            } finally {
                connection.close()
            }
        }
    }

    private fun readSavedProgress(hasAudio: Boolean): JsonObject {
        val characters = progress.allCharacters().map { EngineJson.parseToJsonElement(it.progress) }
        val words = progress.allWords().map { EngineJson.parseToJsonElement(it.progress) }
        val general = progress.general()?.let { EngineJson.parseToJsonElement(it.data) }

        return buildJsonObject {
            put("characters", JsonArray(characters))
            put("words", JsonArray(words))
            put("general", general ?: kotlinx.serialization.json.JsonNull)
            put("hasAudio", hasAudio)
        }
    }
}
