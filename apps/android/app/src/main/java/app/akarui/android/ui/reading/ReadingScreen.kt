package app.akarui.android.ui.reading

import android.content.Context
import android.content.SharedPreferences
import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalContext
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.reading.ReadingScript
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
    var hiraganaOnly by rememberSaveable { mutableStateOf(false) }
    val context = LocalContext.current
    val preferences = remember(context) { readingPreferences(context) }
    val usesAnimations = Akarui.appearance.usesAnimations
    val libraryState = rememberSaveableStateHolder()
    // Keep the suggestion outside both AnimatedContent and the disposable first row of the library.
    val suggestions = rememberSaveable(saver = QuickReadingSession.saver) { QuickReadingSession() }

    LaunchedEffect(Unit) {
        // A restored reader can have a new recommendation from a session. Do not discard
        // the whole tab state (including Profile and the library filters) to deliver it.
        reading.pendingText?.let { uid ->
            reading.pendingText = null
            hiraganaOnly = false
            openedTextUid = uid
        }
        reading.open()
    }
    LaunchedEffect(progressVersion) { reading.reloadProfile(state.engine, progressVersion) }

    BackHandler(enabled = openedTextUid != null) { openedTextUid = null }

    // Continue Reading resumes the last edition of this UID, not the current library filter.
    // Store only the display preference: both editions share history and reading position.
    fun open(uid: String, script: ReadingScript?) {
        val key = "hiraganaOnly:$uid"
        hiraganaOnly = when (script) {
            null -> preferences.getBoolean(key, false)
            ReadingScript.Hiragana -> true
            else -> false
        }
        if (script != null) {
            if (hiraganaOnly) preferences.edit().putBoolean(key, true).apply()
            else preferences.edit().remove(key).apply()
        }
        openedTextUid = uid
    }

    AnimatedContent(
        targetState = openedTextUid?.let { it to hiraganaOnly },
        transitionSpec = { sideSlide(movesForward = targetState != null, usesAnimations, shareOfWidth = 4, slideMillis = 260, fadeInMillis = 220) },
        label = "reading",
    ) { edition ->
        if (edition == null) {
            libraryState.SaveableStateProvider("reading-library") {
                ReadingLibraryPage(state, reading, cache, suggestions, open = ::open)
            }
        } else {
            Reader(
                state, reading, edition.first, back = { openedTextUid = null },
                openCharacter = navigator::openCharacter, openWord = navigator::openWord,
                practise = { words -> navigator.startSession(focus = SessionFocus(words = words)) },
                hiraganaOnly = edition.second,
            )
        }
    }
}

/** The reading choices kept on the device, as the Mac keeps them in its defaults. */
internal fun readingPreferences(context: Context): SharedPreferences = context.getSharedPreferences("reading", Context.MODE_PRIVATE)
