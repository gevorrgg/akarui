package app.akarui.android.ui.session

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.engine.EngineException
import app.akarui.android.protocol.ExamRecord
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.SessionSummary
import app.akarui.android.reading.StudyReading
import app.akarui.android.reading.suggestReading
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.CancellationException

@Composable
internal fun SessionResults(state: AppState, summary: SessionSummary, navigator: Navigator) {
    Column(
        Modifier.fillMaxWidth().padding(top = 12.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        val exam = summary.exam
        if (exam != null) {
            ExamResults(exam, summary.durationText, navigator)
            return@Column
        }
        Title(summary.title, textAlign = TextAlign.Center)
        MutedText(summary.emptyText.ifBlank { summary.text }, textAlign = TextAlign.Center)
        if (summary.isEmpty) return@Column

        val score = listOfNotNull(
            summary.accuracyText.takeIf { it.isNotEmpty() }?.let { "$it on the first try" },
            summary.durationText.takeIf { it.isNotEmpty() },
        )
        if (score.isNotEmpty()) Heading(score.joinToString(" · "))
        if (summary.readableWordCount > 0) MutedText("New words you can read: ${summary.readableWordCount}")

        MaterialGroup("New characters", summary.newSymbols, navigator::openCharacter)
        MaterialGroup("New words", summary.newWords)
        MaterialGroup("Missed characters", summary.missedSymbols, navigator::openCharacter)
        if (summary.missedSymbols.isNotEmpty()) {
            QuietButton("Review missed characters", onClick = { navigator.startSession(summary.missedSymbols) })
        }
        MaterialGroup("Missed words", summary.missedWords)
        if (summary.missedWords.isNotEmpty()) {
            QuietButton("Review missed words", onClick = { navigator.startSession(focus = SessionFocus(words = summary.missedWords)) })
        }
        if (!summary.isQuick) {
            if (summary.categories.isNotEmpty()) {
                SurfaceBox(Modifier.fillMaxWidth()) {
                    Heading("By kind of question")
                    for (category in summary.categories) {
                        ResultLine(category.name, "${category.rightCount} of ${category.answerCount}")
                    }
                }
            }
        }
        if (summary.newWords.isNotEmpty() || summary.newSymbols.isNotEmpty()) ReadingSuggestion(state, summary, navigator)
        if (summary.canContinue) {
            QuietButton(
                "Continue Learning",
                onClick = { navigator.startSession() },
                modifier = Modifier.widthIn(max = 304.dp).fillMaxWidth().heightIn(min = 56.dp),
            )
        }
    }
}

@Composable
private fun MaterialGroup(label: String, items: List<String>, open: ((String) -> Unit)? = null) {
    if (items.isEmpty()) return
    Heading(label)
    FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.CenterHorizontally)) {
        for (item in items) {
            val action = if (open == null) Modifier else Modifier.clickable { open(item) }
            JapaneseText(item, fontSize = if (open == null) 24.sp else 32.sp, modifier = action.padding(4.dp))
        }
    }
}

@Composable
private fun ReadingSuggestion(state: AppState, summary: SessionSummary, navigator: Navigator) {
    var suggestion by remember(summary) { mutableStateOf<StudyReading?>(null) }
    LaunchedEffect(summary) {
        // An optional offline pack must never block or obscure the learning results.
        val reading = state.reading
        reading.open()
        if (reading.library == null) return@LaunchedEffect
        reading.reloadProfile(state.engine)
        suggestion = try {
            reading.suggestReading(state.engine, summary.newSymbols, summary.newWords)
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: android.database.sqlite.SQLiteException) {
            null
        } catch (_: EngineException) {
            null
        }
    }
    suggestion?.let { choice ->
        SurfaceBox(Modifier.fillMaxWidth()) {
            Heading("Read what you just learned")
            JapaneseText(choice.text.title, 22.sp)
            MutedText("${choice.text.readingMinutes} min · Includes ${choice.matches.joinToString("、")}")
            LinkButton("Open text", onClick = { navigator.openReader(choice.text.uid) })
        }
    }
}

@Composable
private fun ExamResults(exam: ExamRecord, duration: String, navigator: Navigator) {
    Title("Exam results · ${exam.scoreText}", textAlign = TextAlign.Center)
    MutedText("${exam.category} · ${exam.mode} · ${exam.date}", textAlign = TextAlign.Center)
    Heading("${exam.rightCount} right · ${exam.questionCount - exam.rightCount} wrong · $duration")
    if (exam.changeText.isNotEmpty()) MutedText(exam.changeText)
    if (exam.skills.isNotEmpty()) {
        SurfaceBox(Modifier.fillMaxWidth()) {
            for (skill in exam.skills) ResultLine(skill.name, skill.scoreText)
        }
    }
    if (exam.mistakes.isNotEmpty()) {
        QuietButton("Practise mistakes", onClick = { navigator.startSession(focus = SessionFocus(examMistakes = true)) })
    }
    QuietButton("Retake Exam", onClick = { navigator.startSession(focus = SessionFocus(retake = true)) })

    // A large "All" exam may have thousands of mistakes. Render one manageable page at a time.
    if (exam.mistakes.isNotEmpty()) {
        var page by remember(exam) { mutableIntStateOf(0) }
        val pageSize = 12
        Heading("Mistakes · ${exam.mistakes.size}")
        for (mistake in exam.mistakes.drop(page * pageSize).take(pageSize)) {
            SurfaceBox(Modifier.fillMaxWidth().clickable {
                if (mistake.wordId != null) navigator.openWord(mistake.wordId) else navigator.openCharacter(mistake.symbol)
            }) {
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    if (mistake.wordId == null) JapaneseText(mistake.symbol, fontSize = 32.sp)
                    Column(Modifier.weight(1f)) {
                        if (mistake.wordId != null) JapaneseText(mistake.symbol, fontSize = 24.sp)
                        Text("Your answer: ${mistake.answer}", color = Akarui.colors.missed)
                        Text("Correct: ${mistake.correct}", color = Akarui.colors.good)
                    }
                }
            }
        }
        Row {
            if (page > 0) LinkButton("Previous", onClick = { page-- })
            if ((page + 1) * pageSize < exam.mistakes.size) LinkButton("Next mistakes", onClick = { page++ })
        }
    }
}

@Composable
private fun ResultLine(name: String, value: String) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        Text(name, Modifier.weight(1f), color = Akarui.colors.ink)
        MutedText(value)
    }
}
