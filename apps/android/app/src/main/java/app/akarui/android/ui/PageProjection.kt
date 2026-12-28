package app.akarui.android.ui

import androidx.compose.runtime.*
import app.akarui.android.ui.components.Loaded
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** One lightweight projection per destination, discarded with the shell's learner revision.
 * Time-sensitive pages recheck the clock on entry, never from a timer or a layout pass. */
internal class PageProjection<Value> {
    private var cachedKey: Any? = null
    private var cachedMinute = -1L
    private var cached: Loaded.Ready<Value>? = null

    fun find(key: Any, minute: Long) = cached?.takeIf { key == cachedKey && minute == cachedMinute }

    fun store(key: Any, minute: Long, result: Loaded.Ready<Value>) {
        cachedKey = key
        cachedMinute = minute
        cached = result
    }
}

/** Keep the currently composed page while refreshing it. On reentry prefer a matching snapshot.
 * Cancelled requests cannot publish results: decoding completes before the main-thread commit. */
@Composable
internal fun <Value : Any> rememberProjection(
    projection: PageProjection<Value>,
    key: Any,
    initial: Value? = null,
    load: suspend () -> Value,
): Loaded<Value> {
    val minute = remember(projection, key) { System.currentTimeMillis() / 60_000L }
    val warm = projection.find(key, minute)
    var shown by remember { mutableStateOf<Loaded<Value>>(warm ?: initial?.let { Loaded.Ready(it) } ?: Loaded.Loading) }
    LaunchedEffect(projection, key) {
        try {
            val ready = warm ?: Loaded.Ready(initial ?: withContext(Dispatchers.Default) { load() })
            projection.store(key, minute, ready)
            shown = ready
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (failure: Exception) {
            shown = Loaded.Failed(failure.message ?: failure.toString())
        }
    }
    return warm ?: shown
}
