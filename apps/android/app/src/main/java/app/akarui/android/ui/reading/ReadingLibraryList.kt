package app.akarui.android.ui.reading

import android.text.format.DateUtils
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.layout
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.reading.ReadingHistory
import app.akarui.android.reading.ReadingLevel
import app.akarui.android.reading.ReadingScript
import app.akarui.android.reading.ReadingState
import app.akarui.android.reading.ReadingTextSummary
import app.akarui.android.ui.components.MenuChip
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius
import kotlin.math.roundToInt

/** The library filters as chosen, and how to change each. "All levels" is -1, "any script" is "any". */
internal class LibraryFilters(
    val level: Int,
    val category: String,
    val script: String,
    val chooseLevel: (Int) -> Unit,
    val chooseCategory: (String) -> Unit,
    val chooseScript: (String) -> Unit,
)

/** "Library" (or "Search Results") with the number of texts, the level chips, the category and script menus. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun LibraryHeader(reading: ReadingState, isSearching: Boolean, total: Int, filters: LibraryFilters) {
    Column(Modifier.padding(top = 8.dp, bottom = 8.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Row(verticalAlignment = Alignment.Bottom) {
            Text(if (isSearching) "Search Results" else "Library", fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink, modifier = Modifier.weight(1f))
            MutedText(if (total == 1) "1 text" else "%,d texts".format(total))
        }

        LevelChips(filters.level, filters.chooseLevel)

        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            MenuChip(
                label = reading.categoryName(filters.category.ifEmpty { null }) ?: "All Categories",
                isActive = filters.category.isNotEmpty(),
                options = listOf("" to "All Categories") + reading.categories.map { it.id to "${it.name} (${it.textCount})" },
                chosen = filters.category,
                choose = filters.chooseCategory,
            )
            MenuChip(
                label = ReadingScript.fromRaw(filters.script).label,
                isActive = filters.script != "any",
                options = ReadingScript.entries.map { it.raw to it.label },
                chosen = filters.script,
                choose = filters.chooseScript,
            )
        }

        MutedText(
            "Levels are AKARUI's estimates from the kanji, words, grammar and sentence length of each text, not official JLPT classifications.",
            fontSize = 12.sp,
        )
    }
}

/** All, then every level, as chips that scroll sideways from edge to edge. */
@Composable
private fun LevelChips(chosenLevel: Int, choose: (Int) -> Unit) {
    val colors = Akarui.colors
    val levels = listOf(-1 to "All") + ReadingLevel.entries.map { it.raw to it.label }

    LazyRow(
        modifier = Modifier.edgeToEdge(16.dp),
        contentPadding = PaddingValues(horizontal = 16.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        items(levels, key = { it.first }) { (value, label) ->
            FilterChip(
                selected = value == chosenLevel,
                onClick = { choose(value) },
                label = { Text(label) },
                colors = FilterChipDefaults.filterChipColors(selectedContainerColor = colors.accentSoft, selectedLabelColor = colors.accent),
            )
        }
    }
}

/** Widens a row by the page's margin on both sides, so that it scrolls from edge to edge. */
internal fun Modifier.edgeToEdge(margin: Dp): Modifier = layout { measurable, constraints ->
    val extraWidth = margin.roundToPx() * 2
    val widened = constraints.copy(minWidth = constraints.maxWidth + extraWidth, maxWidth = constraints.maxWidth + extraWidth)
    val placeable = measurable.measure(widened)

    layout(constraints.maxWidth, placeable.height) { placeable.place(-extraWidth / 2, 0) }
}

/**
 * One text in the library: title, author, level, reading time, category, and how much of it the
 * learner can read; a tick once it is finished.
 */
@Composable
internal fun ReadingTextRow(text: ReadingTextSummary, knownKanjiShare: Double?, entry: ReadingHistory.Entry?, categoryName: String?, open: () -> Unit) {
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont
    val facts = listOfNotNull(text.author, categoryName, "${text.readingMinutes} min", "%,d characters".format(text.characters)).joinToString(" · ")

    Row(
        modifier = Modifier
            .fillMaxWidth()
            .background(colors.surface, RoundedCornerShape(Radius.control))
            .clickable(role = Role.Button, onClick = open)
            .padding(horizontal = 14.dp, vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Row(verticalAlignment = Alignment.Bottom, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(text.title, fontFamily = font, fontSize = 18.sp, color = colors.ink, maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f, fill = false))
                text.titleEnglish?.let { Text(it, color = colors.muted, fontSize = 14.sp, maxLines = 1, overflow = TextOverflow.Ellipsis) }
            }

            Text(facts, color = colors.muted, fontSize = 13.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Text(text.excerpt, fontFamily = font, color = colors.muted, fontSize = 13.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }

        Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(4.dp)) {
            LevelBadge(text.level)

            if (knownKanjiShare != null) {
                Text(knownKanjiDescription(text, knownKanjiShare), fontSize = 12.sp, color = colors.muted)
            }

            if (entry?.finishedAt != null) {
                Icon(Icons.Outlined.CheckCircle, contentDescription = "You finished this text", tint = colors.good, modifier = Modifier.size(18.dp))
            }
        }
    }
}

/** "Kana only" for a text without kanji, else "72% known". */
private fun knownKanjiDescription(text: ReadingTextSummary, knownKanjiShare: Double): String {
    if (text.uniqueKanji == 0) {
        return "Kana only"
    }

    return "${(knownKanjiShare * 100).roundToInt()}% known"
}

/** A text's estimated level in a small tinted capsule. */
@Composable
internal fun LevelBadge(level: ReadingLevel) {
    val colors = Akarui.colors

    Text(
        level.label,
        fontSize = 12.sp,
        fontWeight = FontWeight.SemiBold,
        color = colors.accent,
        modifier = Modifier.background(colors.accentSoft, RoundedCornerShape(50)).padding(horizontal = 8.dp, vertical = 3.dp),
    )
}

/** How many unfinished texts Continue Reading offers at most. */
private const val CONTINUE_READING_COUNT = 4

/** The texts opened lately and not yet finished, to go back to; nothing when there are none. */
@Composable
internal fun ContinueReadingSection(reading: ReadingState, open: (String) -> Unit) {
    val unfinished = reading.historySnapshot.newestFirst.asSequence().filter { it.finishedAt == null }.take(CONTINUE_READING_COUNT).toList()

    if (unfinished.isEmpty()) {
        return
    }

    Column(Modifier.padding(bottom = 20.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text("Continue Reading", fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink, modifier = Modifier.padding(bottom = 6.dp))

        for (entry in unfinished) {
            ContinueReadingRow(entry, open = { open(entry.uid) })
        }
    }
}

/** An unfinished text's title, and how long ago it was opened ("5 minutes ago"). */
@Composable
private fun ContinueReadingRow(entry: ReadingHistory.Entry, open: () -> Unit) {
    val colors = Akarui.colors
    val openedAgo = DateUtils.getRelativeTimeSpanString(entry.lastOpenedAt, System.currentTimeMillis(), DateUtils.MINUTE_IN_MILLIS).toString()

    Row(
        modifier = Modifier
            .fillMaxWidth()
            .background(colors.surface, RoundedCornerShape(Radius.control))
            .clickable(role = Role.Button, onClick = open)
            .padding(horizontal = 14.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(entry.title, fontFamily = Akarui.appearance.characterFont, fontSize = 16.sp, color = colors.ink, maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f))
        Spacer(Modifier.width(12.dp))
        MutedText(openedAgo, fontSize = 13.sp)
    }
}
