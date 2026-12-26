package app.akarui.android.ui.decks

import androidx.compose.animation.ExperimentalSharedTransitionApi
import androidx.compose.animation.animateBounds
import androidx.compose.animation.animateContentSize
import androidx.compose.animation.core.tween
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.ui.layout.LookaheadScope
import androidx.compose.ui.platform.testTag
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.heightIn
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.layout.SubcomposeLayout
import androidx.compose.ui.unit.Constraints
import app.akarui.android.ui.components.LibraryScripts
import app.akarui.android.ui.components.SegmentedTrack
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.runtime.Composable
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
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckLevel
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.LibraryCache
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.ChoiceMenu
import app.akarui.android.ui.components.LearnedCountLine
import app.akarui.android.ui.components.HeaderSearch
import app.akarui.android.ui.components.PageHeader
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.rememberClearsFocusOnScroll
import app.akarui.android.ui.theme.Akarui
import kotlinx.serialization.json.JsonPrimitive

/**
 * The deck library: the title with search and a New deck button, the level picker with how much of the
 * level is learned, and the decks of the chosen level, or the search results while searching.
 */
@Composable
internal fun DeckLibraryPage(
    state: AppState,
    decksVersion: Int,
    script: String,
    cache: LibraryCache,
    chosenKanaGroups: Map<String, Int>,
    chooseKanaGroup: (Int) -> Unit,
    open: (String) -> Unit,
    created: (String) -> Unit,
) {
    var query by rememberSaveable { mutableStateOf("") }
    val shown = rememberLessonLibrary(state, decksVersion, cache, query.trim())
    val library = shown?.library
    var isMakingNewDeck by rememberSaveable(script) { mutableStateOf(false) }
    val preferences = remember { state.preferences }
    var chosenKanjiLevel by rememberSaveable { mutableIntStateOf(preferences.decksLevel) }
    val levels = library?.levels.orEmpty()
    val isKana = library?.isKana == true
    val chosenLevel = if (isKana) {
        val chosen = chosenKanaGroups[shown.script]
        val next = levels.firstOrNull { level -> level.decks.any { it.isNext } }
        levels.firstOrNull { it.level == chosen }?.level ?: next?.level ?: levels.firstOrNull()?.level ?: chosenKanjiLevel
    } else {
        chosenKanjiLevel
    }
    var levelSlideMovesForward by remember { mutableStateOf(true) }
    val isSearching = query.isNotBlank()

    fun chooseLevel(level: Int) {
        if (shown?.script != state.libraryScript || isSearching) return
        val order = levels.map { it.level }
        levelSlideMovesForward = order.indexOf(level) >= order.indexOf(chosenLevel)
        if (isKana) {
            chooseKanaGroup(level)
        } else {
            chosenKanjiLevel = level
            preferences.decksLevel = level
        }
    }

    ClosesSearchOnTapOrScroll {
        PageHeader("Lessons", HeaderSearch(query, { query = it }, "Search lessons")) {
            IconButton(onClick = { isMakingNewDeck = true }) {
                Icon(Icons.Outlined.Add, contentDescription = "New lesson", tint = Akarui.colors.ink)
            }
        }

        LibraryPickers(script, { state.libraryScript = it }, levels, chosenLevel, isSearching, isKana, choose = ::chooseLevel)

        // The decks fade out under the level above them instead of being cut off.
        Box(Modifier.weight(1f).fadingTopEdge(12.dp)) {
            if (shown == null) {
                CenteredMessage("Getting ready…")
            } else {
                val level = levels.firstOrNull { it.level == chosenLevel } ?: levels.firstOrNull()
                LessonList(state, shown, level, levelSlideMovesForward, open)
            }
        }
    }

    // The outgoing library can stay visible briefly during a script change. Never edit in its script.
    if (isMakingNewDeck && library != null && library.script == script) {
        NewDeckSheet(state, library, dismiss = { isMakingNewDeck = false }, created = created)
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
 * The script remains available during search. Only the level or kana group picker is disabled.
 */
@OptIn(ExperimentalSharedTransitionApi::class)
@Composable
private fun LibraryPickers(
    script: String,
    chooseScript: (String) -> Unit,
    levels: List<DeckLevel>,
    chosenLevel: Int,
    isSearching: Boolean,
    isKana: Boolean,
    choose: (Int) -> Unit,
) {
    val choices = levels.map { Choice(JsonPrimitive(it.level), it.name.removePrefix("JLPT ")) }
    val chooseByValue: (String) -> Unit = { value -> value.toIntOrNull()?.let(choose) }
    val chosen = levels.firstOrNull { it.level == chosenLevel }
    val usesMotion = Akarui.appearance.usesAnimations
    val gap = 12.dp
    Column(
        Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 6.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        // Let the actual controls determine where the line breaks. Compose's animations also
        // respect the device animator duration scale, including Android's Remove animations.
        LookaheadScope {
            val movement = if (usesMotion) Modifier.animateBounds(this, boundsTransform = { _, _ -> tween(200) }) else Modifier
            val resize = if (usesMotion) Modifier.animateContentSize(tween(200), alignment = Alignment.TopCenter) else Modifier
            FlowRow(
                Modifier.fillMaxWidth().then(resize).testTag("Lesson pickers"),
                horizontalArrangement = Arrangement.spacedBy(gap, Alignment.CenterHorizontally),
                verticalArrangement = Arrangement.spacedBy(gap),
            ) {
                LessonPicker(LibraryScripts, script, "Script", chooseScript, movement.testTag("Lesson script"))
                if (choices.isNotEmpty()) {
                    LessonPicker(
                        choices, chosenLevel.toString(), if (isKana) "Kana group" else "JLPT level",
                        chooseByValue, movement.testTag("Lesson level"), enabled = !isSearching,
                    )
                }
            }
        }
        if (!isSearching && chosen != null) LearnedCountLine(chosen.learnedCount, chosen.totalCount)
    }
}

/**
 * A group occupies only its natural width. Use a menu only when the segments would overflow
 * even on a line of their own, for example at a large system font size.
 */
@Composable
private fun LessonPicker(
    choices: List<Choice>,
    selected: String,
    label: String,
    choose: (String) -> Unit,
    modifier: Modifier,
    enabled: Boolean = true,
) {
    SubcomposeLayout(modifier.heightIn(min = 40.dp)) { constraints ->
        val track = subcompose("segments") {
            SegmentedTrack(choices, selected, choose, Modifier.alpha(if (enabled) 1f else 0.5f), enabled)
        }.single().measure(Constraints())
        val control = if (track.width <= constraints.maxWidth) track else {
            subcompose("menu") {
                ChoiceMenu(choices, selected, label, choose, isEnabled = enabled)
            }.single().measure(constraints.copy(minWidth = 0, minHeight = 0))
        }
        val height = maxOf(control.height, track.height).coerceIn(constraints.minHeight, constraints.maxHeight)
        val width = control.width.coerceIn(constraints.minWidth, constraints.maxWidth)
        layout(width, height) {
            control.placeRelative((width - control.width) / 2, (height - control.height) / 2)
        }
    }
}

/** The editor for a new deck of the learner's own; once the engine has made it, the deck opens. */
@Composable
private fun NewDeckSheet(state: AppState, library: DeckLibrary, dismiss: () -> Unit, created: (String) -> Unit) {
    DeckEditor(title = "New lesson", fields = DeckFields(library.script), labels = library.editor, dismiss = dismiss) { fields ->
        val made = state.attempt("Making the lesson") {
            state.engine.send("deck.create", arguments(*fields.engineArguments()), DeckDetail.serializer())
        }

        if (made != null) {
            created(made.id)
        }

        made != null
    }
}
