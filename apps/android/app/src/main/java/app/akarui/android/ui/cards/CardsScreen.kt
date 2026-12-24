package app.akarui.android.ui.cards

import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.slideOutHorizontally
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.CharacterTile
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CharacterPeekCard
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.tapOrPeek
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.theme.Akarui
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfo
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalFocusManager
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.ui.components.ChoiceMenu
import app.akarui.android.ui.components.LearnedCountLine
import app.akarui.android.ui.components.SearchTitleLine
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.rememberClearsFocusOnScroll
import kotlinx.coroutines.delay
import kotlinx.serialization.json.JsonPrimitive

/** What the learner asked to see: a script, a level, a filter and a search. */
@Immutable
private data class CardQuery(val script: String, val level: Int = 5, val filter: String = "all", val search: String = "")

private val Scripts = listOf(
    Choice(JsonPrimitive("kanji"), "Kanji"),
    Choice(JsonPrimitive("hiragana"), "Hiragana"),
    Choice(JsonPrimitive("katakana"), "Katakana"),
)

/**
 * All characters, by level, with a line under each that grows as it becomes familiar. Choosing a
 * level slides the new cards in like the next slide; the controls stay where they are.
 */
@Composable
fun CardsScreen(state: AppState, navigator: Navigator) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val settings by state.settings.collectAsStateWithLifecycle()
    var query by remember { mutableStateOf(CardQuery(script = settings?.study?.script ?: "kanji")) }
    var typedSearch by remember { mutableStateOf("") }
    var browse by remember { mutableStateOf<BrowseState?>(null) }
    var slideDirection by remember { mutableStateOf(1) }

    LaunchedEffect(query, progressVersion) {
        val request = arguments("script" to query.script, "level" to query.level, "filter" to query.filter, "search" to query.search)
        state.attempt("Loading the cards") { state.engine.send("browse", request, BrowseState.serializer()) }?.let { browse = it }
    }

    // Searches when typing pauses, not on every key.
    LaunchedEffect(typedSearch) {
        delay(250)
        query = query.copy(search = typedSearch)
    }

    fun change(choices: List<Choice>, before: String, after: String, update: (CardQuery) -> CardQuery) {
        val values = choices.map { it.valueText }
        slideDirection = if (values.indexOf(after) >= values.indexOf(before)) 1 else -1
        query = update(query)
    }

    val isCompact = !currentWindowAdaptiveInfo().windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    val focusManager = LocalFocusManager.current
    val clearsFocusOnScroll = rememberClearsFocusOnScroll()

    Column(
        Modifier
            .fillMaxSize()
            // A tap anywhere else on the page closes the search, as on the iPhone.
            .pointerInput(Unit) { detectTapGestures { focusManager.clearFocus() } }
            .nestedScroll(clearsFocusOnScroll),
    ) {
        SearchTitleLine("Cards", typedSearch, { typedSearch = it }, prompt = "Meaning, reading or kanji")

        val shown = browse
        val levels = shown?.levels.orEmpty()
        val chooseScript: (String) -> Unit = { script -> change(Scripts, query.script, script) { it.copy(script = script) } }
        val chooseLevel: (String) -> Unit = { level -> change(levels, query.level.toString(), level) { it.copy(level = level.toInt()) } }
        val chooseFilter: (String) -> Unit = { filter -> change(shown?.filters.orEmpty(), query.filter, filter) { it.copy(filter = filter) } }

        if (isCompact) {
            // On a phone the three choices are small menus in one line, with the count after them:
            // three rows of segments left no room for the cards, the phone on its side least of all.
            Row(
                Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()).padding(horizontal = 16.dp, vertical = 6.dp),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                ChoiceMenu(Scripts, query.script, "Script", chooseScript)
                if (query.script == "kanji" && levels.isNotEmpty()) ChoiceMenu(levels, query.level.toString(), "Level", chooseLevel)
                shown?.let { if (it.filters.isNotEmpty()) ChoiceMenu(it.filters, it.filter, "Show", chooseFilter) }
                shown?.let { CountLine(it, Modifier.padding(start = 6.dp)) }
            }
        } else {
            // Wide: the choices as segments in centred rows that wrap, as on the Mac and iPad.
            FlowRow(
                Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp),
                horizontalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterHorizontally),
                verticalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                SegmentedChoice(Scripts, query.script, onChoose = chooseScript)
                if (query.script == "kanji" && levels.isNotEmpty()) SegmentedChoice(levels, query.level.toString(), onChoose = chooseLevel)
                shown?.let { if (it.filters.isNotEmpty()) SegmentedChoice(it.filters, it.filter, onChoose = chooseFilter) }
            }
            shown?.let { CountLine(it, Modifier.align(Alignment.CenterHorizontally).padding(bottom = 4.dp)) }
        }

        val shownBrowse = browse ?: return@Column
        val usesAnimations = Akarui.appearance.usesAnimations
        val groupKey = Triple(shownBrowse.script, shownBrowse.level, shownBrowse.filter)

        AnimatedContent(
            targetState = shownBrowse,
            contentKey = { Triple(it.script, it.level, it.filter) },
            transitionSpec = {
                if (!usesAnimations) {
                    EnterTransition.None togetherWith ExitTransition.None
                } else {
                    val entering = slideInHorizontally(tween(240)) { width -> slideDirection * width / 6 } + fadeIn(tween(240))
                    val leaving = slideOutHorizontally(tween(240)) { width -> -slideDirection * width / 6 } + fadeOut(tween(160))
                    entering togetherWith leaving
                }
            },
            label = "cards $groupKey",
        ) { shown ->
            TileGrid(state, shown.tiles, onOpen = navigator::openCharacter)
        }
    }
}

/** "0 of 79 learned"; from an engine without those counts, its own count of the cards. */
@Composable
private fun CountLine(browse: BrowseState, modifier: Modifier = Modifier) {
    if (browse.learnedCount != null && browse.totalCount != null) {
        LearnedCountLine(browse.learnedCount, browse.totalCount, modifier)
    } else {
        MutedText(browse.countText, modifier, fontSize = 13.sp)
    }
}

@Composable
private fun TileGrid(state: AppState, tiles: List<CharacterTile>, onOpen: (String) -> Unit) {
    LazyVerticalGrid(
        columns = GridCells.Adaptive(minSize = 72.dp),
        // The cards fade out under the choices above them instead of being cut off.
        modifier = Modifier.fillMaxSize().fadingTopEdge(14.dp),
        contentPadding = PaddingValues(start = 16.dp, end = 16.dp, top = 14.dp, bottom = 16.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        items(tiles, key = { it.symbol }) { tile ->
            Tile(state, tile, onOpen)
        }
    }
}

@Composable
private fun Tile(state: AppState, tile: CharacterTile, onOpen: (String) -> Unit) {
    val colors = Akarui.colors
    val shape = RoundedCornerShape(16.dp)
    val description = if (tile.isIntroduced) "${tile.symbol}, ${(tile.strength * 100).toInt()}% strong" else "${tile.symbol}, not studied yet"

    Box(
        modifier = Modifier
            .size(72.dp)
            .background(colors.surface, shape)
            .border(1.dp, colors.ghost, shape)
            .clip(shape)
            // A tap opens the character; holding it shows its card until the finger lifts, as on the Mac.
            .tapOrPeek("Open ${tile.symbol}", onTap = { onOpen(tile.symbol) }) { CharacterPeekCard(state, tile.symbol) }
            .semantics { contentDescription = description },
        contentAlignment = Alignment.Center,
    ) {
        JapaneseText(tile.symbol, fontSize = 32.sp, modifier = Modifier.alpha(if (tile.isIntroduced) 1f else 0.55f))

        if (tile.isIntroduced) {
            val share = tile.strength.coerceIn(0.08, 1.0).toFloat()
            Box(
                Modifier
                    .align(Alignment.BottomStart)
                    .padding(start = 12.dp, bottom = 8.dp)
                    .widthIn(max = 48.dp)
                    .fillMaxWidth(share)
                    .height(4.dp)
                    .background(colors.good, RoundedCornerShape(2.dp)),
            )
        }
    }
}
