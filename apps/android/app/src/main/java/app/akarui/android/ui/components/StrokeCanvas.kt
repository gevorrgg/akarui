package app.akarui.android.ui.components

import android.graphics.PathMeasure
import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.runtime.snapshots.SnapshotStateList
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.asComposePath
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.nativeCanvas
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.core.graphics.PathParser
import app.akarui.android.protocol.StrokePoint
import app.akarui.android.ui.theme.Drawing
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.sin

/** One stroke of the reference drawing, as far as it is drawn (0 to 1). */
@Immutable
data class ModelStroke(val index: Int, val color: Color, val width: Float = Drawing.MODEL_STROKE_WIDTH, val progress: Float = 1f)

/** Everything a stroke canvas shows, in the 109-unit box of KanjiVG. */
@Immutable
data class StrokeScene(
    val showsGrid: Boolean = true,
    val strokes: List<ModelStroke> = emptyList(),
    val ink: List<List<StrokePoint>> = emptyList(),
    val inkColor: Color = Color.Unspecified,
    val lineColors: List<Color> = emptyList(),
    val numbers: List<Pair<StrokePoint, String>> = emptyList(),
    val numberColor: Color = Color.Unspecified,
    val directionOf: List<StrokePoint>? = null,
    val directionColor: Color = Color.Unspecified,
)

/** Parses KanjiVG path data once per character. */
class StrokePaths(pathData: List<String>) {
    val paths: List<android.graphics.Path> = pathData.map { PathParser.createPathFromPathData(it) }

    val lengths: List<Float> = paths.map { PathMeasure(it, false).length }

    /** The first part of a stroke, for drawing it as it is being written. */
    fun partOf(index: Int, progress: Float): Path {
        if (progress >= 1f) {
            return paths[index].asComposePath()
        }

        val measure = PathMeasure(paths[index], false)
        val part = android.graphics.Path()
        measure.getSegment(0f, measure.length * progress, part, true)

        return part.asComposePath()
    }
}

@Composable
fun rememberStrokePaths(pathData: List<String>): StrokePaths = remember(pathData) { StrokePaths(pathData) }

/**
 * A square of writing paper with strokes on it, drawn from real stroke data. The rounded surface
 * is its frame; inside there is only the faint cross of writing paper.
 */
@Composable
fun StrokeCanvas(paths: StrokePaths, scene: StrokeScene, size: Dp, modifier: Modifier = Modifier) {
    val colors = Akarui.colors
    val shape = RoundedCornerShape(Radius.option)

    Canvas(
        modifier = modifier
            .width(size)
            .aspectRatio(1f)
            .clip(shape)
            .background(colors.surface, shape)
            .border(1.dp, colors.ghost, shape),
    ) {
        val unit = this.size.minDimension / Drawing.MODEL_BOX

        scale(unit, unit, pivot = Offset.Zero) {
            if (scene.showsGrid) {
                drawPaperCross(colors.ghost)
            }

            for (stroke in scene.strokes) {
                drawPath(
                    path = paths.partOf(stroke.index, stroke.progress),
                    color = stroke.color,
                    style = Stroke(width = stroke.width, cap = StrokeCap.Round, join = StrokeJoin.Round),
                )
            }

            for ((index, line) in scene.ink.withIndex()) {
                drawInk(line, scene.lineColors.getOrNull(index) ?: scene.inkColor)
            }

            scene.directionOf?.let { drawDirection(it, scene.directionColor) }
        }

        for ((position, label) in scene.numbers) {
            drawNumber(position, label, unit, scene.numberColor)
        }
    }
}

private fun DrawScope.drawPaperCross(color: Color) {
    val dashes = PathEffect.dashPathEffect(floatArrayOf(4f, 4f))
    drawLine(color, Offset(54.5f, 4f), Offset(54.5f, 105f), strokeWidth = 0.5f, pathEffect = dashes)
    drawLine(color, Offset(4f, 54.5f), Offset(105f, 54.5f), strokeWidth = 0.5f, pathEffect = dashes)
}

fun DrawScope.drawInk(points: List<StrokePoint>, color: Color) {
    if (points.size < 2) {
        return
    }

    val path = Path()
    path.moveTo(points[0].x.toFloat(), points[0].y.toFloat())

    // Soften jitter between samples only in the renderer. The judge gets the original points.
    for (index in 1 until points.lastIndex) {
        val point = points[index]
        val next = points[index + 1]
        path.quadraticTo(
            point.x.toFloat(), point.y.toFloat(),
            ((point.x + next.x) / 2).toFloat(), ((point.y + next.y) / 2).toFloat(),
        )
    }
    path.lineTo(points.last().x.toFloat(), points.last().y.toFloat())

    drawPath(path, color, style = Stroke(width = Drawing.INK_WIDTH, cap = StrokeCap.Round, join = StrokeJoin.Round))
}

/** A dot where the next stroke starts and a small arrow the way it goes. */
private fun DrawScope.drawDirection(points: List<StrokePoint>, color: Color) {
    val start = points.first()
    val aheadIndex = minOf(points.lastIndex, (points.size + 2) / 3)
    val ahead = points[aheadIndex]
    val angle = atan2(ahead.y - start.y, ahead.x - start.x)
    val startOffset = Offset(start.x.toFloat(), start.y.toFloat())

    drawCircle(color, radius = 3.2f, center = startOffset)

    val tip = Offset((start.x + cos(angle) * 12).toFloat(), (start.y + sin(angle) * 12).toFloat())
    val wingAngle = 0.5
    val leftWing = Offset((tip.x - cos(angle - wingAngle) * 4).toFloat(), (tip.y - sin(angle - wingAngle) * 4).toFloat())
    val rightWing = Offset((tip.x - cos(angle + wingAngle) * 4).toFloat(), (tip.y - sin(angle + wingAngle) * 4).toFloat())

    drawLine(color, startOffset, tip, strokeWidth = 1.4f, cap = StrokeCap.Round)
    drawLine(color, tip, leftWing, strokeWidth = 1.4f, cap = StrokeCap.Round)
    drawLine(color, tip, rightWing, strokeWidth = 1.4f, cap = StrokeCap.Round)
}

private fun DrawScope.drawNumber(position: StrokePoint, label: String, unit: Float, color: Color) {
    val paint = android.graphics.Paint().apply {
        isAntiAlias = true
        textSize = 7f * unit
        this.color = android.graphics.Color.argb(
            (color.alpha * 255).toInt(),
            (color.red * 255).toInt(),
            (color.green * 255).toInt(),
            (color.blue * 255).toInt(),
        )
    }

    drawContext.canvas.nativeCanvas.drawText(label, position.x.toFloat() * unit, position.y.toFloat() * unit, paint)
}

/**
 * Plays the strokes one after another at a calm, even speed, restarting whenever [playKey]
 * changes. Returns how far each stroke is drawn. Without animations, all are drawn at once.
 */
@Composable
fun rememberStrokeOrderAnimation(paths: StrokePaths, playKey: Any, animates: Boolean): SnapshotStateList<Float> {
    val progress = remember(paths) { mutableStateListOf<Float>().apply { repeat(paths.paths.size) { add(1f) } } }

    LaunchedEffect(paths, playKey, animates) {
        if (!animates) {
            progress.indices.forEach { progress[it] = 1f }
            return@LaunchedEffect
        }

        progress.indices.forEach { progress[it] = 0f }

        for (index in progress.indices) {
            val duration = (paths.lengths[index] * Drawing.STROKE_MILLISECONDS_PER_UNIT).toInt().coerceAtLeast(120)
            val animation = Animatable(0f)
            animation.animateTo(1f, tween(duration, easing = LinearEasing)) { progress[index] = value }
        }
    }

    return progress
}
