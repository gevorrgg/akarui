package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.heightIn
import androidx.compose.ui.platform.testTag
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.layout.SubcomposeLayout
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.akarui.android.protocol.Choice

/**
 * Measure the natural track before choosing between segments and a dropdown. The trailing
 * action is as tall as the visible control, with an independent 48 dp minimum touch target.
 */
@Composable
internal fun LibraryPicker(
    choices: List<Choice>,
    selected: String,
    label: String,
    choose: (String) -> Unit,
    modifier: Modifier = Modifier,
    enabled: Boolean = true,
    compact: Boolean = false,
    trailing: (@Composable (height: Dp, usesMenu: Boolean) -> Unit)? = null,
) {
    SubcomposeLayout(modifier.heightIn(min = 48.dp)) { constraints ->
        val track = if (compact) null else subcompose("segments") {
            SegmentedTrack(choices, selected, choose, Modifier.testTag("$label control").alpha(if (enabled) 1f else 0.5f), enabled)
        }.single().measure(Constraints())
        val actionWidth = if (trailing == null) 0 else maxOf(48.dp.roundToPx(), track?.height ?: 0)
        val available = (constraints.maxWidth - actionWidth).coerceAtLeast(0)
        val control = if (track != null && track.width <= available) track else {
            subcompose("menu") {
                Box(Modifier.testTag("$label control")) { ChoiceMenu(choices, selected, label, choose, isEnabled = enabled) }
            }
                .single().measure(Constraints(maxWidth = available))
        }
        val action = trailing?.let { content ->
            subcompose("action") { content(control.height.toDp(), control !== track) }
                .single().measure(Constraints(maxWidth = (constraints.maxWidth - control.width).coerceAtLeast(0)))
        }
        val height = maxOf(control.height, action?.height ?: 0).coerceIn(constraints.minHeight, constraints.maxHeight)
        val width = (control.width + (action?.width ?: 0)).coerceIn(constraints.minWidth, constraints.maxWidth)
        layout(width, height) {
            control.placeRelative(0, (height - control.height) / 2)
            action?.placeRelative(control.width, (height - action.height) / 2)
        }
    }
}
