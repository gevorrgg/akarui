package app.akarui.android.ui.progress

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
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
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberDateRangePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.Saver
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.akarui.android.ui.theme.Akarui
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.time.temporal.ChronoUnit

/** The first and last day chosen for the chart, in order. */
data class ChartDays(val first: LocalDate, val last: LocalDate) {
    val dayCount: Int
        get() = (ChronoUnit.DAYS.between(first, last) + 1).toInt()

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

    /**
     * The same number of days, moved back (negative) or forward by whole lengths of themselves; days
     * that would run past today stop at today instead, keeping their length.
     */
    fun moved(byLengths: Int, today: LocalDate): ChartDays {
        val shift = dayCount.toLong() * byLengths
        var movedFirst = first.plusDays(shift)
        var movedLast = last.plusDays(shift)

        if (movedLast > today) {
            movedFirst = movedFirst.minusDays(ChronoUnit.DAYS.between(today, movedLast))
            movedLast = today
        }

        return ChartDays(movedFirst, movedLast)
    }

    companion object {
        /** The days between two picked dates, whichever was picked first. */
        fun of(one: LocalDate, other: LocalDate) = if (one <= other) ChartDays(one, other) else ChartDays(other, one)
    }
}

/** Keeps the chosen days across rotation as "first|last"; no days are kept as an empty text. */
internal val ChartDaysSaver = Saver<ChartDays?, String>(
    save = { days -> days?.let { "${it.first}|${it.last}" } ?: "" },
    restore = { text -> text.split('|').takeIf { it.size == 2 }?.let { ChartDays(LocalDate.parse(it[0]), LocalDate.parse(it[1])) } },
)

/**
 * The chart's days: the latest ones, or a first and last day chosen on a calendar, with arrows that move
 * chosen days back or forward by their own length, never past today, and Latest to go back.
 */
@Composable
internal fun ChartDaysControl(range: String, days: ChartDays?, choose: (ChartDays?) -> Unit) {
    var isPicking by remember { mutableStateOf(false) }
    val today = LocalDate.now()
    val latestName = when (range) {
        "month" -> "Last 30 Days"
        "year" -> "Last 12 Months"
        else -> "Last 7 Days"
    }

    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
        AssistChip(
            onClick = { isPicking = true },
            label = { Text(days?.text ?: latestName) },
            leadingIcon = { Icon(Icons.Outlined.DateRange, contentDescription = null, modifier = Modifier.size(18.dp)) },
        )

        if (days != null) {
            EarlierLaterButtons(
                canGoLater = days.last < today,
                goEarlier = { choose(days.moved(byLengths = -1, today)) },
                goLater = { choose(days.moved(byLengths = 1, today)) },
            )
            TextButton(onClick = { choose(null) }) { Text("Latest", color = Akarui.colors.accent) }
        }
    }

    if (isPicking) {
        ChartDaysPickerDialog(days, today, choose = choose, close = { isPicking = false })
    }
}

@Composable
private fun EarlierLaterButtons(canGoLater: Boolean, goEarlier: () -> Unit, goLater: () -> Unit) {
    IconButton(onClick = goEarlier) {
        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowLeft, contentDescription = "The same number of days before")
    }

    IconButton(onClick = goLater, enabled = canGoLater) {
        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = "The same number of days after")
    }
}

/**
 * Material's date range picker, limited to days up to today. Its dates are midnights in UTC, so the
 * conversion to and from days uses UTC too; one picked day makes a range of one day.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun ChartDaysPickerDialog(days: ChartDays?, today: LocalDate, choose: (ChartDays?) -> Unit, close: () -> Unit) {
    val zone = ZoneOffset.UTC
    fun millisOf(day: LocalDate): Long = day.atStartOfDay(zone).toInstant().toEpochMilli()
    fun dayOf(millis: Long): LocalDate = Instant.ofEpochMilli(millis).atZone(zone).toLocalDate()

    val pickerState = rememberDateRangePickerState(
        initialSelectedStartDateMillis = days?.first?.let(::millisOf),
        initialSelectedEndDateMillis = days?.last?.let(::millisOf),
        yearRange = 2000..today.year,
        selectableDates = object : SelectableDates {
            override fun isSelectableDate(utcTimeMillis: Long): Boolean = utcTimeMillis <= millisOf(today)
            override fun isSelectableYear(year: Int): Boolean = year <= today.year
        },
    )

    fun showPickedDays() {
        val startMillis = pickerState.selectedStartDateMillis

        if (startMillis != null) {
            val firstDay = dayOf(startMillis)
            val lastDay = pickerState.selectedEndDateMillis?.let(::dayOf) ?: firstDay
            choose(ChartDays.of(firstDay, lastDay))
        }

        close()
    }

    DatePickerDialog(
        onDismissRequest = close,
        confirmButton = {
            TextButton(onClick = ::showPickedDays, enabled = pickerState.selectedStartDateMillis != null) { Text("Show") }
        },
        dismissButton = { TextButton(onClick = close) { Text("Cancel") } },
    ) {
        DateRangePicker(
            state = pickerState,
            title = { Text("Days for the chart", modifier = Modifier.padding(start = 24.dp, top = 16.dp)) },
            showModeToggle = true,
            modifier = Modifier.weight(1f),
        )
    }
}
