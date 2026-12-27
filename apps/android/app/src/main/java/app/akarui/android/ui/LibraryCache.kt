package app.akarui.android.ui

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.ui.cards.CardFilters

/**
 * One unfiltered result per script and page. Keep them across Cards ↔ Lessons, not across study
 * sessions or progress changes. Only query parameters are retained, never search results.
 */
internal class LibraryCache(val cardFilters: CardFilters) {
    val cards = mutableMapOf<String, BrowseState>()
    val lessons = mutableMapOf<String, DeckLibrary>()
}

/** Shared by both pages while the navigation shell is on screen. */
@Composable
internal fun rememberLibraryCache(state: AppState): LibraryCache {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    val settings by state.settings.collectAsStateWithLifecycle()
    val cardFilters = rememberSaveable(saver = CardFilters.saver) { CardFilters() }
    return remember(progressVersion, sessionTypesVersion, settings?.study) { LibraryCache(cardFilters) }
}
