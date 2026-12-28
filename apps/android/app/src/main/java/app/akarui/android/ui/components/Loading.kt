package app.akarui.android.ui.components

import app.akarui.android.ui.AwaitFirstContent
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.MutableState
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import kotlinx.coroutines.CancellationException

/** What a page has loaded from the engine: nothing yet, the data, or what went wrong. */
sealed interface Loaded<out Value> {
    data object Loading : Loaded<Nothing>
    data class Ready<Value>(val value: Value) : Loaded<Value>
    data class Failed(val message: String) : Loaded<Nothing>
}

/**
 * Loads a page's data from the engine whenever one of the keys changes, keeping the previous data
 * on screen until the new data is there, so a reload never flashes an empty page.
 */
@Composable
fun <Value> rememberLoaded(vararg keys: Any?, load: suspend () -> Value): MutableState<Loaded<Value>> {
    val loaded = remember { mutableStateOf<Loaded<Value>>(Loaded.Loading) }

    LaunchedEffect(*keys) {
        loaded.value = try {
            Loaded.Ready(load())
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            Loaded.Failed(error.message ?: error.toString())
        }
    }

    return loaded
}

/** Shows the data when it is there, a quiet message otherwise. */
@Composable
fun <Value> ShowLoaded(loaded: Loaded<Value>, content: @Composable (Value) -> Unit) {
    when (loaded) {
        is Loaded.Loading -> {
            AwaitFirstContent()
            CenteredMessage("Getting ready…")
        }
        is Loaded.Failed -> CenteredMessage("Something went wrong: ${loaded.message}")
        is Loaded.Ready -> content(loaded.value)
    }
}
