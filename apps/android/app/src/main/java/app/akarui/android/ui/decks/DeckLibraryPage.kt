package app.akarui.android.ui.decks

import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfo
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckLevel
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.ChoiceMenu
import app.akarui.android.ui.components.LearnedCountLine
import app.akarui.android.ui.components.SearchTitleLine
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.rememberClearsFocusOnScroll
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.delay
import kotlinx.serialization.json.JsonPrimitive

/** How long typing must pause before the decks are searched. */
private const val SEARCH_PAUSE_MILLIS = 200L

/**
 * The deck library: the title with search and a New deck button, the level picker with how much of the
 * level is learned, and the decks of the chosen level, or the search results while searching.
 */
@Composable
internal fun DeckLibraryPage(state: AppState, decksVersion: Int, open: (String) -> Unit, created: (String) -> Unit) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    var library by remember { mutableStateOf<DeckLibrary?>(null) }
    var searchResults by remember { mutableStateOf<DeckLibrary?>(null) }
    var query by rememberSaveable { mutableStateOf("") }
    var isMakingNewDeck by remember { mutableStateOf(false) }
    val preferences = remember { state.preferences }
    var chosenLevel by rememberSaveable { mutableIntStateOf(preferences.decksLevel) }
    var levelSlideMovesForward by remember { mutableStateOf(true) }
    val trimmedQuery = query.trim()
    val isSearching = trimmedQuery.isNotEmpty()

    LaunchedEffect(progressVersion, sessionTypesVersion, decksVersion) {
        state.attempt("Loading the lessons") { state.engine.send("decks", arguments(), DeckLibrary.serializer()) }?.let { library = it }
    }

    LaunchedEffect(trimmedQuery, progressVersion, decksVersion) {
        if (!isSearching) {
            searchResults = null
            return@LaunchedEffect
        }

        delay(SEARCH_PAUSE_MILLIS)
        state.attempt("Searching the lessons") {
            state.engine.send("decks", arguments("search" to trimmedQuery), DeckLibrary.serializer())
        }?.let { searchResults = it }
    }

    fun chooseLevel(level: Int) {
        val order = library?.levels.orEmpty().map { it.level }
        levelSlideMovesForward = order.indexOf(level) >= order.indexOf(chosenLevel)
        chosenLevel = level
        preferences.decksLevel = level
    }

    ClosesSearchOnTapOrScroll {
        SearchTitleLine("Lessons", query, { query = it }, prompt = "Search lessons") {
            IconButton(onClick = { isMakingNewDeck = true }) {
                Icon(Icons.Outlined.Add, contentDescription = "New lesson", tint = Akarui.colors.ink)
            }
        }

        val levels = library?.levels.orEmpty()

        if (levels.isNotEmpty()) {
            LevelPicker(levels, chosenLevel, isSearching, choose = ::chooseLevel)
        }

        val shownLibrary = library

        // The decks fade out under the level above them instead of being cut off.
        Box(Modifier.weight(1f).fadingTopEdge(12.dp)) {
            when {
                isSearching -> DeckSearchResults(state, searchResults?.takeIf { it.search == trimmedQuery }?.results, open)
                shownLibrary == null -> CenteredMessage("Getting ready…")
                else -> {
                    val shownLevels = shownLibrary.levels.orEmpty()
                    val level = shownLevels.firstOrNull { it.level == chosenLevel } ?: shownLevels.firstOrNull()
                    LevelDeckList(state, shownLibrary.custom.orEmpty(), level, levelSlideMovesForward, open)
                }
            }
        }
    }

    if (isMakingNewDeck) {
        NewDeckSheet(state, dismiss = { isMakingNewDeck = false }, created = created)
    }
}

/**
 * A full-page column where a tap outside the search field, or scrolling the list, closes the search
 * and its keyboard, as on the iPhone.
 */
@Composable
private fun ClosesSearchOnTapOrScroll(content: @Composable ColumnScope.() -> Unit) {
    val focusManager = LocalFocusManager.current
    val clearsFocusOnScroll = rememberClearsFocusOnScroll()

    Column(
        Modifier
            .fillMaxSize()
            .pointerInput(Unit) { detectTapGestures { focusManager.clearFocus() } }
            .nestedScroll(clearsFocusOnScroll),
        content = content,
    )
}

/**
 * The JLPT level and how much of it is learned. On a phone the level is a small menu with the count
 * beside it, one short line; on wider screens, a segmented control with the count below. While
 * searching, the levels do not apply: the menu is greyed out and the segmented control hidden.
 */
@Composable
private fun LevelPicker(levels: List<DeckLevel>, chosenLevel: Int, isSearching: Boolean, choose: (Int) -> Unit) {
    val choices = levels.map { Choice(JsonPrimitive(it.level), it.name.removePrefix("JLPT ")) }
    val chooseByValue: (String) -> Unit = { value -> choose(value.toIntOrNull() ?: 5) }
    val chosen = levels.firstOrNull { it.level == chosenLevel }
    val isPhoneWidth = !currentWindowAdaptiveInfo().windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)

    @Composable
    fun LearnedCount(modifier: Modifier) {
        if (!isSearching && chosen != null) {
            LearnedCountLine(chosen.learnedCount, chosen.totalCount, modifier)
        }
    }

    if (isPhoneWidth) {
        Row(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
            ChoiceMenu(choices, chosenLevel.toString(), "JLPT level", chooseByValue, isEnabled = !isSearching)
            LearnedCount(Modifier.padding(start = 12.dp))
        }
    } else {
        Column(
            Modifier.fillMaxWidth().padding(vertical = 6.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(10.dp),
        ) {
            if (!isSearching) {
                SegmentedChoice(choices, chosenLevel.toString(), onChoose = chooseByValue)
            }

            LearnedCount(Modifier)
        }
    }
}

/** The editor for a new deck of the learner's own; once the engine has made it, the deck opens. */
@Composable
private fun NewDeckSheet(state: AppState, dismiss: () -> Unit, created: (String) -> Unit) {
    DeckEditor(title = "New lesson", fields = DeckFields.EMPTY, dismiss = dismiss) { fields ->
        val made = state.attempt("Making the lesson") {
            state.engine.send("deck.create", arguments(*fields.engineArguments()), DeckDetail.serializer())
        }

        if (made != null) {
            created(made.id)
        }

        made != null
    }
}
