package app.akarui.android.ui.cards

import app.akarui.android.ui.components.RevealFiltersAtTop
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.CharacterTile
import app.akarui.android.protocol.KanaRow
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.fadingTopEdge

private const val FULL_ROW = 5

/** Keep the chart's size stable when a filter hides symbols. Only the visible tiles form a row. */
@Composable
internal fun KanaChart(state: AppState, rows: List<KanaRow>, tiles: List<CharacterTile>, onOpen: (String) -> Unit) {
    if (rows.isEmpty()) {
        CenteredMessage("No matching cards.")
        return
    }

    val tilesBySymbol = remember(tiles) { tiles.associateBy { it.symbol } }
    val groups = remember(rows) { rows.groupBy { it.groupName } }
    val chartWidth = CardSide * FULL_ROW + CardGap * (FULL_ROW - 1)

    Box(Modifier.fillMaxSize(), contentAlignment = Alignment.TopCenter) {
        BoxWithConstraints(Modifier.padding(horizontal = 16.dp).widthIn(max = chartWidth).fillMaxSize()) {
            // Round down in pixels so the last tile cannot shrink by a pixel on fractional displays.
            val side = with(LocalDensity.current) {
                val remaining = constraints.maxWidth - CardGap.roundToPx() * (FULL_ROW - 1)
                minOf(CardSide, (remaining / FULL_ROW).coerceAtLeast(1).toDp())
            }
            val scroll = rememberLazyListState()
            RevealFiltersAtTop(scroll)
            LazyColumn(
                state = scroll,
                modifier = Modifier.fillMaxSize().testTag("Kana chart").fadingTopEdge(14.dp),
                contentPadding = PaddingValues(vertical = 16.dp),
                verticalArrangement = Arrangement.spacedBy(14.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
            ) {
                for ((name, group) in groups) {
                    item(key = name) { Heading(name, Modifier.fillMaxWidth().semantics { heading() }) }
                    items(group, key = { it.name }) { row ->
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            MutedText(row.name, fontSize = 13.sp)
                            Row(horizontalArrangement = Arrangement.spacedBy(CardGap)) {
                                for (symbol in row.symbols) {
                                    val tile = tilesBySymbol[symbol] ?: continue
                                    CharacterCardTile(state, tile, onOpen, side)
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
