package app.akarui.android.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.asComposePath
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.core.graphics.PathParser
import app.akarui.android.protocol.PicturePresentation
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Drawing

private const val OUTLINE_WIDTH = 1.4f

/** A drawing that helps to remember a kanji, with the strokes of the kanji on top of it. */
@Composable
fun KanjiPicture(symbol: String, picture: PicturePresentation, size: Dp, modifier: Modifier = Modifier) {
    val colors = Akarui.colors
    val shapes = remember(picture) { picture.shapes.map { shape -> parsePath(shape.path) to shape.isFilled } }
    val strokes = remember(picture) { picture.strokes.map(::parsePath) }

    Canvas(modifier.size(size).semantics { contentDescription = "$symbol. Picture: ${picture.hint}" }) {
        val unit = this.size.minDimension / Drawing.MODEL_BOX

        scale(unit, unit, pivot = Offset.Zero) {
            for ((path, isFilled) in shapes) {
                if (isFilled) {
                    drawPath(path, colors.accentSoft)
                }

                drawPath(path, colors.accent, style = roundPen(OUTLINE_WIDTH))
            }

            for (stroke in strokes) {
                drawPath(stroke, colors.ink, style = roundPen(Drawing.MODEL_STROKE_WIDTH))
            }
        }
    }
}

private fun parsePath(pathData: String): Path = PathParser.createPathFromPathData(pathData).asComposePath()

private fun roundPen(width: Float) = Stroke(width = width, cap = StrokeCap.Round, join = StrokeJoin.Round)
