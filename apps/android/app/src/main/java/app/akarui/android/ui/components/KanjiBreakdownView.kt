package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.KanjiBreakdown
import app.akarui.android.protocol.KanjiPartName
import app.akarui.android.ui.theme.Akarui

/** The simpler parts of a kanji side by side, "日 sun + 月 moon", and below them the line that joins them. */
@Composable
fun KanjiBreakdownView(breakdown: KanjiBreakdown, modifier: Modifier = Modifier) {
    Column(modifier, horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(8.dp)) {
        PartRow(breakdown.parts)

        if (breakdown.explanation.isNotEmpty()) {
            MutedText(breakdown.explanation, textAlign = TextAlign.Center)
        }
    }
}

@Composable
private fun PartRow(parts: List<KanjiPartName>) {
    FlowRow(
        horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.CenterHorizontally),
        verticalArrangement = Arrangement.spacedBy(6.dp),
        itemVerticalAlignment = Alignment.CenterVertically,
    ) {
        parts.forEachIndexed { index, part ->
            if (index > 0) {
                MutedText("+")
            }

            Part(part)
        }
    }
}

@Composable
private fun Part(part: KanjiPartName) {
    Column(horizontalAlignment = Alignment.CenterHorizontally) {
        JapaneseText(part.symbol, fontSize = 22.sp, color = Akarui.colors.accent)

        if (part.name.isNotEmpty()) {
            MutedText(part.name, fontSize = 13.sp)
        }
    }
}
