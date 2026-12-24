package app.akarui.android.reading

import android.content.Context
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.Serializable

@Serializable
private data class ReaderProfileResult(val characters: List<Character>, val strongStrength: Double) {
    @Serializable
    data class Character(val symbol: String, val strength: Double)
}

/**
 * What the Reading page and the reader share: the library, the history, and what the learner knows
 * (from the engine, so "known" means the same as in Cards). Opened the first time Reading is shown.
 */
class ReadingState(private val context: Context) {
    var library by mutableStateOf<ReadingLibrary?>(null)
        private set
    private var history: ReadingHistory? = null
    var profile by mutableStateOf(ReaderProfile.Empty)
        private set
    var recent by mutableStateOf<List<ReadingHistory.Entry>>(emptyList())
        private set
    var categories by mutableStateOf<List<ReadingCategory>>(emptyList())
        private set
    var textCount by mutableIntStateOf(0)
        private set
    var problem by mutableStateOf<String?>(null)
        private set
    /** Goes up when the history changes, so lists showing it reload. */
    var historyVersion by mutableIntStateOf(0)
        private set

    /** A text to open as soon as Reading is shown, in debug checks (MainActivity). */
    var pendingText: String? = null

    private val opening = Mutex()

    suspend fun open() = opening.withLock {
        if (library != null || problem != null) return@withLock

        try {
            val opened = ReadingLibrary.openBundled(context)
            history = ReadingHistory(context)
            categories = opened.categories()
            textCount = opened.textCount()
            library = opened
            reloadHistory()
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            problem = error.message ?: "The reading library cannot be opened."
        }
    }

    /** The learner's characters and their strength, as the engine has them now. */
    suspend fun reloadProfile(engine: EngineConnection) {
        val result = runCatching { engine.send("reading.profile", arguments(), ReaderProfileResult.serializer()) }.getOrNull() ?: return
        val strengths = HashMap<String, Double>()
        for (character in result.characters) strengths.merge(character.symbol, character.strength, ::maxOf)
        profile = ReaderProfile(strengths, result.strongStrength)
    }

    suspend fun reloadHistory() {
        recent = history?.recent(200) ?: emptyList()
        historyVersion += 1
    }

    suspend fun recordOpening(summary: ReadingTextSummary) {
        history?.recordOpening(summary.uid, summary.title)
        reloadHistory()
    }

    suspend fun setFinished(uid: String, isFinished: Boolean) {
        history?.setFinished(uid, isFinished)
        reloadHistory()
    }

    suspend fun recordPosition(uid: String, paragraph: Int) {
        history?.recordPosition(uid, paragraph)
    }

    fun entry(uid: String): ReadingHistory.Entry? = recent.firstOrNull { it.uid == uid }

    fun categoryName(id: String?): String? = id?.let { categories.firstOrNull { category -> category.id == it }?.name }
}
