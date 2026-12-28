package app.akarui.android.ui.reading

import android.content.Context
import android.content.SharedPreferences
import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.LibraryCache
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.theme.Akarui

/**
 * Reading. Quick Reading at the top: Find a Text chooses the best text of the library for the learner
 * now, with topic, difficulty, length and script as optional settings. Below it, what was read lately,
 * and the whole library with its filters; the search finds texts by title, author, word or kanji. A
 * text opens in the reader, and Back returns here as it was.
 */
@Composable
internal fun ReadingScreen(state: AppState, navigator: Navigator, cache: LibraryCache) {
    val reading = state.reading
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    // A text asked for from elsewhere (a notification, or a debug launch) opens at once, only once.
    var openedTextUid by rememberSaveable { mutableStateOf(reading.pendingText.also { reading.pendingText = null }) }
    val usesAnimations = Akarui.appearance.usesAnimations

    LaunchedEffect(Unit) { reading.open() }
    LaunchedEffect(progressVersion) { reading.reloadProfile(state.engine, progressVersion) }

    BackHandler(enabled = openedTextUid != null) { openedTextUid = null }

    AnimatedContent(
        targetState = openedTextUid,
        transitionSpec = { sideSlide(movesForward = targetState != null, usesAnimations, shareOfWidth = 4, slideMillis = 260, fadeInMillis = 220) },
        label = "reading",
    ) { uid ->
        if (uid == null) {
            ReadingLibraryPage(state, reading, cache, open = { openedTextUid = it })
        } else {
            Reader(state, reading, uid, back = { openedTextUid = null }, openCharacter = navigator::openCharacter, openWord = navigator::openWord) { words ->
                navigator.startSession(focus = SessionFocus(words = words))
            }
        }
    }
}

/** The reading choices kept on the device, as the Mac keeps them in its defaults. */
internal fun readingPreferences(context: Context): SharedPreferences = context.getSharedPreferences("reading", Context.MODE_PRIVATE)
