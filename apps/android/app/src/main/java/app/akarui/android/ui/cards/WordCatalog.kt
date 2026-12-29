package app.akarui.android.ui.cards

import app.akarui.android.ui.components.RevealFiltersAtTop
import androidx.compose.foundation.background
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import app.akarui.android.ui.theme.Radius
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowLeft
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.CollectionEntry
import app.akarui.android.ui.components.tapOrPeek
import app.akarui.android.ui.components.MarkButtons
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui

internal const val WordPageSize = 60

/** Keep a single page in Compose, independently of the number of matches in the engine. */
@Composable
internal fun WordCatalog(state: AppState, shelf: BrowseState, offset: Int, open: (String) -> Unit, move: (Int) -> Unit) {
    BoxWithConstraints(Modifier.fillMaxSize(), contentAlignment = Alignment.TopCenter) {
        val wide = maxWidth >= 640.dp && LocalDensity.current.fontScale < 1.4f
        Column(Modifier.widthIn(max = 860.dp).fillMaxSize().padding(horizontal = 16.dp)) {
            if (shelf.matchedCount > WordPageSize) {
                Row(Modifier.align(Alignment.CenterHorizontally), verticalAlignment = Alignment.CenterVertically) {
                    IconButton(onClick = { move(offset - WordPageSize) }, enabled = offset > 0) {
                        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowLeft, contentDescription = "Previous words")
                    }
                    MutedText("${offset + 1}–${offset + shelf.entries.size} / ${shelf.matchedCount}")
                    IconButton(onClick = { move(offset + WordPageSize) }, enabled = offset + WordPageSize < shelf.matchedCount) {
                        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = "Next words")
                    }
                }
            }
            key(offset, shelf.search, shelf.savedOnly, shelf.filter) {
                val scroll = rememberLazyListState()
                RevealFiltersAtTop(scroll)
                LazyColumn(
                    Modifier.fillMaxWidth().testTag("Word list"),
                    state = scroll,
                    contentPadding = PaddingValues(vertical = 8.dp),
                    verticalArrangement = Arrangement.spacedBy(8.dp),
                ) {
                    items(shelf.entries, key = { it.mark.id }) { entry ->
                        Box(Modifier.background(Akarui.colors.surface, RoundedCornerShape(Radius.option)).padding(start = 10.dp, end = 4.dp)) {
                            WordListing(state, entry, open, wide)
                        }
                    }
                }
            }
        }
    }
}

/** A full written word, never a few characters clipped into a square tile. */
@Composable
internal fun WordListing(
    state: AppState,
    entry: CollectionEntry,
    open: (String) -> Unit,
    wide: Boolean = false,
) {
    val text = entry.text
    val reading = entry.reading
    val meaning = entry.meaning
    val mark = entry.mark
    val distinctReading = reading.takeIf { it != text && it.isNotBlank() }
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Column(
            Modifier.weight(1f).heightIn(min = 52.dp)
                .tapOrPeek("Open word", onTap = { open(mark.id) }) { WordPeek(text, reading, meaning) }
                .padding(vertical = 10.dp, horizontal = 4.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp),
        ) {
            if (wide) {
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    WordSpelling(text, Modifier.weight(1f))
                    Box(Modifier.weight(1f)) { distinctReading?.let { MutedText(it) } }
                    MutedText(meaning, Modifier.weight(1.4f))
                }
            } else {
                FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                    WordSpelling(text)
                    distinctReading?.let { MutedText(it, Modifier.align(Alignment.CenterVertically)) }
                }
                if (meaning.isNotBlank()) MutedText(meaning)
            }
            if (entry.missText.isNotBlank()) MutedText(entry.missText, fontSize = 13.sp)
            LinearProgressIndicator(
                progress = { entry.strength.coerceIn(0.0, 1.0).toFloat() },
                modifier = Modifier.width(60.dp).height(3.dp),
                color = Akarui.colors.good,
                trackColor = Akarui.colors.ghost,
                drawStopIndicator = {},
            )
        }
        MarkButtons(state, mark, visibleName = text, gap = 8.dp)
    }
}

@Composable
private fun WordSpelling(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier, color = Akarui.colors.ink, fontFamily = Akarui.appearance.characterFont, fontSize = 21.sp)
}
