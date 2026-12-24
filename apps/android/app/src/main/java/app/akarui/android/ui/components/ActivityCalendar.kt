package app.akarui.android.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.ActivitySquares
import app.akarui.android.protocol.DaySquare
import app.akarui.android.ui.theme.Akarui
import kotlin.math.floor

private val WeekdayNames = listOf("Mon", "", "Wed", "", "Fri", "", "")

/**
 * The days as squares, read like a calendar: the months over their weeks, the weekdays beside the rows,
 * a key from less to more, and what a day held when it is tapped. Where the width allows a whole year
 * the squares grow to fill it; on a phone the weeks scroll sideways, starting at the latest, with the
 * weekdays and the line under them staying in place. The same calendar as the Mac's and iPhone's.
 */
@Composable
fun ActivityCalendar(activity: ActivitySquares, periodName: String?, modifier: Modifier = Modifier) {
    val colors = Akarui.colors
    val shades = colors.activityShades
    var chosenDay by remember(activity) { mutableStateOf<DaySquare?>(null) }
    val weekCount = activity.weeks.size.coerceAtLeast(1)
    val weekdayColumn = 30.dp
    val monthRow = 18.dp
    val summary = remember(activity, periodName) { summary(activity, periodName) }

    BoxWithConstraints(modifier.fillMaxWidth()) {
        val fitting = (maxWidth - weekdayColumn) / weekCount
        // As large as fits, never larger than usual; below the smallest, the weeks scroll instead.
        val scrolls = fitting < 9.dp
        val step: Dp = if (scrolls) 13.dp else minOf(18.dp, Dp(floor(fitting.value)))
        val gap = maxOf(2.dp, Dp((step.value * 0.2f).let { kotlin.math.round(it) }))
        val square = step - gap
        val scroll = rememberScrollState()

        LaunchedEffect(scroll.maxValue, activity) { if (scrolls) scroll.scrollTo(scroll.maxValue) }

        Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Row {
                Column(Modifier.width(weekdayColumn)) {
                    Spacer(Modifier.height(monthRow))
                    for (name in WeekdayNames) {
                        Box(Modifier.height(step), contentAlignment = Alignment.CenterStart) {
                            Text(name, fontSize = 10.sp, color = colors.muted, softWrap = false, modifier = Modifier.wrapContentHeight(unbounded = true))
                        }
                    }
                }

                Column(if (scrolls) Modifier.horizontalScroll(scroll) else Modifier) {
                    // Each month's name over the first of its weeks; a name runs on over the next weeks.
                    Box(Modifier.width(step * weekCount).height(monthRow)) {
                        activity.monthLabels.forEachIndexed { index, label ->
                            if (label.isNotEmpty()) {
                                Text(label, fontSize = 10.sp, color = colors.muted, softWrap = false, modifier = Modifier.offset(x = step * index))
                            }
                        }
                    }

                    Canvas(
                        modifier = Modifier
                            .width(step * weekCount)
                            .height(step * 7)
                            .semantics { contentDescription = summary }
                            .pointerInput(activity, step) {
                                // A tap shows the day; a second tap on it hides it again.
                                detectTapGestures { position ->
                                    val weekIndex = (position.x / step.toPx()).toInt()
                                    val dayIndex = (position.y / step.toPx()).toInt()
                                    val tapped = activity.weeks.getOrNull(weekIndex)?.getOrNull(dayIndex)?.takeIf { !it.isOutside }
                                    chosenDay = if (tapped?.key == chosenDay?.key) null else tapped
                                }
                            },
                    ) {
                        val stepPx = step.toPx()
                        val side = square.toPx()
                        activity.weeks.forEachIndexed { weekIndex, week ->
                            week.forEachIndexed { dayIndex, day ->
                                if (day.isOutside) return@forEachIndexed
                                val topLeft = Offset(weekIndex * stepPx, dayIndex * stepPx)
                                val corner = CornerRadius(side * 0.25f)
                                drawRoundRect(
                                    color = if (shades.isEmpty()) colors.ghost else shades[day.shade.coerceIn(0, shades.lastIndex)],
                                    topLeft = topLeft,
                                    size = Size(side, side),
                                    cornerRadius = corner,
                                )
                                if (day.key == chosenDay?.key) {
                                    drawRoundRect(colors.ink.copy(alpha = 0.7f), topLeft, Size(side, side), corner, style = Stroke(1.5.dp.toPx()))
                                }
                            }
                        }
                    }
                }
            }

            Row(
                Modifier.then(if (scrolls) Modifier.fillMaxWidth() else Modifier.width(weekdayColumn + step * weekCount - gap)),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(12.dp),
            ) {
                // The tapped day, or the period at a glance.
                Text(
                    chosenDay?.description ?: summary,
                    fontSize = 13.sp,
                    color = if (chosenDay == null) colors.muted else colors.ink,
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.weight(1f),
                )
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text("Less", fontSize = 10.sp, color = colors.muted)
                    for (shade in shades) Box(Modifier.size(10.dp).background(shade, RoundedCornerShape(2.5.dp)))
                    Text("More", fontSize = 10.sp, color = colors.muted)
                }
            }
        }
    }
}

/** "48 days of study, 1,312 answers in 2026 · 3 days in a row" */
private fun summary(activity: ActivitySquares, periodName: String?): String {
    val days = activity.weeks.flatten().filter { !it.isOutside }
    val studiedDays = days.count { it.answerCount > 0 }
    val answers = days.sumOf { it.answerCount }
    val dayWord = if (studiedDays == 1) "day" else "days"
    val answerWord = if (answers == 1) "answer" else "answers"
    val period = periodName?.let { " in $it" } ?: ""
    return "$studiedDays $dayWord of study, ${"%,d".format(answers)} $answerWord$period · ${activity.streakText}"
}
