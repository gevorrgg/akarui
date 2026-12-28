package app.akarui.android.ui.session.questions

import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.unit.dp
import app.akarui.android.protocol.AnswerOption
import app.akarui.android.protocol.Answers
import app.akarui.android.protocol.DrawingState
import app.akarui.android.protocol.Question
import app.akarui.android.protocol.StrokePresentation
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.CharacterCard
import app.akarui.android.ui.components.DrawingPad
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.ModelStroke
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.StrokeCanvas
import app.akarui.android.ui.components.StrokeScene
import app.akarui.android.ui.components.rememberStrokeOrderAnimation
import app.akarui.android.ui.components.rememberStrokePaths
import app.akarui.android.ui.theme.Drawing
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.delay
import kotlin.math.hypot

/** Write the character. The engine sets the mode (guided or free) from the settings and the card. */
@Composable
fun DrawingQuestionView(context: QuestionContext, question: Question.Drawing) {
    var drawing by remember(question) { mutableStateOf<DrawingState?>(null) }
    var isStudying by remember(question) { mutableStateOf(question.studyMilliseconds != null) }

    LaunchedEffect(question) {
        drawing = context.state.attempt("Opening the writing pad") { context.state.engine.send("drawing.start", arguments(), DrawingState.serializer()) }
    }

    // Some questions show the character for a moment first, then ask for it from memory.
    LaunchedEffect(question) {
        val studyTime = question.studyMilliseconds ?: return@LaunchedEffect
        delay(studyTime.toLong())
        isStudying = false
    }

    PromptView(context, question.prompt)

    val shown = drawing ?: return

    Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
        if (isStudying) {
            BigCharacter(shown.symbol)
        } else {
            DrawingPad(context.state, shown, isLocked = context.isAnswered, isRight = context.isRight,
                revealOnFinish = !context.step.isExam) { judgedDrawing ->
                context.answer(Answers.drawing(judgedDrawing))
            }
        }
    }
}

/** The strokes play in an order with one mistake in it; tap the stroke that is out of place. */
@Composable
fun StrokeOrderQuestionView(context: QuestionContext, question: Question.StrokeOrder) {
    val strokes = context.findStrokes(question.symbol) ?: return
    val paths = rememberStrokePaths(strokes.paths)
    var playCount by remember { mutableIntStateOf(0) }
    val progressInPlayOrder = rememberStrokeOrderAnimation(rememberStrokePaths(question.shownOrder.map { strokes.paths[it] }), playCount, Akarui.appearance.usesAnimations)
    val colors = Akarui.colors
    val canvasSize = Akarui.appearance.canvasSize.dp

    val shownStrokes = question.shownOrder.mapIndexed { position, strokeIndex ->
        val isSwapped = context.isAnswered && strokeIndex in question.swappedStrokes
        val swappedColor = if (context.isRight) colors.good else colors.missed
        ModelStroke(strokeIndex, if (isSwapped) swappedColor else colors.ink, Drawing.INK_WIDTH, progressInPlayOrder.getOrElse(position) { 1f })
    }

    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Box(
            Modifier.pointerInput(strokes, context.isAnswered) {
                detectTapGestures { tap ->
                    if (context.isAnswered) {
                        return@detectTapGestures
                    }

                    val unit = Drawing.MODEL_BOX / size.width
                    val nearest = findNearestStroke(strokes, tap.x * unit, tap.y * unit)

                    if (nearest != null) {
                        context.answer(Answers.strokeOrder(nearest))
                    }
                }
            },
        ) {
            StrokeCanvas(paths, StrokeScene(strokes = shownStrokes), canvasSize)
        }

        LinkButton("Play again", onClick = { playCount += 1 })
    }
}

/** The stroke whose line passes closest to the tap, if any is near enough to mean it. */
private fun findNearestStroke(strokes: StrokePresentation, x: Float, y: Float): Int? {
    var nearestIndex: Int? = null
    var nearestDistance = Double.MAX_VALUE

    strokes.points.forEachIndexed { index, points ->
        for (point in points) {
            val distance = hypot(point.x - x, point.y - y)

            if (distance < nearestDistance) {
                nearestDistance = distance
                nearestIndex = index
            }
        }
    }

    val isNearEnough = nearestDistance < 9

    return if (isNearEnough) nearestIndex else null
}

/** Recall the card, then say honestly which rows you remembered. */
@Composable
fun CardRecallView(context: QuestionContext, question: Question.CardRecall) {
    var isRevealed by remember(question) { mutableStateOf(false) }
    val remembered = remember(question) { mutableStateMapOf<String, Boolean>() }
    val card = context.findCard(question.symbol)

    if (!isRevealed) {
        BigCharacter(question.symbol)
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            PrimaryButton("Show the card", onClick = { isRevealed = true })
        }
        return
    }

    if (card != null) {
        CharacterCard(card, context.speak)
    } else {
        BigCharacter(question.symbol)
    }

    MutedText("Which did you remember?")

    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        for (row in question.rows) {
            FilterChip(
                selected = remembered[row] == true,
                enabled = !context.isAnswered,
                onClick = { remembered[row] = remembered[row] != true },
                label = { Text(row) },
            )
        }
    }

    if (!context.isAnswered) {
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            PrimaryButton("Done", onClick = {
                val answer = question.rows.associateWith { row -> remembered[row] == true }
                context.answer(Answers.cardRecall(answer))
            })
        }
    }
}

/** One line of the card may be false: find it, or say that all are right. */
@Composable
fun ProofreadingView(context: QuestionContext, question: Question.Proofreading) {
    var chosen by remember(question) { mutableStateOf<String?>(null) }
    val solution = question.falseRow ?: NONE

    BigCharacter(question.symbol)

    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        for (row in question.rows) {
            val option = AnswerOption(value = row.row, label = row.text, style = "japanese")
            val look = lookAfterAnswer(context.isAnswered, row.row, setOfNotNull(chosen), setOf(solution))

            OptionButton(option, look, enabled = !context.isAnswered, modifier = Modifier.fillMaxWidth()) {
                chosen = row.row
                context.answer(Answers.proofreading(row.row))
            }
        }

        val allRight = AnswerOption(value = NONE, label = "All of it is right")
        val allRightLook = lookAfterAnswer(context.isAnswered, NONE, setOfNotNull(chosen), setOf(solution))

        OptionButton(allRight, allRightLook, enabled = !context.isAnswered, modifier = Modifier.fillMaxWidth()) {
            chosen = NONE
            context.answer(Answers.proofreading(NONE))
        }
    }

    if (context.isMissed && question.falseRow != null) {
        MutedText("Right: ${question.correctText}")
    }
}

private const val NONE = "none"
