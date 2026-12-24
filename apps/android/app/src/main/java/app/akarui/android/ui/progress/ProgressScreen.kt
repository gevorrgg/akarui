package app.akarui.android.ui.progress

import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.BoxWithConstraints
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
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowLeft
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material.icons.outlined.DateRange
import androidx.compose.material3.AssistChip
import androidx.compose.material3.DatePickerDialog
import androidx.compose.material3.DateRangePicker
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.SelectableDates
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberDateRangePickerState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.Stroke
import app.akarui.android.ui.components.ActivityCalendar
import app.akarui.android.ui.components.MenuChip
import java.time.LocalDate
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.time.temporal.ChronoUnit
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
    var metric by rememberSaveable { mutableStateOf("time") }
    var range by rememberSaveable { mutableStateOf("week") }
    /** The days chosen for the chart (null for the latest days of [range]), and the year the squares show (null for the past year). */
    var chartDays by rememberSaveable(stateSaver = ChartDaysSaver) { mutableStateOf<ChartDays?>(null) }
    var squaresYear by rememberSaveable { mutableStateOf<Int?>(null) }

    val statistics = rememberLoaded(progressVersion, metric, range, chartDays, squaresYear) {
        val request = mutableListOf<Pair<String, Any?>>("metric" to metric, "range" to range)
        chartDays?.let { days ->
            request += "chartStart" to days.first.toString()
            request += "chartEnd" to days.last.toString()
        }
        // A whole year of squares: a calendar year, or the last 53 weeks.
        request += if (squaresYear != null) "squaresYear" to squaresYear else "squaresWeeks" to 53
        state.engine.send("statistics", arguments(*request.toTypedArray()), StatisticsState.serializer())
    }

    ShowLoaded(statistics.value) { shown ->
        Statistics(
            statistics = shown,
            navigator = navigator,
            metric = metric,
            range = if (chartDays == null) range else "",
            chartDays = chartDays,
            squaresYear = squaresYear,
            onMetric = { metric = it },
            onRange = {
                range = it
                // Chosen days take the place of the latest week, month or year until one is chosen again.
                chartDays = null
            },
            onChartDays = { chartDays = it },
            onSquaresYear = { squaresYear = it },
        )
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Statistics(
    statistics: StatisticsState,
    navigator: Navigator,
    metric: String,
    range: String,
    chartDays: ChartDays?,
    squaresYear: Int?,
    onMetric: (String) -> Unit,
    onRange: (String) -> Unit,
    onChartDays: (ChartDays?) -> Unit,
    onSquaresYear: (Int?) -> Unit,
) {
    val totals = statistics.totals

    Page {
        // As on the Mac: five even columns where there is room; on a phone three above and two in the
        // middle below, each figure under its name, the rows lined up at the top.
        BoxWithConstraints(Modifier.fillMaxWidth()) {
            val learned: @Composable (Modifier) -> Unit = { Total(totals.learnedCount.toString(), "Learned", "${totals.startedCount} started", it) }
            val answers: @Composable (Modifier) -> Unit = { Total("%,d".format(totals.reviewCount), "Answers", "all time", it) }
            val retention: @Composable (Modifier) -> Unit = { Total(totals.retentionText, "Retention", "remembered when due", it) }
            val accuracy: @Composable (Modifier) -> Unit = { Total(totals.accuracyText, "Accuracy", "of all answers", it) }
            val time: @Composable (Modifier) -> Unit = { Total(totals.timeText, "Study Time", "all time", it) }

            if (maxWidth >= 560.dp) {
                Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                    for (total in listOf(learned, answers, retention, accuracy, time)) total(Modifier.weight(1f))
                }
            } else {
                Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                        for (total in listOf(learned, answers, retention)) total(Modifier.weight(1f))
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                        Spacer(Modifier.weight(0.5f))
                        accuracy(Modifier.weight(1f))
                        time(Modifier.weight(1f))
                        Spacer(Modifier.weight(0.5f))
                    }
                }
            }
        }

        statistics.coverage?.let { coverage ->
            // Side by side where there is room, one under the other on a phone.
            FlowRow(Modifier.padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(24.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                CoverageRing("Characters", coverage.learnedCharacterCount, coverage.characterCount, "learned, of every kanji and kana")
                CoverageRing("Words You Can Read", coverage.readableWordCount, coverage.wordCount, "with every character learned")
            }
        }

        Row(Modifier.fillMaxWidth().padding(top = 8.dp), verticalAlignment = Alignment.CenterVertically) {
            Heading("Study Days", Modifier.weight(1f))
            MenuChip(
                label = squaresYear?.toString() ?: "Past Year",
                isActive = squaresYear != null,
                options = listOf<Pair<Int?, String>>(null to "Past Year") + statistics.activityYears.map { it to it.toString() },
                chosen = squaresYear,
                choose = onSquaresYear,
            )
        }
        ActivityCalendar(statistics.activity, squaresYear?.toString() ?: "the past year", Modifier.padding(bottom = 8.dp))

        Heading("Activity")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            SegmentedChoice(Metrics, metric, onMetric)
            SegmentedChoice(Ranges, range, onRange)
        }
        ChartDaysControl(if (range.isEmpty()) "week" else range, chartDays, onChartDays)
        BarChart(statistics.chart)

        if (statistics.levels.isNotEmpty()) {
            Heading("By JLPT level")
            statistics.levels.forEach { LevelRow(it) }
        }

        // What tomorrow brings, only when it brings something: the sessions choose the reviews
        // themselves, so a week of counts would be more than anyone needs.
        val tomorrow = statistics.forecast.getOrNull(1)?.count ?: 0
        if (tomorrow > 0) {
            Text(
                "Tomorrow: $tomorrow ${if (tomorrow == 1) "character" else "characters"} to review",
                color = Akarui.colors.ink,
                modifier = Modifier.padding(top = 8.dp),
            )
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

/** A share of the library: a ring with the percentage in it, and how many of how many. */
@Composable
private fun CoverageRing(title: String, count: Int, total: Int, detail: String) {
    val colors = Akarui.colors
    val share = if (total == 0) 0.0 else count.toDouble() / total
    val percent = share * 100
    // Whole percentages, with one decimal while it is under one percent but not nothing.
    val percentText = if (percent > 0 && percent < 1) "%.1f%%".format(percent) else "${percent.toInt()}%"

    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(16.dp),
        modifier = Modifier.semantics(mergeDescendants = true) { contentDescription = "$title: $percentText, $count of $total $detail" },
    ) {
        Box(Modifier.size(76.dp), contentAlignment = Alignment.Center) {
            Canvas(Modifier.size(76.dp)) {
                val stroke = 8.dp.toPx()
                val inset = stroke / 2
                val arcSize = Size(size.width - stroke, size.height - stroke)
                drawArc(colors.ghost, 0f, 360f, false, Offset(inset, inset), arcSize, style = Stroke(stroke))
                // From the top, clockwise; a little arc shows as soon as anything is learned.
                val sweep = if (count == 0) 0f else (maxOf(0.02, minOf(1.0, share)) * 360).toFloat()
                drawArc(colors.good, -90f, sweep, false, Offset(inset, inset), arcSize, style = Stroke(stroke, cap = StrokeCap.Round))
            }
            Text(percentText, fontSize = 16.sp, fontWeight = FontWeight.SemiBold, color = colors.ink, maxLines = 1)
        }
        Column(verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Text(title, fontWeight = FontWeight.SemiBold, color = colors.ink)
            Text("%,d of %,d".format(count, total), fontSize = 14.sp, color = colors.ink)
            MutedText(detail, fontSize = 12.sp)
        }
    }
}

/** The first and last day chosen for the chart, in order. */
data class ChartDays(val first: LocalDate, val last: LocalDate) {
    val dayCount: Int get() = (ChronoUnit.DAYS.between(first, last) + 1).toInt()

    /** "17–23 Dec 2026", "24 Nov – 23 Dec 2026", "29 Dec 2025 – 4 Jan 2026", "Thu 10 Dec 2026" */
    val text: String
        get() {
            val lastText = last.format(DateTimeFormatter.ofPattern("d MMM yyyy"))
            return when {
                first == last -> last.format(DateTimeFormatter.ofPattern("EEE d MMM yyyy"))
                first.year == last.year && first.month == last.month -> "${first.dayOfMonth}–$lastText"
                first.year == last.year -> "${first.format(DateTimeFormatter.ofPattern("d MMM"))} – $lastText"
                else -> "${first.format(DateTimeFormatter.ofPattern("d MMM yyyy"))} – $lastText"
            }
        }

    companion object {
        fun of(one: LocalDate, other: LocalDate) = if (one <= other) ChartDays(one, other) else ChartDays(other, one)
    }
}

private val ChartDaysSaver = androidx.compose.runtime.saveable.Saver<ChartDays?, String>(
    save = { days -> days?.let { "${it.first}|${it.last}" } ?: "" },
    restore = { text -> text.split('|').takeIf { it.size == 2 }?.let { ChartDays(LocalDate.parse(it[0]), LocalDate.parse(it[1])) } },
)

/**
 * The chart's days: the latest ones, or a first and last day chosen on a calendar, with arrows that move
 * chosen days back or forward by their own length, never past today.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun ChartDaysControl(range: String, days: ChartDays?, choose: (ChartDays?) -> Unit) {
    val colors = Akarui.colors
    var isPicking by remember { mutableStateOf(false) }
    val today = LocalDate.now()
    val latestName = when (range) {
        "month" -> "Last 30 Days"
        "year" -> "Last 12 Months"
        else -> "Last 7 Days"
    }

    fun move(shown: ChartDays, steps: Int) {
        val length = shown.dayCount.toLong() * steps
        var first = shown.first.plusDays(length)
        var last = shown.last.plusDays(length)
        if (last > today) {
            first = first.minusDays(ChronoUnit.DAYS.between(today, last))
            last = today
        }
        choose(ChartDays(first, last))
    }

    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
        AssistChip(
            onClick = { isPicking = true },
            label = { Text(days?.text ?: latestName) },
            leadingIcon = { Icon(Icons.Outlined.DateRange, contentDescription = null, modifier = Modifier.size(18.dp)) },
        )
        if (days != null) {
            IconButton(onClick = { move(days, -1) }) { Icon(Icons.AutoMirrored.Outlined.KeyboardArrowLeft, contentDescription = "The same number of days before") }
            IconButton(onClick = { move(days, 1) }, enabled = days.last < today) {
                Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = "The same number of days after")
            }
            TextButton(onClick = { choose(null) }) { Text("Latest", color = colors.accent) }
        }
    }

    if (isPicking) {
        val zone = ZoneOffset.UTC
        val pickerState = rememberDateRangePickerState(
            initialSelectedStartDateMillis = days?.first?.atStartOfDay(zone)?.toInstant()?.toEpochMilli(),
            initialSelectedEndDateMillis = days?.last?.atStartOfDay(zone)?.toInstant()?.toEpochMilli(),
            yearRange = 2000..today.year,
            selectableDates = object : SelectableDates {
                override fun isSelectableDate(utcTimeMillis: Long): Boolean = utcTimeMillis <= today.atStartOfDay(zone).toInstant().toEpochMilli()
                override fun isSelectableYear(year: Int): Boolean = year <= today.year
            },
        )
        fun dayOf(millis: Long) = java.time.Instant.ofEpochMilli(millis).atZone(zone).toLocalDate()

        DatePickerDialog(
            onDismissRequest = { isPicking = false },
            confirmButton = {
                TextButton(
                    onClick = {
                        val start = pickerState.selectedStartDateMillis
                        if (start != null) {
                            val first = dayOf(start)
                            choose(ChartDays.of(first, pickerState.selectedEndDateMillis?.let(::dayOf) ?: first))
                        }
                        isPicking = false
                    },
                    enabled = pickerState.selectedStartDateMillis != null,
                ) { Text("Show") }
            },
            dismissButton = { TextButton(onClick = { isPicking = false }) { Text("Cancel") } },
        ) {
            DateRangePicker(
                state = pickerState,
                title = { Text("Days for the chart", modifier = Modifier.padding(start = 24.dp, top = 16.dp)) },
                showModeToggle = true,
                modifier = Modifier.weight(1f),
            )
        }
    }
}

@Composable
private fun Total(value: String, label: String, detail: String, modifier: Modifier = Modifier) {
    val colors = Akarui.colors
    // A figure not known yet shows as a quiet dash.
    val isUnknown = value == "–" || value == "—"

    Column(modifier.semantics(mergeDescendants = true) {}, verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text(label, fontSize = 14.sp, fontWeight = FontWeight.Medium, color = colors.muted)
        Text(if (isUnknown) "—" else value, fontSize = 24.sp, fontWeight = FontWeight.SemiBold, color = if (isUnknown) colors.muted else colors.ink, maxLines = 1)
        MutedText(detail, fontSize = 12.sp)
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
