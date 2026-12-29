package app.akarui.android.ui.reading

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.Saver
import androidx.compose.runtime.setValue
import app.akarui.android.reading.QuickReadingChoice
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/**
 * A suggestion belongs to the Reading screen, not to the visible lifetime of a lazy row. Save just
 * its summary and the cycle's stable UIDs, never a reader document, database handle or pending job.
 */
internal class QuickReadingSession {
    @Serializable
    private data class Snapshot(
        val choice: QuickReadingChoice? = null,
        val offeredUids: Set<String> = emptySet(),
        val foundNothing: Boolean = false,
    )

    private var snapshot by mutableStateOf(Snapshot())
    private var generation = 0
    var isChoosing by mutableStateOf(false)
        private set

    val choice get() = snapshot.choice
    val foundNothing get() = snapshot.foundNothing

    /** Called only on a real preference change, never when restoring the screen. */
    fun reset() {
        generation++
        isChoosing = false
        snapshot = Snapshot()
    }

    /** Commit the choice and its skip list together, and only if this request is still current. */
    suspend fun find(choose: suspend (Set<String>) -> QuickReadingChoice?) {
        if (isChoosing) return
        val request = ++generation
        isChoosing = true
        try {
            var skipped = snapshot.offeredUids
            var next = choose(skipped)
            currentCoroutineContext().ensureActive()
            if (request != generation) return

            if (next == null && skipped.isNotEmpty()) {
                skipped = emptySet()
                next = choose(skipped)
                currentCoroutineContext().ensureActive()
                if (request != generation) return
            }

            snapshot = if (next == null) Snapshot(foundNothing = true) else Snapshot(next, skipped + next.text.uid)
        } finally {
            if (request == generation) isChoosing = false
        }
    }

    companion object {
        val saver = Saver<QuickReadingSession, String>(
            save = { Json.encodeToString(Snapshot.serializer(), it.snapshot) },
            restore = { saved ->
                QuickReadingSession().apply {
                    snapshot = Json.decodeFromString(Snapshot.serializer(), saved)
                }
            },
        )
    }
}
