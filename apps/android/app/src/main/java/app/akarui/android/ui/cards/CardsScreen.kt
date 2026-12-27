package app.akarui.android.ui.cards

import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.listSaver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.CardShelf
import app.akarui.android.protocol.CharacterTile
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.LibraryCache
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CharacterPeekCard
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.components.tapOrPeek
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.theme.Akarui
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfoV2
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.unit.Dp
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.ui.components.ChoiceMenu
import app.akarui.android.ui.components.LearnedCountLine
import app.akarui.android.ui.components.LibraryScriptPicker
import app.akarui.android.ui.components.LibraryScripts
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.rememberClearsFocusOnScroll
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.conflate
import kotlinx.coroutines.withContext

/** The choices local to Cards. The script is shared with Lessons. */
@Immutable
internal data class CardQuery(val level: Int = 5, val filter: String = "all", val search: String = "")

private val InitialQuery = CardQuery()

/** The navigation shell owns these values even when the outgoing Cards composition is disposed.
 * Save the typed text, not a potentially stale result from the debounced search. */
internal class CardFilters(initial: CardQuery = InitialQuery) {
    val query = mutableStateOf(initial)
    val typedSearch = mutableStateOf(initial.search)

    fun reset() {
        query.value = InitialQuery
        typedSearch.value = ""
    }

    companion object {
        val saver = listSaver<CardFilters, Any>(
            save = { listOf(it.query.value.level, it.query.value.filter, it.typedSearch.value) },
            restore = { CardFilters(CardQuery(it[0] as Int, it[1] as String, it[2] as String)) },
        )
    }
}

/**
 * All characters, by level, with a line under each that grows as it becomes familiar. Choosing a
 * level slides the new cards in like the next slide; the controls stay where they are.
 */
@Composable
internal fun CardsScreen(state: AppState, navigator: Navigator, cache: LibraryCache) {
    var collections by rememberSaveable { mutableStateOf(false) }
    val pages = rememberSaveableStateHolder()
    pages.SaveableStateProvider(collections) {
        if (collections) {
            CollectionBrowser(state, navigator) { collections = false }
        } else {
            CharacterLibrary(state, navigator, cache) { collections = true }
        }
    }
}

/** Collection searches are independent of this shelf, including its exam scope and scroll. */
@Composable
private fun CharacterLibrary(state: AppState, navigator: Navigator, cache: LibraryCache, openCollections: () -> Unit) {
    val script = state.libraryScript
    var query by cache.cardFilters.query
    var typedSearch by cache.cardFilters.typedSearch
    var lastPage by remember(cache) { mutableStateOf(cache.cards[script]) }
    val browse = if (query == InitialQuery) cache.cards[script] ?: lastPage else lastPage
    var slideDirection by remember { mutableStateOf(1) }

    LaunchedEffect(cache) {
        // Let one request finish instead of cancelling QuickJS on each tap. Skip obsolete choices.
        snapshotFlow { state.libraryScript to query }.conflate().collect { (requestedScript, requestedQuery) ->
            val cached = cache.cards[requestedScript].takeIf { requestedQuery == InitialQuery }
            val loaded = cached ?: state.attempt("Loading the cards") {
                loadCards(state, requestedScript, requestedQuery)
            } ?: return@collect
            if (requestedQuery == InitialQuery) cache.cards[requestedScript] = loaded
            if (state.libraryScript == requestedScript && query == requestedQuery) lastPage = loaded
        }
    }

    // Searches when typing pauses, not on every key.
    LaunchedEffect(typedSearch) {
        if (typedSearch.isNotEmpty()) delay(250)
        query = query.copy(search = typedSearch.trim())
    }

    fun change(choices: List<Choice>, before: String, after: String, update: () -> Unit) {
        val values = choices.map { it.valueText }
        slideDirection = if (values.indexOf(after) >= values.indexOf(before)) 1 else -1
        update()
    }

    val isCompact = !currentWindowAdaptiveInfoV2().windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    val focusManager = LocalFocusManager.current
    val clearsFocusOnScroll = rememberClearsFocusOnScroll()

    Column(
        Modifier
            .fillMaxSize()
            // A tap anywhere else on the page closes the search, as on the iPhone.
            .pointerInput(Unit) { detectTapGestures { focusManager.clearFocus() } }
            .nestedScroll(clearsFocusOnScroll),
    ) {
        val shown = browse
        val shelf = CardShelf(script, query.level, query.filter, typedSearch.trim())
        // A previous grid can stay in place during a request, but its exam and score cannot.
        val current = shown?.takeIf { page ->
            shelf == CardShelf(page.script, page.level, page.filter, page.search) && query.search == shelf.search
        }
        CardsHeader(state, navigator, shelf, current?.tiles?.isNotEmpty() == true, typedSearch, openCollections) { typedSearch = it }

        val levels = shown?.levels.orEmpty()
        val chooseScript: (String) -> Unit = { chosen -> change(LibraryScripts, script, chosen) { state.libraryScript = chosen } }
        val chooseLevel: (String) -> Unit = { level -> change(levels, query.level.toString(), level) { query = query.copy(level = level.toInt()) } }
        val chooseFilter: (String) -> Unit = { filter -> change(shown?.filters.orEmpty(), query.filter, filter) { query = query.copy(filter = filter) } }

        if (isCompact) {
            // Allow the compact menus to wrap at larger text sizes.
            FlowRow(
                Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 6.dp),
                horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally),
                verticalArrangement = Arrangement.spacedBy(6.dp),
            ) {
                LibraryScriptPicker(script, isCompact, chooseScript)
                if (script == "kanji" && levels.isNotEmpty()) ChoiceMenu(levels, query.level.toString(), "Level", chooseLevel)
                shown?.let { if (it.filters.isNotEmpty()) ChoiceMenu(it.filters, query.filter, "Show", chooseFilter) }
            }
        } else {
            // Wide: the choices as segments in centred rows that wrap, as on the Mac and iPad.
            FlowRow(
                Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp),
                horizontalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterHorizontally),
                verticalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                LibraryScriptPicker(script, isCompact, chooseScript)
                if (script == "kanji" && levels.isNotEmpty()) SegmentedChoice(levels, query.level.toString(), onChoose = chooseLevel)
                shown?.let { if (it.filters.isNotEmpty()) SegmentedChoice(it.filters, query.filter, onChoose = chooseFilter) }
            }
        }

        Column(
            Modifier.fillMaxWidth().heightIn(min = 22.dp).padding(horizontal = 12.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            if (current != null) {
                CountLine(current)
                if (current.lastExamText.isNotEmpty()) MutedText(current.lastExamText)
            }
        }
        val shownBrowse = browse ?: return@Column
        val usesAnimations = Akarui.appearance.usesAnimations
        val groupKey = Triple(shownBrowse.script, shownBrowse.level, shownBrowse.filter)

        AnimatedContent(
            targetState = shownBrowse,
            contentKey = { Triple(it.script, it.level, it.filter) },
            transitionSpec = { sideSlide(slideDirection > 0, usesAnimations, shareOfWidth = 6, slideMillis = 240, fadeInMillis = 240) },
            label = "cards $groupKey",
        ) { shown ->
            val rows = shown.kanaRows
            if (rows == null) {
                TileGrid(state, shown.tiles, onOpen = navigator::openCharacter)
            } else {
                KanaChart(state, rows, shown.tiles, onOpen = navigator::openCharacter)
            }
        }
    }
}

/** Decoding a large result must not block a slide between Cards and Lessons. */
private suspend fun loadCards(state: AppState, script: String, query: CardQuery): BrowseState = withContext(Dispatchers.Default) {
    val request = arguments("script" to script, "level" to query.level, "filter" to query.filter, "search" to query.search)
    state.engine.send("browse", request, BrowseState.serializer())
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

/** Shared geometry for the kanji grid and each line in the kana chart. */
internal val CardSide = 72.dp
internal val CardGap = 8.dp

@Composable
private fun TileGrid(state: AppState, tiles: List<CharacterTile>, onOpen: (String) -> Unit) {
    LazyVerticalGrid(
        columns = GridCells.FixedSize(CardSide),
        // The cards fade out under the choices above them instead of being cut off.
        modifier = Modifier.fillMaxSize().fadingTopEdge(14.dp),
        contentPadding = PaddingValues(start = 16.dp, end = 16.dp, top = 14.dp, bottom = 16.dp),
        horizontalArrangement = Arrangement.spacedBy(CardGap, Alignment.CenterHorizontally),
        verticalArrangement = Arrangement.spacedBy(CardGap),
    ) {
        items(tiles, key = { it.symbol }) { tile ->
            CharacterCardTile(state, tile, onOpen)
        }
    }
}

@Composable
internal fun CharacterCardTile(state: AppState, tile: CharacterTile, onOpen: (String) -> Unit, side: Dp = CardSide) {
    val colors = Akarui.colors
    val shape = RoundedCornerShape(16.dp)
    val description = if (tile.isIntroduced) "${tile.symbol}, ${(tile.strength * 100).toInt()}% strong" else "${tile.symbol}, not studied yet"

    Box(
        modifier = Modifier.size(side)
            .background(colors.surface, shape)
            .border(1.dp, colors.ghost, shape)
            .clip(shape)
            // A tap opens the character; holding it shows its card until the finger lifts, as on the Mac.
            .tapOrPeek("Open ${tile.symbol}", onTap = { onOpen(tile.symbol) }) { CharacterPeekCard(state, tile.symbol) }
            .semantics { contentDescription = description },
        contentAlignment = Alignment.Center,
    ) {
        // Japanese glyphs occupy an em each. Leave room for both parts of きゃ and for
        // the progress bar, even on a small screen or with a large system font.
        val glyphSize = with(LocalDensity.current) {
            val limit = minOf(side * 0.65f, (side - 8.dp) / tile.symbol.length)
            minOf(32.sp.toPx(), limit.toPx().coerceAtLeast(1f)).toSp()
        }
        JapaneseText(tile.symbol, fontSize = glyphSize, modifier = Modifier.alpha(if (tile.isIntroduced) 1f else 0.55f))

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
