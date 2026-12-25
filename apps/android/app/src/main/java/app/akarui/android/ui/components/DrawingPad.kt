package app.akarui.android.ui.components

import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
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
 */
@Composable
fun DrawingPad(
    state: AppState,
    drawing: DrawingState,
    isLocked: Boolean = false,
    isRight: Boolean = false,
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
    val freehandStrokes = remember(drawing) { mutableStateListOf<List<StrokePoint>>() }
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
            val strokes = JsonArray(freehandStrokes.map { pointsToJson(it) })
            val result = state.attempt("Checking the character") {
                state.engine.send("drawing.check", arguments("strokes" to strokes), FreehandResult.serializer())
            } ?: return
            finish(result.drawing)
        } finally {
            isBusy = false
        }
    }

    suspend fun showHint() {
        val hint = state.attempt("Showing a hint") {
            state.engine.send("drawing.hint", arguments("freehandStrokeCount" to freehandStrokes.size), HintResult.serializer())
        } ?: return
        hintIndex = hint.hintStrokeIndex
    }

    suspend fun startOver() {
        val result = state.attempt("Starting over") { state.engine.send("drawing.restart", arguments(), RestartResult.serializer()) } ?: return
        freehandStrokes.clear()
        drawnCount = 0
        hintIndex = null
        message = ""
        isFinished = false
        nextStrokeIndex = result.nextStrokeIndex
    }

    val scene = createScene(drawing, drawnCount, freehandStrokes, liveStroke, hintIndex, nextStrokeIndex, isRevealed = isLocked || isFinished, isRight = isRight)
    val canvasSize = Akarui.appearance.canvasSize.dp

    Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Box(
            modifier = Modifier.pointerInput(drawing, isDisabled) {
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
                        freehandStrokes.add(points)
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
        }

        if (!isLocked) {
            DrawingTools(
                drawing = drawing,
                isFinished = isFinished,
                hasStrokes = freehandStrokes.isNotEmpty(),
                onUndo = { freehandStrokes.removeLastOrNull() },
                onClear = { freehandStrokes.clear() },
                onHint = { scope.launch { showHint() } },
                onCheck = { scope.launch { checkFreehand() } },
                onStartOver = { scope.launch { startOver() } },
            )
        }
    }
}

@Composable
private fun DrawingTools(
    drawing: DrawingState,
    isFinished: Boolean,
    hasStrokes: Boolean,
    onUndo: () -> Unit,
    onClear: () -> Unit,
    onHint: () -> Unit,
    onCheck: () -> Unit,
    onStartOver: () -> Unit,
) {
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
        val isWritingFreely = drawing.isFreehand && !isFinished
        val canStartOver = drawing.isPractice || (drawing.isFreehand && isFinished)

        if (isWritingFreely) {
            LinkButton("Undo", onUndo)
            LinkButton("Clear", onClear)
        }

        if (!isFinished) {
            LinkButton("Hint", onHint)
        }

        if (canStartOver) {
            LinkButton("Again", onStartOver)
        }

        if (isWritingFreely) {
            PrimaryButton("Check", onCheck, enabled = hasStrokes)
        }
    }
}

/** Which strokes the pad shows: ghosts to trace, what was written, a hint, and the model once judged. */
@Composable
private fun createScene(
    drawing: DrawingState,
    drawnCount: Int,
    freehandStrokes: List<List<StrokePoint>>,
    liveStroke: List<StrokePoint>,
    hintIndex: Int?,
    nextStrokeIndex: Int?,
    isRevealed: Boolean,
    isRight: Boolean,
): StrokeScene {
    val colors = Akarui.colors
    val inkColor = if (isRight) colors.good else colors.ink
    val strokes = mutableListOf<ModelStroke>()
    val ghost = colors.ink.copy(alpha = Drawing.GHOST_OPACITY)

    for ((position, strokeIndex) in drawing.strokesToDraw.withIndex()) {
        val isDrawn = !drawing.isFreehand && position < drawnCount

        when {
            isDrawn -> strokes.add(ModelStroke(strokeIndex, inkColor, Drawing.INK_WIDTH))
            isRevealed -> strokes.add(ModelStroke(strokeIndex, colors.ink.copy(alpha = 0.55f)))
            drawing.isTraced -> strokes.add(ModelStroke(strokeIndex, ghost))
        }
    }

    hintIndex?.let { strokes.add(ModelStroke(it, colors.accent, Drawing.INK_WIDTH)) }

    val ink = if (drawing.isFreehand) freehandStrokes + listOf(liveStroke) else listOf(liveStroke)
    val showsDirection = drawing.showsDirection && !isRevealed && nextStrokeIndex != null

    return StrokeScene(
        showsGrid = drawing.showsGrid,
        strokes = strokes,
        ink = ink,
        inkColor = inkColor,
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
