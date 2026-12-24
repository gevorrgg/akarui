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
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.theme.Akarui

/**
 * Decks: the deck library. One level at a time (N5 to Advanced), its decks as rows, the learner's own
 * decks above them; search finds decks by name, topic, related words, meaning or the kanji itself.
 * A deck opens as a page of its own, and Back returns here as it was.
 */
@Composable
fun DecksScreen(state: AppState, navigator: Navigator) {
    var openedDeckId by rememberSaveable { mutableStateOf<String?>(null) }
    /** Goes up whenever a deck of the learner's own is made, changed or deleted, so the library reloads. */
    var decksVersion by remember { mutableIntStateOf(0) }
    val usesAnimations = Akarui.appearance.usesAnimations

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
                open = { openedDeckId = it },
                created = { newDeckId ->
                    decksVersion += 1
                    openedDeckId = newDeckId
                },
            )
        } else {
            DeckPage(
                state = state,
                navigator = navigator,
                deckId = deckId,
                back = { openedDeckId = null },
                changed = { decksVersion += 1 },
                deleted = {
                    decksVersion += 1
                    openedDeckId = null
                },
            )
        }
    }
}
