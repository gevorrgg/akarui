package app.akarui.android.ui.progress

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.relocation.BringIntoViewRequester
import androidx.compose.foundation.relocation.bringIntoViewRequester
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.onPlaced
import app.akarui.android.AppState
import app.akarui.android.protocol.StatisticsState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.components.MutedText
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.AwaitFirstContent
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.Loaded
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.PageProjection
import app.akarui.android.ui.rememberProjection
import app.akarui.android.ui.theme.Akarui

/** How many weeks the study-day squares show when no calendar year is chosen: a whole year. */
private const val PAST_YEAR_WEEKS = 53

/**
 * What the learner chose to see on the Progress page: the chart's measure and span, the chart's own
 * days if any were picked, and the year of the study-day squares.
 */
private data class StatisticsChoices(
    /** "time", "answers" or "learned". */
    val metric: String,
    /** "week", "month" or "year": the latest days of that length. */
    val range: String,
    /** Days picked on the calendar, which take the place of [range]; null for the latest days. */
    val chartDays: ChartDays?,
    /** The calendar year of the squares; null for the past year. */
    val squaresYear: Int?,
) {
    /** The choices as the engine's statistics request takes them. */
    fun engineArguments(): Array<Pair<String, Any?>> {
        val request = mutableListOf<Pair<String, Any?>>("metric" to metric, "range" to range)

        if (chartDays != null) {
            request += "chartStart" to chartDays.first.toString()
            request += "chartEnd" to chartDays.last.toString()
        }

        request += if (squaresYear != null) "squaresYear" to squaresYear else "squaresWeeks" to PAST_YEAR_WEEKS
        return request.toTypedArray()
    }
}

/** Statistics that answer real questions: how much is known, how well it is remembered, what is hard. */
@Composable
internal fun ProgressSection(
    state: AppState,
    navigator: Navigator,
    projection: PageProjection<StatisticsState>,
    opensStudyDays: Boolean,
    onCalendarShown: () -> Unit,
    layout: @Composable (loading: Boolean, statistics: @Composable () -> Unit) -> Unit,
) {
    LaunchedEffect(state) { if (state.reading.historyVersion == 0) state.attempt("Loading reading history") { state.reading.reloadHistory() } }
    var metric by rememberSaveable { mutableStateOf("time") }
    var range by rememberSaveable { mutableStateOf("week") }
    var chartDays by rememberSaveable(stateSaver = ChartDaysSaver) { mutableStateOf<ChartDays?>(null) }
    var squaresYear by rememberSaveable { mutableStateOf<Int?>(null) }
    // Retain the disclosure across loading states without changing the statistics request.
    var levelsExpanded by rememberSaveable { mutableStateOf(true) }
    val choices = StatisticsChoices(metric, range, chartDays, squaresYear)

    val statistics = rememberProjection(projection, choices to state.marks.difficultyVersion) {
        state.engine.send("statistics", arguments(*choices.engineArguments()), StatisticsState.serializer())
    }

    layout(statistics is Loaded.Loading) {
        if (statistics is Loaded.Loading) {
            AwaitFirstContent()
            LinearProgressIndicator(Modifier.fillMaxWidth(), color = Akarui.colors.accent)
            return@layout
        }
        ShowLoaded(statistics) { shown ->
            StatisticsContent(
                state = state,
                statistics = shown,
                navigator = navigator,
                opensStudyDays = opensStudyDays,
                onCalendarShown = onCalendarShown,
                metric = metric,
                // While days are picked, no span is highlighted.
                range = if (chartDays == null) range else "",
                chartDays = chartDays,
                squaresYear = squaresYear,
                levelsExpanded = levelsExpanded,
                toggleLevels = { levelsExpanded = !levelsExpanded },
                chooseMetric = { metric = it },
                chooseRange = {
                    range = it
                    // Picked days give way to the latest week, month or year once a span is chosen again.
                    chartDays = null
                },
                chooseChartDays = { chartDays = it },
                chooseSquaresYear = { squaresYear = it },
            )
        }
    }
}

/** The page, section by section, from the totals at the top to the common mix-ups at the bottom. */
@Composable
private fun StatisticsContent(
    state: AppState,
    statistics: StatisticsState,
    navigator: Navigator,
    opensStudyDays: Boolean,
    onCalendarShown: () -> Unit,
    metric: String,
    range: String,
    chartDays: ChartDays?,
    squaresYear: Int?,
    levelsExpanded: Boolean,
    toggleLevels: () -> Unit,
    chooseMetric: (String) -> Unit,
    chooseRange: (String) -> Unit,
    chooseChartDays: (ChartDays?) -> Unit,
    chooseSquaresYear: (Int?) -> Unit,
) {
    Column(verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap)) {
        TotalsSection(statistics.totals)
        statistics.coverage?.let { CoverageSection(it) }
        MutedText("${statistics.knownWordCount} words known · Texts: ${state.reading.historySnapshot.countText}")
        // Learn's streak opens the whole calendar, not only its heading. Once visible it behaves
        // like any other section: changing a range or returning from practice must not scroll again.
        val calendar = remember { BringIntoViewRequester() }
        var placed by remember { mutableStateOf(false) }
        Column(
            Modifier.bringIntoViewRequester(calendar).onPlaced { placed = true },
            verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap),
        ) {
            StudyDaysSection(statistics, squaresYear, chooseSquaresYear)
        }
        LaunchedEffect(placed, opensStudyDays) {
            if (placed && opensStudyDays) {
                calendar.bringIntoView()
                onCalendarShown()
            }
        }
        ActivitySection(statistics.chart, metric, range, chartDays, chooseMetric, chooseRange, chooseChartDays)
        LevelsSection(statistics.levels, levelsExpanded, toggleLevels)
        TomorrowsReviewsLine(statistics)
        SkillsSection(statistics.skills) { navigator.startSession(focus = SessionFocus(quickId = it)) }
        DifficultCharactersSection(statistics.difficultCharacters, open = navigator::openCharacter)
        CommonMixUpsSection(statistics.traps)
    }
}
