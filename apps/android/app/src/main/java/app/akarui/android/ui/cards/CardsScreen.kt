package app.akarui.android.ui.cards

import androidx.compose.foundation.lazy.grid.rememberLazyGridState
import app.akarui.android.ui.components.RevealFiltersAtTop
import app.akarui.android.ui.components.FilteredResults
import app.akarui.android.ui.AwaitFirstContent
import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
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
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.lerp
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
import app.akarui.android.ui.theme.Akarui
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.unit.Dp
import app.akarui.android.ui.components.LearnedCountLine
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.rememberClearsFocusOnScroll
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.conflate
import kotlinx.coroutines.withContext

/** The choices local to Cards. A category change in Lessons never changes the exam scope. */
@Immutable
internal data class CardQuery(
    val level: Int = 5,
    val filter: String = "all",
    val search: String = "",
    val savedOnly: Boolean = false,
    val offset: Int = 0,
) {
    /** Only dictionary words are paged. Search, bookmarks and status follow the reader. */
    fun forScript(script: String): CardQuery = if (script == "words" || offset == 0) this else copy(offset = 0)

    fun shelf(script: String) = CardShelf(script, if (script == "words") 5 else level, filter, search, savedOnly)
}

/** A single recent request per shelf; a Saved edit invalidates only filtered membership. */
internal class CardShelfSnapshot(val query: CardQuery, val membership: Int, val page: BrowseState) {
    fun matches(selection: CardQuery, savedVersion: Int): Boolean =
        query == selection && (!query.savedOnly || membership == savedVersion)
}

private val InitialQuery = CardQuery()

/** The navigation shell owns these values even when the outgoing Cards composition is disposed.
 * Save the typed text, not a potentially stale result from the debounced search. */
internal class CardFilters(initial: CardQuery = InitialQuery) {
    val query = mutableStateOf(initial)
    val typedSearch = mutableStateOf(initial.search)

    companion object {
        val saver = listSaver<CardFilters, Any>(
            save = { listOf(it.query.value.level, it.query.value.filter, it.typedSearch.value, it.query.value.savedOnly, it.query.value.offset) },
            restore = { CardFilters(CardQuery(it[0] as Int, it[1] as String, it[2] as String, it[3] as Boolean, it[4] as Int)) },
        )
    }
}

/**
 * All characters, by level, with a line under each that grows as it becomes familiar. Choosing a
 * level slides the new cards in like the next slide; the controls stay where they are.
 */
@Composable
internal fun CardsScreen(state: AppState, navigator: Navigator, cache: LibraryCache) {
    val script = state.libraryScript
    var savedQuery by cache.cardFilters.query
    val query = savedQuery.forScript(script)
    var typedSearch by cache.cardFilters.typedSearch
    var lastPage by remember(cache) { mutableStateOf(cache.cards[script]) }
    val page = cache.cards[script]?.takeIf { it.matches(query, state.marks.savedVersion) } ?: lastPage?.takeIf { it.page.script == script }
    val browse = page?.page
    val lastOffset = page?.query?.offset ?: 0
    val lastMembership = page?.membership
    var slideDirection by remember { mutableStateOf(1) }

    LaunchedEffect(cache) {
        // Let one request finish instead of cancelling QuickJS on each tap. Skip obsolete choices.
        snapshotFlow {
            val category = state.libraryScript
            val selection = savedQuery.forScript(category)
            Triple(category, selection, if (selection.savedOnly) state.marks.savedVersion else 0)
        }.conflate().collect { (requestedScript, requestedQuery, membership) ->
            if (requestedQuery.savedOnly) state.marks.awaitWrites()
            val cached = cache.cards[requestedScript]?.takeIf { it.matches(requestedQuery, membership) }?.page
            val loaded = cached ?: state.attempt("Loading the cards") {
                loadCards(state, requestedScript, requestedQuery)
            } ?: return@collect
            val snapshot = CardShelfSnapshot(requestedQuery, membership, loaded)
            cache.cards[requestedScript] = snapshot
            if (state.libraryScript != requestedScript || savedQuery.forScript(requestedScript) != requestedQuery) return@collect
            if (requestedQuery.savedOnly && state.marks.savedVersion != membership) return@collect
            if (requestedQuery.offset > 0 && requestedQuery.offset >= loaded.matchedCount) {
                // Removing the last bookmark on a page takes us to the previous non-empty page.
                savedQuery = requestedQuery.copy(offset = (loaded.matchedCount - 1).coerceAtLeast(0) / WordPageSize * WordPageSize)
                return@collect
            }
            lastPage = snapshot
        }
    }

    // Searches when typing pauses, not on every key.
    LaunchedEffect(typedSearch) {
        if (typedSearch.isNotEmpty()) delay(250)
        if (savedQuery.search != typedSearch.trim()) savedQuery = savedQuery.copy(search = typedSearch.trim(), offset = 0)
    }

    fun change(choices: List<Choice>, before: String, after: String, update: () -> Unit) {
        val values = choices.map { it.valueText }
        slideDirection = if (values.indexOf(after) >= values.indexOf(before)) 1 else -1
        update()
    }

    val focusManager = LocalFocusManager.current
    val clearsFocusOnScroll = rememberClearsFocusOnScroll()

    val colors = Akarui.colors
    val paper = if (colors.isDark) colors.page else lerp(colors.page, colors.ghost, 0.19f)
    Column(
        Modifier
            .fillMaxSize()
            .background(paper)
            // A tap anywhere else on the page closes the search, as on the iPhone.
            .pointerInput(Unit) { detectTapGestures { focusManager.clearFocus() } }
            .nestedScroll(clearsFocusOnScroll),
    ) {
        val shown = browse
        val shelf = query.copy(search = typedSearch.trim()).shelf(script)
        // A previous grid can stay in place during a request, but its exam and score cannot.
        val current = shown?.takeIf { page ->
            shelf == CardShelf(page.script, page.level, page.filter, page.search, page.savedOnly) &&
                query.search == shelf.search && (!query.savedOnly || lastMembership == state.marks.savedVersion) &&
                (query == InitialQuery || lastOffset == query.offset)
        }
        CardsHeader(state, navigator, shelf, (current?.matchedCount ?: 0) > 0, typedSearch) { typedSearch = it }
        FilteredResults(selection = Triple(shelf, query.offset, shown?.matchedCount == 0), filters = {
            // The status choices are common to every shelf. Keep them visible on a cold tab.
            CardFiltersBar(
                state.libraryScripts, script, query, shown ?: lastPage?.page,
                chooseScript = { chosen ->
                    change(state.libraryScripts, script, chosen) {
                        savedQuery = query.forScript(chosen).copy(offset = 0)
                        state.libraryScript = chosen
                    }
                },
                chooseLevel = { level ->
                    change(shown?.levels.orEmpty(), query.level.toString(), level) { savedQuery = query.copy(level = level.toInt(), offset = 0) }
                },
                chooseFilter = { filter ->
                    change(shown?.filters.orEmpty(), query.filter, filter) { savedQuery = query.copy(filter = filter, offset = 0) }
                },
                toggleSaved = { savedQuery = savedQuery.copy(savedOnly = !savedQuery.savedOnly, offset = 0) },
            )

            Column(
                Modifier.fillMaxWidth().heightIn(min = 22.dp).padding(horizontal = 12.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
            ) {
                if (current != null) {
                    CountLine(current)
                    if (current.lastExamText.isNotEmpty()) MutedText(current.lastExamText)
                }
            }
        }) {
            if (browse == null) {
                AwaitFirstContent()
                Box(Modifier.fillMaxSize(), contentAlignment = androidx.compose.ui.Alignment.Center) {
                    androidx.compose.material3.CircularProgressIndicator(color = Akarui.colors.accent)
                }
                return@FilteredResults
            }
            val shownBrowse = browse
            val usesAnimations = Akarui.appearance.usesAnimations
            val groupKey = Triple(shownBrowse.script, shownBrowse.level, shownBrowse.filter)

            AnimatedContent(
                targetState = shownBrowse,
                contentKey = { Triple(it.script, it.level, it.filter) },
                transitionSpec = { sideSlide(slideDirection > 0, usesAnimations, shareOfWidth = 6, slideMillis = 240, fadeInMillis = 240) },
                label = "cards $groupKey",
            ) { shown ->
                val rows = shown.kanaRows
                if (shown.matchedCount == 0) {
                    CenteredMessage(shown.emptyText.ifBlank { "No matching cards." })
                } else if (shown.script == "words") {
                    WordCatalog(state, shown, lastOffset, open = navigator::openWord) { offset ->
                        if (current === shown) savedQuery = query.copy(offset = offset)
                    }
                } else if (rows == null) {
                    TileGrid(state, shown.tiles, onOpen = navigator::openCharacter)
                } else {
                    KanaChart(state, rows, shown.tiles, onOpen = navigator::openCharacter)
                }
            }
        }
    }
}

/** Decoding a large result must not block a slide between Cards and Lessons. */
private suspend fun loadCards(state: AppState, script: String, query: CardQuery): BrowseState = withContext(Dispatchers.Default) {
    val request = arguments(
        "script" to script, "level" to query.level, "filter" to query.filter, "search" to query.search,
        "savedOnly" to query.savedOnly, "offset" to query.offset, "limit" to WordPageSize,
    )
    state.engine.send("browse", request, BrowseState.serializer())
}

/** "0 of 79 learned"; from an engine without those counts, its own count of the cards. */
@Composable
private fun CountLine(browse: BrowseState, modifier: Modifier = Modifier) {
    if (browse.learnedCount != null && browse.totalCount != null) {
        LearnedCountLine(browse.learnedCount, browse.totalCount, modifier)
        if (browse.matchedCount != browse.totalCount) MutedText(browse.countText, fontSize = 12.sp)
    } else {
        MutedText(browse.countText, modifier, fontSize = 12.sp)
    }
}

/** Shared geometry for the kanji grid and each line in the kana chart. */
internal val CardSide = 72.dp
internal val CardGap = 8.dp

@Composable
private fun TileGrid(state: AppState, tiles: List<CharacterTile>, onOpen: (String) -> Unit) {
    val scroll = rememberLazyGridState()
    RevealFiltersAtTop(scroll)
    LazyVerticalGrid(
        state = scroll,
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
    val shape = RoundedCornerShape(18.dp)
    val description = if (tile.isIntroduced) "${tile.symbol}, ${(tile.strength * 100).toInt()}% strong" else "${tile.symbol}, not studied yet"

    Box(
        modifier = Modifier.size(side)
            .background(colors.surface, shape)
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
        JapaneseText(tile.symbol, fontSize = glyphSize, modifier = Modifier.alpha(if (tile.isIntroduced) 1f else 0.68f))

        if (tile.isIntroduced) {
            val share = tile.strength.coerceIn(0.08, 1.0).toFloat()
            Box(
                Modifier
                    .align(Alignment.BottomCenter)
                    .padding(horizontal = side / 5, vertical = 8.dp)
                    .fillMaxWidth()
                    .height(3.dp)
                    .background(colors.ghost.copy(alpha = 0.6f), RoundedCornerShape(2.dp)),
            ) {
                Box(Modifier.fillMaxWidth(share).height(3.dp).background(colors.good, RoundedCornerShape(2.dp)))
            }
        }
    }
}
