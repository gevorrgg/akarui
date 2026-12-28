package app.akarui.android.ui

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.HomeState
import app.akarui.android.protocol.StatisticsState
import app.akarui.android.ui.cards.CardShelfSnapshot
import app.akarui.android.ui.exercises.ExercisesState
import app.akarui.android.ui.reading.LibraryTextPages
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.ui.cards.CardFilters

/**
 * Keep the last projections across Cards ↔ Lessons, not across study sessions or progress changes.
 * Only the user's controls and scroll positions survive recreation, never dictionary results.
 */
internal class LibraryCache(val cardFilters: CardFilters) {
    val cards = mutableMapOf<String, CardShelfSnapshot>()
    val home = PageProjection<HomeState>()
    val statistics = PageProjection<StatisticsState>()
    val exercises = PageProjection<ExercisesState>()
    var reading: LibraryTextPages? = null
    private var lessonRevision: Pair<Int, Long>? = null
    private var lessonPages = LessonPages()

    /** A flag can move a review earlier. A bookmark cannot. Recheck time on entry, not on resize. */
    fun currentLessons(difficultyVersion: Int): LessonPages {
        val revision = difficultyVersion to System.currentTimeMillis() / 60_000L
        if (lessonRevision != revision) {
            lessonRevision = revision
            lessonPages = LessonPages()
        }
        return lessonPages
    }
}

/** A replacement never invalidates Cards or presents an old, still-in-flight lesson request. */
internal class LessonPages {
    val lessons = mutableMapOf<String, DeckLibrary>()
    /** One recent search per category allows Back to restore results without showing the full list first. */
    val searches = mutableMapOf<String, DeckLibrary>()

    fun invalidate(script: String) {
        lessons.remove(script)
        searches.remove(script)
    }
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
