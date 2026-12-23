package app.akarui.android.ui.progress

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.ActivityChart
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.LevelProgress
import app.akarui.android.protocol.StatisticsState
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.ActivitySquaresView
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.components.rememberLoaded
import app.akarui.android.ui.theme.Akarui
import kotlinx.serialization.json.JsonPrimitive

private val Metrics = listOf(
    Choice(JsonPrimitive("time"), "Time"),
    Choice(JsonPrimitive("answers"), "Answers"),
    Choice(JsonPrimitive("learned"), "Learned"),
)

private val Ranges = listOf(
    Choice(JsonPrimitive("week"), "Week"),
    Choice(JsonPrimitive("month"), "Month"),
    Choice(JsonPrimitive("year"), "Year"),
)

/** Statistics that answer real questions: how much is known, how well it is remembered, what is hard. */
@Composable
fun ProgressScreen(state: AppState, navigator: Navigator) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    var metric by remember { mutableStateOf("time") }
    var range by remember { mutableStateOf("week") }

    val statistics = rememberLoaded(progressVersion, metric, range) {
        state.engine.send("statistics", arguments("metric" to metric, "range" to range), StatisticsState.serializer())
    }

    ShowLoaded(statistics.value) { shown ->
        Statistics(shown, navigator, metric, range, onMetric = { metric = it }, onRange = { range = it })
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Statistics(
    statistics: StatisticsState,
    navigator: Navigator,
    metric: String,
    range: String,
    onMetric: (String) -> Unit,
    onRange: (String) -> Unit,
) {
    val totals = statistics.totals

    Page {
        FlowRow(horizontalArrangement = Arrangement.spacedBy(28.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Total(totals.learnedCount.toString(), "learned", "${totals.startedCount} started")
            Total(totals.reviewCount.toString(), "answers", "")
            Total(totals.retentionText, "retention", "remembered when due")
            Total(totals.accuracyText, "accuracy", "of all answers")
            Total(totals.timeText, "study time", "")
        }

        Box(Modifier.fillMaxWidth().padding(vertical = 8.dp), contentAlignment = Alignment.Center) {
            ActivitySquaresView(statistics.activity)
        }

        Heading("Activity")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            SegmentedChoice(Metrics, metric, onMetric)
            SegmentedChoice(Ranges, range, onRange)
        }
        BarChart(statistics.chart)

        if (statistics.levels.isNotEmpty()) {
            Heading("By JLPT level")
            statistics.levels.forEach { LevelRow(it) }
        }

        if (statistics.forecast.isNotEmpty()) {
            Heading("Coming up")
            Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                for (day in statistics.forecast) {
                    Column(horizontalAlignment = Alignment.CenterHorizontally) {
                        Text(day.count.toString(), fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
                        MutedText(day.label, fontSize = 12.sp)
                    }
                }
            }
        }

        if (statistics.skills.isNotEmpty()) {
            Heading("Skills")
            for (skill in statistics.skills) {
                ShareRow(skill.name, skill.strength, "${(skill.strength * 100).toInt()}%")
            }
        }

        if (statistics.difficultCharacters.isNotEmpty()) {
            Heading("Difficult characters")
            FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                for (character in statistics.difficultCharacters) {
                    Column(
                        modifier = Modifier
                            .background(Akarui.colors.surface, RoundedCornerShape(16.dp))
                            .clickable { navigator.openCharacter(character.symbol) }
                            .padding(horizontal = 14.dp, vertical = 8.dp),
                        horizontalAlignment = Alignment.CenterHorizontally,
                    ) {
                        JapaneseText(character.symbol, fontSize = 30.sp)
                        MutedText("${character.missCount} missed", fontSize = 12.sp)
                    }
                }
            }
        }

        if (statistics.traps.isNotEmpty()) {
            Heading("Common mix-ups")
            for (trap in statistics.traps) {
                Column(Modifier.padding(vertical = 4.dp)) {
                    Text("${trap.name} · ${trap.count}", color = Akarui.colors.ink)
                    MutedText(trap.advice, fontSize = 13.sp)
                }
            }
        }
    }
}

@Composable
private fun Total(value: String, label: String, detail: String) {
    Column {
        Text(value, fontSize = 26.sp, fontWeight = FontWeight.Bold, color = Akarui.colors.ink)
        MutedText(label, fontSize = 13.sp)

        if (detail.isNotEmpty()) {
            MutedText(detail, fontSize = 13.sp)
        }
    }
}

/** Bars for each day, week or month; the value of each is read out by screen readers. */
@Composable
private fun BarChart(chart: ActivityChart) {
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
            val count = chart.bars.size.coerceAtLeast(1)
            val slot = size.width / count
            val barWidth = slot * 0.6f
            val scaleTop = chart.scaleTop.coerceAtLeast(1.0)

            chart.bars.forEachIndexed { index, bar ->
                val height = (bar.value / scaleTop * size.height).toFloat()
                drawRoundRect(
                    color = colors.accent,
                    topLeft = Offset(index * slot + (slot - barWidth) / 2, size.height - height),
                    size = Size(barWidth, height),
                    cornerRadius = CornerRadius(4.dp.toPx()),
                )
            }

            drawLine(colors.ghost, Offset(0f, size.height), Offset(size.width, size.height), strokeWidth = 1.dp.toPx())
        }

        Row(Modifier.fillMaxWidth()) {
            for (bar in chart.bars) {
                MutedText(bar.axisLabel, Modifier.weight(1f), fontSize = 11.sp, textAlign = androidx.compose.ui.text.style.TextAlign.Center)
            }
        }
    }
}

@Composable
private fun LevelRow(level: LevelProgress) {
    val share = if (level.totalCount == 0) 0.0 else level.learnedCount.toDouble() / level.totalCount
    ShareRow(level.name, share, "${level.learnedCount} learned · ${level.startedCount} started · ${level.totalCount} in all")
}

@Composable
private fun ShareRow(name: String, share: Double, detail: String) {
    val colors = Akarui.colors

    Column(Modifier.padding(vertical = 4.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(name, Modifier.width(72.dp), color = colors.ink)
            MutedText(detail, fontSize = 13.sp)
        }

        Box(Modifier.fillMaxWidth().height(6.dp).background(colors.ghost, RoundedCornerShape(3.dp))) {
            Box(Modifier.fillMaxWidth(share.coerceIn(0.0, 1.0).toFloat()).height(6.dp).background(colors.good, RoundedCornerShape(3.dp)))
        }
    }
}
