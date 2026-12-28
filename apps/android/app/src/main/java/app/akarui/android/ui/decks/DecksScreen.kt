package app.akarui.android.ui.decks

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import app.akarui.android.AppState
import app.akarui.android.ui.LibraryCache
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.theme.Akarui

/**
 * Lessons starts on My Path. Its tabs and detail stack are independent of Cards and the study plan.
 * A deck opens as a page of its own, and Back returns here as it was.
 */
@Composable
internal fun DecksScreen(state: AppState, navigator: Navigator, cache: LibraryCache) {
    val difficultyVersion = state.marks.difficultyVersion
    val catalogue = remember(cache, difficultyVersion) { cache.currentLessons(difficultyVersion) }
    var script by rememberSaveable { mutableStateOf(MY_PATH) }
    val libraryState = rememberSaveableStateHolder()
    var openedDeckId by rememberSaveable { mutableStateOf<String?>(null) }
    /** Goes up whenever a deck of the learner's own is made, changed or deleted, so the library reloads. */
    var decksVersion by remember { mutableIntStateOf(0) }
    val usesAnimations = Akarui.appearance.usesAnimations

    fun lessonChanged() {
        // From My Path, + may create or edit a custom lesson on any of the four shelves.
        // A learner's own lesson never becomes part of the automatic path.
        if (script == MY_PATH) state.libraryScripts.forEach { catalogue.invalidate(it.valueText) }
        else catalogue.invalidate(script)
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
            libraryState.SaveableStateProvider("lesson-library") {
                DeckLibraryPage(
                    state = state,
                    decksVersion = decksVersion,
                    script = script,
                    chooseScript = { script = it },
                    cache = catalogue,
                    open = { openedDeckId = it },
                    created = { newDeckId ->
                        lessonChanged()
                        openedDeckId = newDeckId
                    },
                )
            }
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
