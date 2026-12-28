package app.akarui.android.ui.session.questions

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.relocation.BringIntoViewRequester
import androidx.compose.foundation.relocation.bringIntoViewRequester
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Answers
import app.akarui.android.protocol.DrawingState
import app.akarui.android.protocol.Question
import app.akarui.android.protocol.WordPart
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.DrawingPad
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.theme.Akarui
import kotlinx.serialization.json.JsonElement

/**
 * "Write it in Japanese": an English word and a sentence with a gap for it. The learner draws the
 * word one kanji at a time; its kana already stands in place. The reading is shown on request.
 */
@Composable
fun WordDrawingView(context: QuestionContext, question: Question.WordDrawing) {
    val finishedDrawings = remember(question) { mutableStateListOf<JsonElement>() }
    var hasSeenReading by remember(question) { mutableStateOf(false) }
    val drawnPartCount = question.parts.count { it.isDrawn }

    fun finishKanji(judgedDrawing: JsonElement) {
        finishedDrawings.add(judgedDrawing)
        val isWordFinished = finishedDrawings.size == drawnPartCount

        if (isWordFinished) {
            context.answer(Answers.wordDrawing(finishedDrawings.toList(), hasSeenReading))
        }
    }

    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(question.meaning, fontSize = 26.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink, textAlign = TextAlign.Center)
        PromptView(context, question.prompt)
        WordSoFar(question.parts, finishedDrawings.size, context.isAnswered, context.step.isExam,
            color = if (context.isRight) Akarui.colors.good else Akarui.colors.ink)

        if (hasSeenReading) {
            JapaneseText(question.reading, fontSize = 22.sp, color = Akarui.colors.muted)
        } else if (!context.isAnswered && !context.step.isExam) {
            LinkButton("Show the reading", onClick = { hasSeenReading = true })
        }

        val isStillWriting = !context.isAnswered && finishedDrawings.size < drawnPartCount

        if (isStillWriting) {
            KanjiPad(context, question, position = finishedDrawings.size, onFinished = ::finishKanji)
        }
    }
}

/** Exam slots stay blank until the entire word is graded, even if a part was submitted. */
@Composable
private fun WordSoFar(parts: List<WordPart>, writtenCount: Int, isWhole: Boolean, isExam: Boolean, color: Color) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(4.dp, Alignment.CenterHorizontally), verticalArrangement = Arrangement.Bottom) {
        parts.forEachIndexed { index, part ->
            val kanjiBefore = parts.take(index).count { it.isDrawn }
            val submitted = kanjiBefore < writtenCount
            if (part.isDrawn && !isWhole && (isExam || !submitted)) {
                val tint = if (submitted) Akarui.colors.muted.copy(alpha = 0.4f) else Akarui.colors.muted
                Box(Modifier.width(40.dp).height(2.dp).background(tint).semantics {
                    contentDescription = if (submitted) "Part ${kanjiBefore + 1} submitted" else "Part ${kanjiBefore + 1} blank"
                })
            } else {
                JapaneseText(part.text, fontSize = 40.sp, color = color)
            }
        }
    }
}

/** The pad for one kanji of the word. [position] counts only the kanji that are drawn. */
@Composable
private fun KanjiPad(context: QuestionContext, question: Question.WordDrawing, position: Int, onFinished: (JsonElement) -> Unit) {
    var drawing by remember(question, position) { mutableStateOf<DrawingState?>(null) }
    val padInView = remember { BringIntoViewRequester() }

    LaunchedEffect(question, position) {
        drawing = context.state.attempt("Opening the writing pad") {
            context.state.engine.send("drawing.start", arguments("position" to position), DrawingState.serializer())
        }
    }

    val shown = drawing ?: return

    // On a small screen the pad would start below the edge, and drawing on it does not scroll the page.
    LaunchedEffect(shown) { padInView.bringIntoView() }

    Box(Modifier.bringIntoViewRequester(padInView)) {
        DrawingPad(context.state, shown, revealOnFinish = !context.step.isExam) { judgedDrawing -> onFinished(judgedDrawing) }
    }
}
