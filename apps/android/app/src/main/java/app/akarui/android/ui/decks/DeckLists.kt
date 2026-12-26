package app.akarui.android.ui.decks

import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckLevel
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.DeckSummary
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.DeckPeekCard
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LibraryScripts
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.readableListPadding
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.components.tapOrPeek
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** Keep the departing page's level, custom lessons and search results together during a slide. */
private data class LessonPage(val source: LessonLibrary, val level: DeckLevel?)

@Composable
internal fun LessonList(state: AppState, library: LessonLibrary, level: DeckLevel?, slideMovesForward: Boolean, open: (String) -> Unit) {
    val usesAnimations = Akarui.appearance.usesAnimations

    AnimatedContent(
        targetState = LessonPage(library, level),
        modifier = Modifier.fillMaxSize(),
        contentKey = { it.source.script to it.level?.level },
        transitionSpec = {
            val previous = LibraryScripts.indexOfFirst { it.valueText == initialState.source.script }
            val next = LibraryScripts.indexOfFirst { it.valueText == targetState.source.script }
            val movesForward = if (previous == next) slideMovesForward else next > previous
            sideSlide(movesForward, usesAnimations, shareOfWidth = 6, slideMillis = 240, fadeInMillis = 240)
        },
        label = "lesson script and level",
    ) { page ->
        val openShown: (String) -> Unit = { id -> if (state.libraryScript == page.source.script) open(id) }
        val results = page.source.searchResults
        if (results != null) {
            DeckSearchResults(state, results, openShown)
        } else {
            LevelDeckList(state, page.source.library.custom.orEmpty(), page.level, openShown)
        }
    }
}

/** The learner's own decks, then the decks of one level with the level's description below them. */
@Composable
private fun LevelDeckList(state: AppState, ownDecks: List<DeckSummary>, level: DeckLevel?, open: (String) -> Unit) {
    DeckColumn {
        if (ownDecks.isNotEmpty()) {
            item { DeckListHeading("My lessons") }
            items(ownDecks, key = { "custom-${it.id}" }) { deck -> DeckRow(state, deck, showsLevel = false, open = open) }
            item { Spacer(Modifier.height(16.dp)) }
        }

        if (level != null) {
            item { DeckListHeading(level.name) }
            items(level.decks, key = { it.id }) { deck -> DeckRow(state, deck, showsLevel = false, open = open) }

            if (level.description.isNotEmpty()) {
                item { MutedText(level.description, Modifier.padding(horizontal = 4.dp, vertical = 8.dp), fontSize = 13.sp) }
            }
        }
    }
}

/** The decks a search found, each with its level. */
@Composable
private fun DeckSearchResults(state: AppState, library: DeckLibrary, open: (String) -> Unit) {
    val found = library.results.orEmpty()
    when {
        found.isEmpty() && library.isKana -> CenteredMessage("No lessons found. Try a lesson name, kana or romaji.")
        found.isEmpty() -> CenteredMessage("No lessons found. Searched in lesson names, topics and related words, and in what each kanji means.")
        else -> DeckColumn {
            item { DeckListHeading("Lessons") }
            items(found, key = { it.id }) { deck -> DeckRow(state, deck, showsLevel = true, open = open) }
        }
    }
}

/** A scrolling list of deck rows, at a readable width. */
@Composable
private fun DeckColumn(content: LazyListScope.() -> Unit) {
    LazyColumn(
        modifier = Modifier.fillMaxSize(),
        contentPadding = readableListPadding(),
        verticalArrangement = Arrangement.spacedBy(2.dp),
        content = content,
    )
}

@Composable
private fun DeckListHeading(text: String) {
    Text(
        text,
        modifier = Modifier.padding(start = 4.dp, top = 4.dp, bottom = 8.dp),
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
private fun DeckRow(state: AppState, deck: DeckSummary, showsLevel: Boolean, open: (String) -> Unit) {
    val colors = Akarui.colors

    Row(
        modifier = Modifier
            .fillMaxWidth()
            .background(colors.surface, RoundedCornerShape(Radius.control))
            .tapOrPeek("Open ${deck.name}", onTap = { open(deck.id) }) { DeckPeekCard(state, deck.id, deck.name) }
            .padding(horizontal = 14.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        // The engine fits kana previews to the tile without splitting a combined sound.
        JapaneseText(if (deck.isKana) deck.preview else deck.preview.take(3), fontSize = 20.sp, modifier = Modifier.width(64.dp))

        Column(Modifier.weight(1f)) {
            Text(deck.name, color = colors.ink, fontSize = 16.sp)
            Text(deckRowDetail(deck, showsLevel), color = colors.muted, fontSize = 13.sp, maxLines = 2, overflow = TextOverflow.Ellipsis)
            LessonProgress(deck.learnedCount, deck.count)
        }

        if (deck.isInStudy) {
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

/**
 * The line under a deck's name: whether it comes next, its level (in search results), its size, and why a search found it
 * or else its description.
 */
private fun deckRowDetail(deck: DeckSummary, showsLevel: Boolean): String {
    val parts = mutableListOf<String>()

    parts.add(lessonState(deck.state, deck.dueCount))

    if (showsLevel && deck.levelName.isNotEmpty()) {
        parts.add(deck.levelName)
    }

    parts.add(deck.countText ?: kanjiCount(deck.count))

    if (deck.matches.isNotEmpty()) {
        parts.add(deck.matches)
    } else if (deck.description.isNotEmpty()) {
        parts.add(deck.description)
    }

    return parts.joinToString(" · ")
}

/** "1 kanji" or "12 kanji". */
internal fun kanjiCount(count: Int): String = if (count == 1) "1 kanji" else "$count kanji"

internal fun lessonState(state: String, dueCount: Int): String = when (state) {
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
