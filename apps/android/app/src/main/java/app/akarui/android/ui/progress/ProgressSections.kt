package app.akarui.android.ui.progress

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.ActivityChart
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.DifficultCharacter
import app.akarui.android.protocol.LevelProgress
import app.akarui.android.protocol.ExamRecord
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.SurfaceBox
import app.akarui.android.protocol.SkillStrength
import app.akarui.android.protocol.StatisticsCoverage
import app.akarui.android.protocol.StatisticsState
import app.akarui.android.protocol.StatisticsTotals
import app.akarui.android.protocol.TrapCount
import app.akarui.android.ui.components.ActivityCalendar
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MenuChip
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.theme.Akarui
import kotlinx.serialization.json.JsonPrimitive

/** From this width the five totals stand in one row. */
private val OneRowOfTotalsWidth = 560.dp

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

/**
 * The five totals. As on the Mac: five even columns where there is room; on a phone three above and two
 * in the middle below, each figure under its name, the rows lined up at the top.
 */
@Composable
internal fun TotalsSection(totals: StatisticsTotals) {
    val learned: @Composable (Modifier) -> Unit = { TotalFigure(totals.learnedCount.toString(), "Learned", "${totals.startedCount} started", it) }
    val answers: @Composable (Modifier) -> Unit = { TotalFigure("%,d".format(totals.reviewCount), "Answers", "all time", it) }
    val retention: @Composable (Modifier) -> Unit = { TotalFigure(totals.retentionText, "Retention", "remembered when due", it) }
    val accuracy: @Composable (Modifier) -> Unit = { TotalFigure(totals.accuracyText, "Accuracy", "of all answers", it) }
    val studyTime: @Composable (Modifier) -> Unit = { TotalFigure(totals.timeText, "Study Time", "all time", it) }

    BoxWithConstraints(Modifier.fillMaxWidth()) {
        if (maxWidth >= OneRowOfTotalsWidth) {
            Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                for (total in listOf(learned, answers, retention, accuracy, studyTime)) {
                    total(Modifier.weight(1f))
                }
            }
        } else {
            Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                    for (total in listOf(learned, answers, retention)) {
                        total(Modifier.weight(1f))
                    }
                }

                Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                    Spacer(Modifier.weight(0.5f))
                    accuracy(Modifier.weight(1f))
                    studyTime(Modifier.weight(1f))
                    Spacer(Modifier.weight(0.5f))
                }
            }
        }
    }
}

/** How much of AKARUI is learned: characters, and words the learner can read. Side by side where there is room. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun CoverageSection(coverage: StatisticsCoverage) {
    FlowRow(Modifier.padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(24.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
        CoverageRing("Characters", coverage.learnedCharacterCount, coverage.characterCount, "learned, of every kanji and kana")
        CoverageRing("Words You Can Read", coverage.readableWordCount, coverage.wordCount, "with every character learned")
    }
}

/** The squares of study days, for the past year or a chosen calendar year. */
@Composable
internal fun StudyDaysSection(statistics: StatisticsState, squaresYear: Int?, chooseYear: (Int?) -> Unit) {
    Row(Modifier.fillMaxWidth().padding(top = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        Heading("Study Days", Modifier.weight(1f))
        MenuChip(
            label = squaresYear?.toString() ?: "Past Year",
            isActive = squaresYear != null,
            options = listOf<Pair<Int?, String>>(null to "Past Year") + statistics.activityYears.map { it to it.toString() },
            chosen = squaresYear,
            choose = chooseYear,
        )
    }

    if (statistics.streakText.isNotEmpty()) MutedText(statistics.streakText)
    ActivityCalendar(statistics.activity, squaresYear?.toString() ?: "the past year", Modifier.padding(bottom = 8.dp))
}

/** The bar chart, with what it measures, over which span, and the control for its days. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun ActivitySection(
    chart: ActivityChart,
    metric: String,
    range: String,
    chartDays: ChartDays?,
    chooseMetric: (String) -> Unit,
    chooseRange: (String) -> Unit,
    chooseChartDays: (ChartDays?) -> Unit,
) {
    Heading("Activity")

    FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        SegmentedChoice(Metrics, metric, chooseMetric)
        SegmentedChoice(Ranges, range, chooseRange)
    }

    ChartDaysControl(range.ifEmpty { "week" }, chartDays, chooseChartDays)
    ActivityBarChart(chart)
}

/** How much of each JLPT level is learned. */
@Composable
internal fun LevelsSection(levels: List<LevelProgress>) {
    if (levels.isEmpty()) {
        return
    }

    Heading("Scripts and JLPT levels")

    for (level in levels) {
        val share = if (level.totalCount == 0) 0.0 else level.learnedCount.toDouble() / level.totalCount
        ShareRow(level.name, share, "${level.learnedCount} learned · ${level.startedCount} started · ${level.totalCount} in all")
    }
}

/**
 * What tomorrow brings, only when it brings something: the sessions choose the reviews themselves, so a
 * week of counts would be more than anyone needs.
 */
@Composable
internal fun TomorrowsReviewsLine(statistics: StatisticsState) {
    val tomorrowsCount = statistics.forecast.getOrNull(1)?.count ?: 0

    if (tomorrowsCount <= 0) {
        return
    }

    val characters = if (tomorrowsCount == 1) "character" else "characters"
    Text("Tomorrow: $tomorrowsCount $characters to review", color = Akarui.colors.ink, modifier = Modifier.padding(top = 8.dp))
}

/** How strong each skill is, from recognition to writing. */
@Composable
internal fun SkillsSection(skills: List<SkillStrength>, practise: (String) -> Unit) {
    if (skills.isEmpty()) {
        return
    }

    Heading("Skills")

    for (skill in skills) {
        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) { ShareRow(skill.name, skill.strength, "${(skill.strength * 100).toInt()}%") }
            if (skill.quickId.isNotEmpty()) LinkButton("Practise", onClick = { practise(skill.quickId) })
        }
    }
}

@Composable
internal fun ExamHistory(history: List<ExamRecord>) {
    if (history.isEmpty()) return
    Heading("Exam history")
    var shown by rememberSaveable { mutableIntStateOf(8) }
    for (exam in history.take(shown)) {
        SurfaceBox(Modifier.fillMaxWidth()) {
            Text("${exam.category} · ${exam.scoreText}", color = Akarui.colors.ink)
            MutedText("${exam.date} · ${exam.mode} · ${exam.rightCount}/${exam.questionCount} right")
            if (exam.changeText.isNotEmpty()) MutedText(exam.changeText)
        }
    }
    if (history.size > shown) LinkButton("More results", onClick = { shown += 8 })
}

/** The characters missed most, each opening its page when tapped. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun DifficultCharactersSection(characters: List<DifficultCharacter>, open: (String) -> Unit) {
    if (characters.isEmpty()) {
        return
    }

    Heading("Difficult characters")

    FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        for (character in characters) {
            DifficultCharacterButton(character, open = { open(character.symbol) })
        }
    }
}

/** The mistakes made most often, how many times, and advice for each. */
@Composable
internal fun CommonMixUpsSection(traps: List<TrapCount>) {
    if (traps.isEmpty()) {
        return
    }

    Heading("Common mix-ups")

    for (trap in traps) {
        Column(Modifier.padding(vertical = 4.dp)) {
            Text("${trap.name} · ${trap.count}", color = Akarui.colors.ink)
            MutedText(trap.advice, fontSize = 13.sp)
        }
    }
}
