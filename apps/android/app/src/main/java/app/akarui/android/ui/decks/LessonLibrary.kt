package app.akarui.android.ui.decks

import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.LessonPages
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.conflate
import kotlinx.coroutines.withContext

/** Everything below the script picker changes together, including the group counts during a search. */
internal data class LessonLibrary(val library: DeckLibrary, val searchResults: DeckLibrary?) {
    val script: String get() = library.script
}

/**
 * Keep the last complete page while the next script loads. The engine runs one request at a time:
 * skip intermediate taps rather than cancelling a read inside QuickJS or queuing every script.
 */
@Composable
internal fun rememberLessonLibrary(state: AppState, decksVersion: Int, cache: LessonPages, selected: String, query: String): LessonLibrary? {
    var shown by remember { mutableStateOf<LessonLibrary?>(null) }
    var request by remember { mutableStateOf(selected to query) }
    val active by rememberUpdatedState(selected to query)

    // Restore each shelf's query and category together, never a previous category's search.
    LaunchedEffect(selected, query) {
        if (request == active) return@LaunchedEffect
        if (request.first == selected && query.isNotEmpty()) delay(200)
        request = selected to query
    }

    LaunchedEffect(cache, decksVersion) {
        snapshotFlow { request }.conflate().collect { (script, requestedSearch) ->
            val loaded = state.attempt("Loading the lessons") {
                val library = cache.lessons[script] ?: loadLessons(state, script).also { cache.lessons[script] = it }
                val cachedResults = cache.searches[script]
                val results = when {
                    requestedSearch.isEmpty() -> null
                    cachedResults?.search == requestedSearch -> cachedResults
                    else -> loadLessons(state, script, requestedSearch).also { cache.searches[script] = it }
                }
                LessonLibrary(library, results)
            }

            if (loaded != null && active.first == script && active.second == requestedSearch) {
                shown = loaded
            }
        }
    }

    // A warm page can appear on the first frame, even while another script's request finishes.
    val cached = cache.lessons[selected]
    if (cached != null) {
        val results = cache.searches[selected]?.takeIf { it.search == query }
        if (query.isEmpty() || results != null) return remember(cached, results) { LessonLibrary(cached, results) }
    }
    return shown
}

/** Decode the full list of kanji lessons away from the UI thread, including during a page slide. */
internal suspend fun loadLessons(state: AppState, script: String, search: String = ""): DeckLibrary = withContext(Dispatchers.Default) {
    state.engine.send("decks", arguments("script" to script, "search" to search), DeckLibrary.serializer())
}
