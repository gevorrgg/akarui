package app.akarui.android.ui.progress

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.ActivityChart
import app.akarui.android.protocol.DifficultCharacter
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui

// The figures the Progress page is built from.

/** One total: its name, the figure, and what it counts. A figure not known yet shows as a quiet dash. */
@Composable
internal fun TotalFigure(value: String, label: String, detail: String, modifier: Modifier = Modifier) {
    val colors = Akarui.colors
    val isUnknown = value == "–" || value == "—"

    Column(modifier.semantics(mergeDescendants = true) {}, verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text(label, fontSize = 14.sp, fontWeight = FontWeight.Medium, color = colors.muted)
        Text(if (isUnknown) "—" else value, fontSize = 24.sp, fontWeight = FontWeight.SemiBold, color = if (isUnknown) colors.muted else colors.ink, maxLines = 1)
        MutedText(detail, fontSize = 12.sp)
    }
}

/** A share of the library: a ring with the percentage in it, and how many of how many. */
@Composable
internal fun CoverageRing(title: String, count: Int, total: Int, detail: String) {
    val colors = Akarui.colors
    val share = if (total == 0) 0.0 else count.toDouble() / total
    val percentText = coveragePercentText(share * 100)

    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(16.dp),
        modifier = Modifier.semantics(mergeDescendants = true) { contentDescription = "$title: $percentText, $count of $total $detail" },
    ) {
        Box(Modifier.size(76.dp), contentAlignment = Alignment.Center) {
            Canvas(Modifier.size(76.dp)) { drawCoverageRing(share, hasAny = count > 0, trackColor = colors.ghost, fillColor = colors.good) }
            Text(percentText, fontSize = 16.sp, fontWeight = FontWeight.SemiBold, color = colors.ink, maxLines = 1)
        }

        Column(verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Text(title, fontWeight = FontWeight.SemiBold, color = colors.ink)
            Text("%,d of %,d".format(count, total), fontSize = 14.sp, color = colors.ink)
            MutedText(detail, fontSize = 12.sp)
        }
    }
}

/** Whole percentages, with one decimal while it is under one percent but not nothing. */
private fun coveragePercentText(percent: Double): String {
    val isTinyButNotNothing = percent > 0 && percent < 1
    return if (isTinyButNotNothing) "%.1f%%".format(percent) else "${percent.toInt()}%"
}

/**
 * A grey full circle, and over it the learned share in green, from the top clockwise. A little arc
 * shows as soon as anything is learned.
 */
private fun DrawScope.drawCoverageRing(share: Double, hasAny: Boolean, trackColor: Color, fillColor: Color) {
    val strokeWidth = 8.dp.toPx()
    val inset = strokeWidth / 2
    val arcSize = Size(size.width - strokeWidth, size.height - strokeWidth)
    val sweep = if (hasAny) (maxOf(0.02, minOf(1.0, share)) * 360).toFloat() else 0f

    drawArc(trackColor, 0f, 360f, false, Offset(inset, inset), arcSize, style = Stroke(strokeWidth))
    drawArc(fillColor, -90f, sweep, false, Offset(inset, inset), arcSize, style = Stroke(strokeWidth, cap = StrokeCap.Round))
}

/** Bars for each day, week or month; the value of each is read out by screen readers. */
@Composable
internal fun ActivityBarChart(chart: ActivityChart) {
    val colors = Akarui.colors

    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text(chart.totalText, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = colors.ink)
        MutedText(chart.caption, fontSize = 13.sp)

        Canvas(
            modifier = Modifier
                .fillMaxWidth()
                .height(140.dp)
                .semantics { contentDescription = chart.bars.joinToString { "${it.title}: ${it.valueText}" } },
        ) {
            val slotWidth = size.width / chart.bars.size.coerceAtLeast(1)
            val barWidth = slotWidth * 0.6f
            val scaleTop = chart.scaleTop.coerceAtLeast(1.0)

            chart.bars.forEachIndexed { index, bar ->
                val barHeight = (bar.value / scaleTop * size.height).toFloat()
                drawRoundRect(
                    color = colors.accent,
                    topLeft = Offset(index * slotWidth + (slotWidth - barWidth) / 2, size.height - barHeight),
                    size = Size(barWidth, barHeight),
                    cornerRadius = CornerRadius(4.dp.toPx()),
                )
            }

            // The baseline.
            drawLine(colors.ghost, Offset(0f, size.height), Offset(size.width, size.height), strokeWidth = 1.dp.toPx())
        }

        Row(Modifier.fillMaxWidth()) {
            for (bar in chart.bars) {
                MutedText(bar.axisLabel, Modifier.weight(1f), fontSize = 11.sp, textAlign = TextAlign.Center)
            }
        }
    }
}

/** Give the name its natural width. At large text sizes the entire detail can move below it. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun ShareRow(name: String, share: Double, detail: String) {
    val colors = Akarui.colors

    Column(Modifier.padding(vertical = 4.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        FlowRow(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalArrangement = Arrangement.spacedBy(2.dp),
        ) {
            Text(name, Modifier.padding(end = 10.dp).align(Alignment.CenterVertically), color = colors.ink)
            MutedText(detail, Modifier.align(Alignment.CenterVertically), fontSize = 13.sp)
        }

        Box(Modifier.fillMaxWidth().height(6.dp).background(colors.ghost, RoundedCornerShape(3.dp))) {
            Box(Modifier.fillMaxWidth(share.coerceIn(0.0, 1.0).toFloat()).height(6.dp).background(colors.good, RoundedCornerShape(3.dp)))
        }
    }
}

/** A character missed often, with how many times; tapped, it opens the character. */
@Composable
internal fun DifficultCharacterButton(character: DifficultCharacter, open: () -> Unit) {
    Column(
        modifier = Modifier
            .background(Akarui.colors.surface, RoundedCornerShape(16.dp))
            .clickable(onClick = open)
            .padding(horizontal = 14.dp, vertical = 8.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        JapaneseText(character.symbol, fontSize = 30.sp)
        MutedText("${character.missCount} missed", fontSize = 12.sp)
    }
}
