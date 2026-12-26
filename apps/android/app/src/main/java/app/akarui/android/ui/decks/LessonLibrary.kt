package app.akarui.android.ui.decks

import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.LibraryCache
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
internal fun rememberLessonLibrary(state: AppState, decksVersion: Int, cache: LibraryCache, query: String): LessonLibrary? {
    var shown by remember { mutableStateOf<LessonLibrary?>(null) }
    var search by remember { mutableStateOf("") }

    LaunchedEffect(query) {
        if (query.isNotEmpty()) delay(200)
        search = query
    }

    LaunchedEffect(cache, decksVersion) {
        val recentSearches = mutableMapOf<String, DeckLibrary>()

        snapshotFlow { state.libraryScript to search }.conflate().collect { (script, requestedSearch) ->
            val loaded = state.attempt("Loading the lessons") {
                val library = cache.lessons[script] ?: loadLessons(state, script).also { cache.lessons[script] = it }
                val cachedResults = recentSearches[script]
                val results = when {
                    requestedSearch.isEmpty() -> null
                    cachedResults?.search == requestedSearch -> cachedResults
                    else -> loadLessons(state, script, requestedSearch).also { recentSearches[script] = it }
                }
                LessonLibrary(library, results)
            }

            if (loaded != null && state.libraryScript == script && search == requestedSearch) {
                shown = loaded
            }
        }
    }

    // A warm page can appear on the first frame, even while another script's request finishes.
    if (query.isEmpty()) {
        cache.lessons[state.libraryScript]?.let { return LessonLibrary(it, null) }
    }
    return shown
}

/** Decode the full list of kanji lessons away from the UI thread, including during a page slide. */
private suspend fun loadLessons(state: AppState, script: String, search: String = ""): DeckLibrary = withContext(Dispatchers.Default) {
    state.engine.send("decks", arguments("script" to script, "search" to search), DeckLibrary.serializer())
}
