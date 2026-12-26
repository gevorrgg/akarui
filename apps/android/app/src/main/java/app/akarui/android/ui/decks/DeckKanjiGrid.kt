package app.akarui.android.ui.decks

import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckKanji
import app.akarui.android.ui.components.CharacterPeekCard
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.MasteryStars
import app.akarui.android.ui.components.spokenStars
import app.akarui.android.ui.components.tapOrPeek
import app.akarui.android.ui.theme.Akarui

/** A full-width grid for kanji. Related kana rows start on separate lines even on a tablet. */
@Composable
internal fun DeckKanjiGrid(state: AppState, deck: DeckDetail, open: (symbol: String) -> Unit) {
    if (!deck.isKana) {
        CharacterRow(state, deck.kanji, 84.dp, open)
        return
    }

    BoxWithConstraints(Modifier.fillMaxWidth()) {
        val availableWidth = maxWidth
        Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
            for (row in deck.kanaRows) {
                val fittingWidth = availableWidth / row.size - 6.dp
                // Let the row wrap on a very narrow screen rather than squeeze glyphs or their stars.
                val minimumWidth = if (row.any { it.symbol.length > 1 }) 76.dp else 56.dp
                val tileWidth = if (fittingWidth < minimumWidth) 84.dp else minOf(fittingWidth, 84.dp)
                CharacterRow(state, row, tileWidth, open)
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun CharacterRow(state: AppState, kanji: List<DeckKanji>, tileWidth: Dp, open: (symbol: String) -> Unit) {
    FlowRow(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(6.dp, Alignment.CenterHorizontally),
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        for (oneKanji in kanji) {
            DeckKanjiItem(state, oneKanji, tileWidth, open = { open(oneKanji.symbol) })
        }
    }
}

/**
 * One kanji, without a box: the character, its meaning and its kun reading (or on reading), outlined
 * when it is learned or being learned. Tapped it opens; held, it shows its card.
 */
@Composable
private fun DeckKanjiItem(state: AppState, kanji: DeckKanji, tileWidth: Dp, open: () -> Unit) {
    val colors = Akarui.colors
    val outline = knowledgeOutlineColor(kanji.state)
    val reading = kanji.kunReading.ifEmpty { kanji.onReading }
    val shape = RoundedCornerShape(12.dp)
    val outlineModifier = if (outline != null) Modifier.border(1.5.dp, outline, shape) else Modifier

    Column(
        modifier = Modifier
            .width(tileWidth)
            .clip(shape)
            .then(outlineModifier)
            .tapOrPeek("Open ${kanji.symbol}", onTap = open) { CharacterPeekCard(state, kanji.symbol) }
            .padding(vertical = 8.dp, horizontal = 4.dp)
            .semantics {
                contentDescription = listOf(
                    kanji.symbol, kanji.meaning, reading, spokenKnowledgeState(kanji.state), spokenStars(kanji.starCount, kanji.mostStars),
                ).filter { it.isNotEmpty() }.joinToString(", ")
            },
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        JapaneseText(kanji.symbol, fontSize = if (kanji.symbol.length > 1) 30.sp else 36.sp)
        Text(kanji.meaning, fontSize = 12.sp, fontWeight = FontWeight.Medium, color = colors.ink, maxLines = 1, overflow = TextOverflow.Ellipsis)
        if (reading.isNotEmpty()) {
            JapaneseText(reading, fontSize = 11.sp, color = colors.muted)
        }
        MasteryStars(kanji.starCount, kanji.mostStars, fontSize = 11.sp)
    }
}

/** The outline of a kanji by how well it is known: green when learned, faint blue while learning, none before. */
@Composable
private fun knowledgeOutlineColor(knowledgeState: String): Color? = when (knowledgeState) {
    "learned" -> Akarui.colors.good
    "learning" -> learningOutlineColor()
    else -> null
}

/** The faint blue outline of a kanji being learned. */
@Composable
internal fun learningOutlineColor(): Color = Akarui.colors.accent.copy(alpha = 0.45f)

/** How a screen reader says how well a kanji is known. */
private fun spokenKnowledgeState(knowledgeState: String): String = when (knowledgeState) {
    "learned" -> "learned"
    "learning" -> "learning"
    else -> "not started"
}
