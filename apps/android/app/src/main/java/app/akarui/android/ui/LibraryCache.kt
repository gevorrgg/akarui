package app.akarui.android.ui

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.DeckLibrary

/**
 * One unfiltered result per script and page. Keep them across Cards ↔ Lessons, not across study
 * sessions or progress changes. Searches and individual characters never enter this cache.
 */
internal class LibraryCache {
    val cards = mutableMapOf<String, BrowseState>()
    val lessons = mutableMapOf<String, DeckLibrary>()
}

/** Shared by both pages while the navigation shell is on screen. */
@Composable
internal fun rememberLibraryCache(state: AppState): LibraryCache {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    val settings by state.settings.collectAsStateWithLifecycle()
    return remember(progressVersion, sessionTypesVersion, settings?.study) { LibraryCache() }
}
