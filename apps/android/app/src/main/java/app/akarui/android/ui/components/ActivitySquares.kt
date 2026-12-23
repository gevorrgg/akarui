package app.akarui.android.ui.components

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.akarui.android.protocol.ActivitySquares
import app.akarui.android.ui.theme.Akarui

/** The last months as small squares, one per day, darker for more answers; and the streak under it. */
@Composable
fun ActivitySquaresView(activity: ActivitySquares, modifier: Modifier = Modifier) {
    val shades = Akarui.colors.activityShades
    val square = 11.dp
    val gap = 3.dp
    val weekCount = activity.weeks.size

    Column(modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        Canvas(
            modifier = Modifier
                .width((square + gap) * weekCount)
                .height((square + gap) * 7)
                .semantics { contentDescription = activity.streakText },
        ) {
            val side = square.toPx()
            val step = (square + gap).toPx()

            activity.weeks.forEachIndexed { weekIndex, week ->
                week.forEachIndexed { dayIndex, day ->
                    val shade = shades[day.shade.coerceIn(0, shades.lastIndex)]
                    drawRoundRect(
                        color = shade,
                        topLeft = Offset(weekIndex * step, dayIndex * step),
                        size = Size(side, side),
                        cornerRadius = CornerRadius(side * 0.25f),
                    )
                }
            }
        }

        MutedText(activity.streakText)
    }
}
