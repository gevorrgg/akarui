package app.akarui.android.ui.decks

import app.akarui.android.ui.components.RevealFiltersAtTop
import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.PlayCircle
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.RadioButtonUnchecked
import androidx.compose.material.icons.outlined.Schedule
import androidx.compose.material.icons.outlined.Timelapse
import androidx.compose.material.icons.automirrored.outlined.ArrowForward
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.DeckSummary
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.DeckPeekCard
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.readableListPadding
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.components.tapOrPeek
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** The search and each shelf own separate anchors, even while the engine prepares a cold shelf. */
@Composable
internal fun LessonList(state: AppState, script: String, library: LessonLibrary?, open: (String) -> Unit) {
    val locations = rememberSaveableStateHolder()
    val usesAnimations = Akarui.appearance.usesAnimations
    val order = remember(state) { listOf(MY_PATH) + state.libraryScripts.map { it.valueText } }
    AnimatedContent(
        targetState = script,
        modifier = Modifier.fillMaxSize(),
        transitionSpec = {
            sideSlide(order.indexOf(targetState) > order.indexOf(initialState), usesAnimations,
                shareOfWidth = 6, slideMillis = 240, fadeInMillis = 240)
        },
        label = "lesson shelf",
    ) { shelf ->
        // Keep the outgoing shelf intact through its exit. Never accept a late result for another tab.
        val current = library?.takeIf { it.script == shelf }
        val last = remember(shelf) { mutableStateOf<LessonLibrary?>(null) }
        SideEffect { if (current != null) last.value = current }
        val page = current ?: last.value
        val results = page?.searchResults
        if (page == null) {
            LoadingLessons()
        } else {
            locations.SaveableStateProvider(if (results == null) shelf else "search:$shelf") {
                val openShown: (String) -> Unit = { id -> if (shelf == script && current != null) open(id) }
                if (results != null) DeckSearchResults(state, results, openShown)
                else LessonSections(state, page.library, openShown)
            }
        }
    }
}

/** The decks a search found, each with its level. */
@Composable
private fun DeckSearchResults(state: AppState, library: DeckLibrary, open: (String) -> Unit) {
    val found = library.results.orEmpty()
    when {
        found.isEmpty() && library.script == MY_PATH -> CenteredMessage("No lessons found in My Path.")
        found.isEmpty() && library.script == "words" -> CenteredMessage("No lessons found. Try a name, topic or word.")
        found.isEmpty() && library.isKana -> CenteredMessage("No lessons found. Try a lesson name, kana or romaji.")
        found.isEmpty() -> CenteredMessage("No lessons found. Searched in lesson names, topics and related words, and in what each kanji means.")
        else -> DeckColumn {
            item { DeckListHeading("Lessons") }
            items(found, key = { it.id }) { deck ->
                DeckRow(state, deck, showsLevel = true, open = open, inPath = library.script == MY_PATH)
            }
        }
    }
}

/** A scrolling list of deck rows, at a readable width. */
@Composable
internal fun DeckColumn(
    scroll: LazyListState = rememberLazyListState(),
    modifier: Modifier = Modifier,
    rowSpacing: Dp = 2.dp,
    content: LazyListScope.() -> Unit,
) {
    RevealFiltersAtTop(scroll)
    LazyColumn(
        modifier = modifier.fillMaxSize(),
        state = scroll,
        contentPadding = readableListPadding(),
        verticalArrangement = Arrangement.spacedBy(rowSpacing),
        content = content,
    )
}

@Composable
private fun DeckListHeading(text: String) {
    Text(
        text,
        modifier = Modifier.padding(start = 4.dp, top = 4.dp, bottom = 8.dp).semantics { heading() },
        fontSize = 14.sp,
        fontWeight = FontWeight.SemiBold,
        color = Akarui.colors.muted,
    )
}

/**
 * A deck in the library: its first kanji, its name, its size and how much of it is learned. A tap
 * opens the deck; holding it shows it at a glance until the finger lifts, as on the Mac.
 */
@OptIn(ExperimentalFoundationApi::class)
@Composable
internal fun DeckRow(state: AppState, deck: DeckSummary, showsLevel: Boolean, open: (String) -> Unit, inPath: Boolean = false) {
    val colors = Akarui.colors
    val density = LocalDensity.current
    val largeType = density.fontScale > 1.25f

    Row(
        modifier = Modifier
            .fillMaxWidth()
            .testTag("Lesson: ${deck.id}")
            .background(colors.surface, RoundedCornerShape(Radius.control))
            .tapOrPeek("Open ${deck.name}", onTap = { open(deck.detailId) }) { DeckPeekCard(state, deck.detailId, deck.name) }
            .padding(horizontal = 14.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        if (inPath) PathStatus(deck)
        // Leave extra width for accessible type by moving the preview above the title.
        if (!largeType) {
            val previewWidth = with(density) { 20.sp.toDp() * 3 + 4.dp }
            LessonPreview(deck, Modifier.width(previewWidth))
        }

        Column(Modifier.weight(1f)) {
            if (largeType) LessonPreview(deck, Modifier, fullWidth = true)
            Text(deck.name, color = if (deck.isCurrent) colors.accent else colors.ink, fontSize = 16.sp,
                fontWeight = if (deck.isCurrent) FontWeight.SemiBold else FontWeight.Normal)
            Text(deckRowDetail(deck, showsLevel, inPath), color = colors.muted, fontSize = 13.sp,
                maxLines = if (largeType) Int.MAX_VALUE else 2, overflow = TextOverflow.Ellipsis)
            if (!inPath || deck.learningCount > 0 || deck.learnedCount in 1 until deck.count) {
                LessonProgress(deck.learnedCount, deck.count)
            }
        }

        if (!inPath && deck.isInStudy) {
            Icon(Icons.Outlined.CheckCircle, contentDescription = "In your study list", tint = colors.good, modifier = Modifier.size(20.dp))
        }

        if (deck.count > 0) {
            Text(
                "${deck.learnedCount}/${deck.count}",
                color = colors.muted,
                fontSize = 13.sp,
                modifier = Modifier.semantics { contentDescription = "${deck.learnedCount} of ${deck.count} learned" },
            )
        }
    }
}

/** Fit the engine's whole representative word in the same column as three kanji.
 * An exceptionally long custom spelling may wrap rather than becoming illegible.
 */
@Composable
private fun LessonPreview(deck: DeckSummary, modifier: Modifier, fullWidth: Boolean = false) {
    val text = if (deck.script == "kanji") deck.preview.take(3) else deck.preview
    val characters = text.codePointCount(0, text.length)
    val size = if (!fullWidth && deck.script == "words" && characters > 3) {
        (60f / characters).coerceAtLeast(10f).sp
    } else 20.sp
    JapaneseText(text, fontSize = size, modifier = modifier)
}

/** A quiet icon reinforces the row's spoken status. The active lesson can also have reviews due. */
@Composable
private fun PathStatus(deck: DeckSummary) {
    val colors = Akarui.colors
    val (icon, tint) = when {
        deck.isCurrent -> Icons.Filled.PlayCircle to colors.accent
        deck.isNext -> Icons.AutoMirrored.Outlined.ArrowForward to colors.accent
        deck.state == "review" -> Icons.Outlined.Schedule to colors.fair
        deck.state == "complete" -> Icons.Outlined.CheckCircle to colors.good
        deck.state == "learning" -> Icons.Outlined.Timelapse to colors.muted
        else -> Icons.Outlined.RadioButtonUnchecked to colors.muted.copy(alpha = 0.65f)
    }
    Icon(icon, contentDescription = null, tint = tint, modifier = Modifier.size(19.dp))
}

/**
 * Keep path rows compact: the preview already shows the symbols. The standalone shelves
 * also include descriptions, and a match explanation takes priority during search.
 */
private fun deckRowDetail(deck: DeckSummary, showsLevel: Boolean, inPath: Boolean): String {
    val parts = mutableListOf<String>()

    if (deck.isCurrent || deck.isNext) {
        parts.add(if (deck.isCurrent) "Current" else "Up next")
        if (deck.dueCount > 0) parts.add("${deck.dueCount} due")
    } else {
        parts.add(lessonState(deck.state, deck.dueCount, deck.isMarkedKnown))
    }

    if (showsLevel && deck.levelName.isNotEmpty()) {
        parts.add(deck.levelName)
    }

    parts.add(deck.countText ?: kanjiCount(deck.count))

    if (deck.matches.isNotEmpty()) {
        parts.add(deck.matches)
    } else if ((!inPath || deck.script == "words") && deck.description.isNotEmpty()) {
        parts.add(deck.description)
    }

    return parts.joinToString(" · ")
}

/** "1 kanji" or "12 kanji". */
internal fun kanjiCount(count: Int): String = if (count == 1) "1 kanji" else "$count kanji"

internal fun lessonState(state: String, dueCount: Int, markedKnown: Boolean = false): String = if (markedKnown) "Marked as known" else when (state) {
    "next" -> "Up next"
    "learning" -> "In progress"
    "complete" -> "Completed"
    "review" -> "Review"
    else -> "Not started"
} + if (dueCount > 0) " · $dueCount due" else ""

@Composable
internal fun LessonProgress(learned: Int, total: Int) {
    if (total == 0) return
    LinearProgressIndicator(
        progress = { learned.toFloat() / total },
        modifier = Modifier.fillMaxWidth().padding(top = 6.dp),
        color = Akarui.colors.good,
        trackColor = Akarui.colors.ghost,
        drawStopIndicator = {},
    )
}
