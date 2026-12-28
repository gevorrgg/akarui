package app.akarui.android.ui.decks

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.sizeIn
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RichTooltip
import androidx.compose.material3.Text
import androidx.compose.material3.TooltipAnchorPosition
import androidx.compose.material3.TooltipBox
import androidx.compose.material3.TooltipDefaults
import androidx.compose.material3.rememberTooltipState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.akarui.android.protocol.OverallCourseProgress
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/** The percentage and the explanation always refer to the built-in course, not a search result. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun CourseProgressButton(progress: OverallCourseProgress, available: Dp) {
    val tooltip = rememberTooltipState(isPersistent = true)
    val scope = rememberCoroutineScope()
    val compact = available < 104.dp
    val title = "Overall course progress"
    TooltipBox(
        positionProvider = TooltipDefaults.rememberTooltipPositionProvider(TooltipAnchorPosition.Below),
        state = tooltip,
        focusable = true,
        tooltip = {
            RichTooltip(title = { Text(title) }) {
                Text("${progress.label} · ${progress.detail}")
            }
        },
    ) {
        Row(
            Modifier
                .sizeIn(minWidth = 48.dp, minHeight = 48.dp)
                .clip(CircleShape)
                .clickable(role = Role.Button) { scope.launch { tooltip.show() } }
                .clearAndSetSemantics {
                    contentDescription = title
                    stateDescription = "${progress.label}, ${progress.detail}"
                }
                .padding(horizontal = if (compact) 4.dp else 8.dp),
            horizontalArrangement = Arrangement.spacedBy(if (compact) 5.dp else 7.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            CourseRing(progress.percent, compact)
            Text(
                progress.label,
                color = Akarui.colors.ink,
                style = if (compact) MaterialTheme.typography.labelMedium else MaterialTheme.typography.labelLarge,
                maxLines = 1,
            )
        }
    }
}

/** Draw from twelve o'clock without a minimum gap or a moving indeterminate segment. */
@Composable
private fun CourseRing(percent: Double, compact: Boolean) {
    val colors = Akarui.colors
    Canvas(Modifier.size(if (compact) 18.dp else 21.dp)) {
        val stroke = Stroke(width = 2.5.dp.toPx(), cap = StrokeCap.Round)
        val inset = stroke.width / 2
        val diameter = size.minDimension - stroke.width
        drawCircle(colors.muted.copy(alpha = 0.28f), radius = diameter / 2, style = stroke)
        if (percent > 0) {
            drawArc(
                color = colors.accent,
                startAngle = -90f,
                sweepAngle = 360f * (percent / 100).toFloat().coerceIn(0f, 1f),
                useCenter = false,
                topLeft = Offset(inset, inset),
                size = Size(diameter, diameter),
                style = stroke,
            )
        }
    }
}
