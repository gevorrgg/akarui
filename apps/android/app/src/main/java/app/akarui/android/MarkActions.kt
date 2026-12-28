package app.akarui.android

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.setValue
import app.akarui.android.protocol.MarkState
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/** Each tap sets just one field. Replaying pending writes over the last commit preserves rapid
 * taps on either button even when a previous save fails or a sheet closes while saving. */
internal class MarkActions(private val state: AppState) {
    private val writer = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private val writeLock = Mutex()
    private val edits = mutableStateMapOf<String, MarkEdits>()

    /** Only collection pages need to reload membership. Never replace a question or its input. */
    var version by mutableIntStateOf(0)
        private set

    /** Flags don't change membership of a Saved shelf or its eligible exam pool. */
    var savedVersion by mutableIntStateOf(0)
        private set

    /** Only a flag edit can change review priorities in a cached lesson catalogue. */
    var difficultyVersion by mutableIntStateOf(0)
        private set

    fun current(original: MarkState) = edits[original.id]?.displayed ?: original

    /** A newly launched collection or outgoing folder sync must include all earlier taps. */
    suspend fun awaitWrites() {
        writeLock.withLock { }
    }

    /** A sync, restore or session close can replace the projections that supplied these marks. */
    fun invalidate() {
        for (id in edits.filterValues { it.pending.isEmpty() }.keys) edits.remove(id)
    }

    /** A real review can retire a difficult flag. Never override a newer manual change. */
    fun acceptReview(mark: MarkState?, versionAtSubmission: Int) {
        if (mark == null || version != versionAtSubmission) return
        val previous = edits[mark.id] ?: return
        if (previous.pending.isEmpty() && previous.confirmed != mark) edits[mark.id] = MarkEdits(mark)
    }

    fun toggle(original: MarkState, field: MarkField) {
        val id = original.id
        val previous = edits[id] ?: MarkEdits(original)
        val change = MarkChange(field, !field.isOn(previous.displayed))
        edits[id] = previous.copy(pending = previous.pending + change)
        if (field == MarkField.Saved) savedVersion++
        writer.launch {
            writeLock.withLock {
                val saved = state.attempt("Saving your mark") {
                    val request = arguments("id" to id, "field" to field.key, "value" to change.value)
                    state.engine.send("marks.set", request, MarkState.serializer())
                }
                val latest = edits.getValue(id)
                edits[id] = MarkEdits(saved ?: latest.confirmed, latest.pending.drop(1))
                if (saved != null && field == MarkField.Difficult) difficultyVersion++
                if (latest.pending.size == 1) version++
            }
        }
    }
}

internal enum class MarkField(val key: String) {
    Difficult("difficult"), Saved("saved");

    fun isOn(mark: MarkState) = if (this == Difficult) mark.difficult else mark.saved
}

private data class MarkChange(val field: MarkField, val value: Boolean) {
    fun applyTo(mark: MarkState): MarkState = when (field) {
        MarkField.Difficult -> mark.copy(difficult = value)
        MarkField.Saved -> mark.copy(saved = value)
    }
}

private data class MarkEdits(val confirmed: MarkState, val pending: List<MarkChange> = emptyList()) {
    val displayed = pending.fold(confirmed) { mark, change -> change.applyTo(mark) }
}
