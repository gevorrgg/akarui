package app.akarui.android.ui.components

import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.material3.TextButton
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.positionChange
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.DrawingState
import app.akarui.android.protocol.FreehandResult
import app.akarui.android.protocol.HintResult
import app.akarui.android.protocol.RestartResult
import app.akarui.android.protocol.StrokePoint
import app.akarui.android.protocol.StrokeVerdict
import app.akarui.android.protocol.UndoResult
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.theme.Drawing
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.buildJsonObject

/**
 * Where the learner writes a character with a finger or a stylus. In guided modes the engine
 * judges every stroke as it is written (its order, direction and shape, from real stroke data);
 * in free mode the whole character is judged at the end. The pad never judges by pixels.
 *
 * @param isRight Whether the drawing was judged right: it is then shown in green.
 * @param revealOnFinish False in exams: an individual submitted part must not expose a model
 * or stroke-level feedback before the engine has graded the whole question.
 */
@Composable
fun DrawingPad(
    state: AppState,
    drawing: DrawingState,
    isLocked: Boolean = false,
    isRight: Boolean = false,
    revealOnFinish: Boolean = true,
    onFinished: (suspend (JsonElement) -> Unit)? = null,
) {
    val colors = Akarui.colors
    val paths = rememberStrokePaths(drawing.strokes.paths)
    val scope = rememberCoroutineScope()

    var drawnCount by remember(drawing) { mutableIntStateOf(0) }
    var nextStrokeIndex by remember(drawing) { mutableStateOf(drawing.nextStrokeIndex) }
    var message by remember(drawing) { mutableStateOf("") }
    var hintIndex by remember(drawing) { mutableStateOf<Int?>(null) }
    var isFinished by remember(drawing) { mutableStateOf(false) }
    var isBusy by remember(drawing) { mutableStateOf(false) }
    val written = remember(drawing) { mutableStateListOf<List<StrokePoint>>() }
    var accepted by remember(drawing) { mutableStateOf<List<Boolean>>(emptyList()) }
    var replays by remember(drawing) { mutableIntStateOf(0) }
    val liveStroke = remember(drawing) { mutableStateListOf<StrokePoint>() }

    val isDisabled = isLocked || isFinished || isBusy

    suspend fun finish(judgedDrawing: JsonElement) {
        isFinished = true
        onFinished?.invoke(judgedDrawing)
    }

    suspend fun judgeStroke(points: List<StrokePoint>) {
        isBusy = true

        try {
            val verdict = state.attempt("Checking the stroke") {
                state.engine.send("drawing.stroke", arguments("points" to pointsToJson(points)), StrokeVerdict.serializer())
            } ?: return
            message = verdict.message
            hintIndex = verdict.hintStrokeIndex

            if (verdict.isAccepted) {
                written.add(points)
                drawnCount = verdict.drawnCount
                nextStrokeIndex = verdict.nextStrokeIndex
            }

            verdict.finishedDrawing?.let { finish(it) }
        } finally {
            isBusy = false
        }
    }

    suspend fun checkFreehand() {
        isBusy = true

        try {
            val strokes = JsonArray(written.map { pointsToJson(it) })
            val result = state.attempt("Checking the character") {
                state.engine.send("drawing.check", arguments("strokes" to strokes), FreehandResult.serializer())
            } ?: return
            accepted = result.acceptedStrokes
            finish(result.drawing)
        } finally {
            isBusy = false
        }
    }

    suspend fun showHint() {
        val hint = state.attempt("Showing a hint") {
            state.engine.send("drawing.hint", arguments("freehandStrokeCount" to written.size), HintResult.serializer())
        } ?: return
        hintIndex = hint.hintStrokeIndex
    }

    suspend fun startOver() {
        val result = state.attempt("Starting over") { state.engine.send("drawing.restart", arguments(), RestartResult.serializer()) } ?: return
        written.clear()
        accepted = emptyList()
        replays = 0
        drawnCount = 0
        hintIndex = null
        message = ""
        isFinished = false
        nextStrokeIndex = result.nextStrokeIndex
    }

    suspend fun undo() {
        if (drawing.isFreehand) {
            written.removeLastOrNull()
        } else {
            val undo = state.attempt("Undoing the last stroke") {
                state.engine.send("drawing.undo", arguments(), UndoResult.serializer())
            } ?: return
            nextStrokeIndex = undo.nextStrokeIndex
            drawnCount = undo.drawnCount
            while (written.size > drawnCount) written.removeAt(written.lastIndex)
        }
        hintIndex = null
        message = ""
    }

    fun edit(operation: suspend () -> Unit) {
        if (isBusy) return
        isBusy = true
        scope.launch {
            try { operation() } finally { isBusy = false }
        }
    }

    val revealed = isLocked || (isFinished && revealOnFinish)
    val replay = if (revealed && replays > 0) rememberStrokeOrderAnimation(paths, replays, Akarui.appearance.usesAnimations) else null
    val scene = if (replay != null) {
        StrokeScene(
            showsGrid = drawing.showsGrid,
            strokes = replay.mapIndexed { index, share -> ModelStroke(index, colors.ink, progress = share) },
            numbers = drawing.strokes.numberPositions.mapIndexed { index, point -> point to (index + 1).toString() },
            numberColor = colors.accent,
        )
    } else {
        createScene(drawing, drawnCount, written, liveStroke, hintIndex, nextStrokeIndex, revealed, isRight, accepted)
    }
    val canvasSize = Akarui.appearance.canvasSize.dp

    Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Box(
            modifier = Modifier.semantics { contentDescription = "Writing pad" }.pointerInput(drawing, isDisabled) {
                if (isDisabled) {
                    return@pointerInput
                }

                awaitEachGesture {
                    val down = awaitFirstDown()
                    val unit = Drawing.MODEL_BOX / size.width
                    liveStroke.clear()
                    liveStroke.add(toModelPoint(down.position, unit))
                    down.consume()

                    while (true) {
                        val event = awaitPointerEvent()
                        val change = event.changes.firstOrNull { it.id == down.id } ?: break

                        if (!change.pressed) {
                            break
                        }

                        if (change.positionChange() != Offset.Zero) {
                            liveStroke.add(toModelPoint(change.position, unit))
                            change.consume()
                        }
                    }

                    val points = liveStroke.toList()
                    liveStroke.clear()

                    if (points.size < 2) {
                        return@awaitEachGesture
                    }

                    if (drawing.isFreehand) {
                        written.add(points)
                    } else {
                        scope.launch { judgeStroke(points) }
                    }
                }
            },
        ) {
            StrokeCanvas(paths, scene, canvasSize)
        }

        if (message.isNotEmpty() && !isLocked) {
            Text(message, color = colors.muted, fontSize = 14.sp, textAlign = TextAlign.Center)
        } else if (!revealed && drawing.allowsHints && drawing.isTraced) {
            MutedText("Stroke ${drawnCount + 1} of ${drawing.strokesToDraw.size}")
        }

        if (revealed) {
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally)) {
                LinkButton("Stroke order", onClick = { replays++ })
                if (replay != null) LinkButton("Your drawing", onClick = { replays = 0 })
                if (drawing.isPractice) LinkButton("Again", onClick = { edit { startOver() } })
            }
        } else {
            DrawingTools(
                drawing = drawing,
                isBusy = isDisabled,
                hasStrokes = written.isNotEmpty(),
                onUndo = { edit { undo() } },
                onClear = { edit { startOver() } },
                onHint = { edit { showHint() } },
                onCheck = { scope.launch { checkFreehand() } },
            )
        }
    }
}

@Composable
private fun DrawingTools(
    drawing: DrawingState,
    isBusy: Boolean,
    hasStrokes: Boolean,
    onUndo: () -> Unit,
    onClear: () -> Unit,
    onHint: () -> Unit,
    onCheck: () -> Unit,
) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(4.dp, Alignment.CenterHorizontally)) {
        TextButton(onClick = onUndo, enabled = !isBusy && hasStrokes) { Text("Undo") }
        TextButton(onClick = onClear, enabled = !isBusy && hasStrokes) { Text("Clear") }
        if (drawing.allowsHints) TextButton(onClick = onHint, enabled = !isBusy) { Text("Hint") }
    }
    if (drawing.isFreehand) PrimaryButton("Check", onCheck, enabled = !isBusy && hasStrokes)
}

/** Which strokes the pad shows: ghosts to trace, what was written, a hint, and the model once judged. */
@Composable
private fun createScene(
    drawing: DrawingState,
    drawnCount: Int,
    written: List<List<StrokePoint>>,
    liveStroke: List<StrokePoint>,
    hintIndex: Int?,
    nextStrokeIndex: Int?,
    isRevealed: Boolean,
    isRight: Boolean,
    accepted: List<Boolean>,
): StrokeScene {
    val colors = Akarui.colors
    val inkColor = if (isRight) colors.good else colors.ink
    val strokes = mutableListOf<ModelStroke>()
    val ghost = colors.ink.copy(alpha = Drawing.GHOST_OPACITY)

    for ((position, strokeIndex) in drawing.strokesToDraw.withIndex()) {
        val isDrawn = !drawing.isFreehand && position < drawnCount

        when {
            isRevealed -> strokes.add(ModelStroke(strokeIndex, colors.accent.copy(alpha = 0.33f)))
            isDrawn -> Unit
            !drawing.allowsHints -> Unit
            drawing.isTraced && strokeIndex == nextStrokeIndex -> strokes.add(ModelStroke(strokeIndex, colors.accent.copy(alpha = 0.45f)))
            drawing.isTraced -> strokes.add(ModelStroke(strokeIndex, ghost))
        }
    }

    if (!isRevealed && drawing.allowsHints) hintIndex?.let { strokes.add(ModelStroke(it, colors.accent, Drawing.INK_WIDTH)) }

    val ink = written + listOf(liveStroke)
    // Only tracing has a direction to follow. The cross on blank paper reveals no answer.
    val showsDirection = drawing.isTraced && drawing.allowsHints && drawing.showsDirection && !isRevealed && nextStrokeIndex != null

    return StrokeScene(
        showsGrid = drawing.showsGrid,
        strokes = strokes,
        ink = ink,
        inkColor = inkColor,
        lineColors = if (isRevealed) accepted.map { if (it) colors.good else colors.missed } else emptyList(),
        directionOf = if (showsDirection) drawing.strokes.points[nextStrokeIndex] else null,
        directionColor = colors.accent,
    )
}

private fun toModelPoint(position: Offset, unit: Float): StrokePoint =
    StrokePoint((position.x * unit).toDouble(), (position.y * unit).toDouble())

private fun pointsToJson(points: List<StrokePoint>): JsonArray = JsonArray(
    points.map { point ->
        buildJsonObject {
            put("x", JsonPrimitive(point.x))
            put("y", JsonPrimitive(point.y))
        }
    },
)
