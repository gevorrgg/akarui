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
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.theme.Akarui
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

    Column(Modifier.fillMaxSize().padding(horizontal = 16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Column(Modifier.padding(top = 16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            SegmentedChoice(Scripts, query.script, onChoose = { script ->
                change(Scripts, query.script, script) { it.copy(script = script) }
            })

            OutlinedTextField(
                value = typedSearch,
                onValueChange = { typedSearch = it },
                modifier = Modifier.fillMaxWidth(),
                placeholder = { Text("Search: meaning, reading or character") },
                leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
                singleLine = true,
                shape = RoundedCornerShape(12.dp),
            )

            browse?.let { shown ->
                if (shown.script == "kanji") {
                    SegmentedChoice(shown.levels, shown.level.toString(), onChoose = { level ->
                        change(shown.levels, shown.level.toString(), level) { it.copy(level = level.toInt()) }
                    })
                }

                SegmentedChoice(shown.filters, shown.filter, onChoose = { filter ->
                    change(shown.filters, shown.filter, filter) { it.copy(filter = filter) }
                })

                MutedText(shown.countText, fontSize = 13.sp)
            }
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
            TileGrid(shown.tiles, onOpen = navigator::openCharacter)
        }
    }
}

@Composable
private fun TileGrid(tiles: List<CharacterTile>, onOpen: (String) -> Unit) {
    LazyVerticalGrid(
        columns = GridCells.Adaptive(minSize = 72.dp),
        modifier = Modifier.fillMaxSize(),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        items(tiles, key = { it.symbol }) { tile ->
            Tile(tile, onOpen)
        }
    }
}

@Composable
private fun Tile(tile: CharacterTile, onOpen: (String) -> Unit) {
    val colors = Akarui.colors
    val shape = RoundedCornerShape(16.dp)
    val description = if (tile.isIntroduced) "${tile.symbol}, ${(tile.strength * 100).toInt()}% strong" else "${tile.symbol}, not studied yet"

    Box(
        modifier = Modifier
            .size(72.dp)
            .background(colors.surface, shape)
            .border(1.dp, colors.ghost, shape)
            .clickable { onOpen(tile.symbol) }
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
