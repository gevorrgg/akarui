package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Bookmark
import androidx.compose.material.icons.filled.Flag
import androidx.compose.material.icons.outlined.BookmarkBorder
import androidx.compose.material.icons.outlined.Flag
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.Dp
import app.akarui.android.AppState
import app.akarui.android.MarkField
import app.akarui.android.protocol.MarkState
import app.akarui.android.ui.theme.Akarui

/** Use a target name only in a visible list or after grading. Neither the session toolbar nor
 * its accessibility tree should give away an answer, including the word behind an audio prompt. */
@Composable
internal fun MarkButtons(state: AppState, mark: MarkState, visibleName: String? = null, gap: Dp = 0.dp) {
    val colors = Akarui.colors
    val current = state.marks.current(mark)
    key(mark.id) {
        Row(horizontalArrangement = Arrangement.spacedBy(gap)) {
            MarkButton(
                label = "Mark as difficult",
                visibleName = visibleName,
                checked = current.difficult,
                icon = if (current.difficult) Icons.Filled.Flag else Icons.Outlined.Flag,
                activeColor = if (colors.isDark) Color(0xFFFFA447) else Color(0xFFBF5000),
            ) { state.marks.toggle(mark, MarkField.Difficult) }
            MarkButton(
                label = "Save",
                visibleName = visibleName,
                checked = current.saved,
                icon = if (current.saved) Icons.Filled.Bookmark else Icons.Outlined.BookmarkBorder,
                activeColor = if (colors.isDark) Color(0xFF88B9FF) else Color(0xFF155EBC),
            ) { state.marks.toggle(mark, MarkField.Saved) }
        }
    }
}

/** Material exposes the checked state separately from the name to TalkBack. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun MarkButton(
    label: String,
    visibleName: String?,
    checked: Boolean,
    icon: ImageVector,
    activeColor: Color,
    toggle: () -> Unit,
) {
    TooltipBox(
        positionProvider = TooltipDefaults.rememberTooltipPositionProvider(TooltipAnchorPosition.Above),
        tooltip = { PlainTooltip { Text(label) } },
        state = rememberTooltipState(),
    ) {
        IconToggleButton(checked = checked, onCheckedChange = { toggle() }, modifier = Modifier.size(48.dp)) {
            Icon(
                icon,
                contentDescription = if (visibleName == null) label else "$label: $visibleName",
                tint = if (checked) activeColor else Akarui.colors.muted,
            )
        }
    }
}
