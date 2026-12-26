package app.akarui.android.ui.decks

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import app.akarui.android.AppState
import app.akarui.android.ui.LibraryCache
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.theme.Akarui

/**
 * Lessons for the current script, one JLPT level or kana group at a time.
 * A deck opens as a page of its own, and Back returns here as it was.
 */
@Composable
internal fun DecksScreen(state: AppState, navigator: Navigator, cache: LibraryCache) {
    val script = state.libraryScript
    var openedDeckId by rememberSaveable(script) { mutableStateOf<String?>(null) }
    // Each kana chart keeps its group during a switch, separately from the saved JLPT level.
    var kanaGroups by rememberSaveable { mutableStateOf<Map<String, Int>>(emptyMap()) }
    /** Goes up whenever a deck of the learner's own is made, changed or deleted, so the library reloads. */
    var decksVersion by remember { mutableIntStateOf(0) }
    val usesAnimations = Akarui.appearance.usesAnimations

    fun lessonChanged() {
        cache.lessons.remove(script)
        decksVersion += 1
    }

    BackHandler(enabled = openedDeckId != null) { openedDeckId = null }

    AnimatedContent(
        targetState = openedDeckId,
        transitionSpec = {
            val movesForward = targetState != null
            sideSlide(movesForward, usesAnimations, shareOfWidth = 4, slideMillis = 260, fadeInMillis = 220)
        },
        label = "decks",
    ) { deckId ->
        if (deckId == null) {
            DeckLibraryPage(
                state = state,
                decksVersion = decksVersion,
                script = script,
                cache = cache,
                chosenKanaGroups = kanaGroups,
                chooseKanaGroup = { chosen -> kanaGroups = kanaGroups + (script to chosen) },
                open = { openedDeckId = it },
                created = { newDeckId ->
                    lessonChanged()
                    openedDeckId = newDeckId
                },
            )
        } else {
            DeckPage(
                state = state,
                navigator = navigator,
                deckId = deckId,
                back = { openedDeckId = null },
                changed = ::lessonChanged,
                deleted = {
                    lessonChanged()
                    openedDeckId = null
                },
            )
        }
    }
}
