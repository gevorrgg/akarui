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
private data class ReaderProfileResult(val characters: List<Character>, val strongStrength: Double, val knownWords: List<String> = emptyList()) {
    @Serializable
    data class Character(val symbol: String, val strength: Double)
}

/**
 * What the Reading page and the reader share: the library, the history, and what the learner knows
 * (from the engine, so "known" means the same as in Cards). Opened the first time Reading is shown.
 */
class ReadingState(private val context: Context, source: ReadingHistory? = null) {
    var library by mutableStateOf<ReadingLibrary?>(null)
        private set
    private val history by lazy { source ?: ReadingHistory(context) }
    var profile by mutableStateOf(ReaderProfile.Empty)
        private set
    var historySnapshot by mutableStateOf(ReadingHistory.Snapshot())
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
    private var profileRevision: Int? = null

    suspend fun open() = opening.withLock {
        if (library != null || problem != null) return@withLock

        try {
            val opened = ReadingLibrary.openBundled(context)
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
    suspend fun reloadProfile(engine: EngineConnection, revision: Int? = null) {
        if (revision != null && revision == profileRevision) return
        val result = runCatching { engine.send("reading.profile", arguments(), ReaderProfileResult.serializer()) }.getOrNull() ?: return
        val strengths = HashMap<String, Double>()
        for (character in result.characters) strengths.merge(character.symbol, character.strength, ::maxOf)
        profileRevision = revision
        profile = ReaderProfile(strengths, result.strongStrength, result.knownWords.toSet())
    }

    suspend fun reloadHistory() {
        historySnapshot = history.snapshot()
        historyVersion += 1
    }

    suspend fun recordOpening(summary: ReadingTextSummary) {
        history.recordOpening(summary.uid, summary.title)
        reloadHistory()
    }

    suspend fun setFinished(uid: String, isFinished: Boolean) {
        history.setFinished(uid, isFinished)
        reloadHistory()
    }

    suspend fun recordPosition(uid: String, paragraph: Int) {
        history.recordPosition(uid, paragraph)
    }

    fun entry(uid: String): ReadingHistory.Entry? = historySnapshot.byUid[uid]

    fun categoryName(id: String?): String? = id?.let { categories.firstOrNull { category -> category.id == it }?.name }
}
