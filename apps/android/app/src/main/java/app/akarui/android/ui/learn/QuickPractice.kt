package app.akarui.android.ui.learn

import androidx.compose.animation.Crossfade
import androidx.compose.animation.core.tween
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.MenuBook
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.Practice
import app.akarui.android.protocol.PracticeLibrary
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** Learn and its editor consume the same engine response; opening the sheet never waits for QuickJS. */
@Composable
internal fun QuickPractice(state: AppState, library: PracticeLibrary, navigator: Navigator, compact: Boolean) {
    var shown by remember(library) { mutableStateOf(library) }
    var editing by rememberSaveable { mutableStateOf(false) }
    Row(verticalAlignment = Alignment.CenterVertically) {
        Heading("Quick Practice", Modifier.weight(1f))
        LinkButton("Edit", onClick = { editing = true })
    }
    PracticeGrid(compact) {
        for (practice in shown.pinned) {
            PracticeButton(practice) {
                navigator.startSession(focus = SessionFocus(quickId = practice.id))
            }
        }
    }
    if (editing) PracticeEditorSheet(state, shown, onSaved = { shown = it }) { editing = false }
}

/**
 * Intrinsic height at the final column width lets a long label wrap naturally and gives every
 * shortcut, not just its neighbour, the same height. No second layout pass or saved geometry.
 */
@Composable
internal fun PracticeGrid(compact: Boolean, modifier: Modifier = Modifier, editing: Boolean = false, content: @Composable () -> Unit) {
    val columns = if (LocalDensity.current.fontScale >= 1.8f) 1 else 2
    Layout(content = content, modifier = modifier.fillMaxWidth()) { buttons, constraints ->
        val gap = 8.dp.roundToPx()
        val width = ((constraints.maxWidth - gap * (columns - 1)) / columns).coerceAtLeast(1)
        val minimumHeight = when {
            editing -> 72.dp
            compact -> 48.dp
            else -> 64.dp
        }
        val height = maxOf(minimumHeight.roundToPx(), buttons.maxOfOrNull { it.minIntrinsicHeight(width) } ?: 0)
        val rows = (buttons.size + columns - 1) / columns
        val measured = buttons.map { it.measure(Constraints.fixed(width, height)) }
        layout(constraints.maxWidth, rows * height + (rows - 1).coerceAtLeast(0) * gap) {
            measured.forEachIndexed { index, button ->
                button.placeRelative(index % columns * (width + gap), index / columns * (height + gap))
            }
        }
    }
}

@Composable
internal fun PracticeButton(
    practice: Practice,
    modifier: Modifier = Modifier,
    editing: Boolean = false,
    enabled: Boolean = practice.available,
    highlighted: Boolean = false,
    start: () -> Unit,
) {
    val interactions = remember { MutableInteractionSource() }
    val focused by interactions.collectIsFocusedAsState()
    FilledTonalButton(
        onClick = start,
        modifier = if (editing && !practice.available) modifier.semantics {
            contentDescription = practice.name + ", currently unavailable"
        } else modifier,
        enabled = enabled,
        interactionSource = interactions,
        colors = ButtonDefaults.filledTonalButtonColors(containerColor = Akarui.colors.accentSoft, contentColor = Akarui.colors.ink),
        contentPadding = PaddingValues(horizontal = 10.dp, vertical = 12.dp),
        shape = RoundedCornerShape(Radius.option),
        // Material draws this stroke and the background with the very same outline.
        border = if (highlighted || focused) BorderStroke(2.dp, Akarui.colors.accent) else null,
    ) {
        if (editing && Akarui.appearance.usesAnimations) {
            Crossfade(practice, animationSpec = tween(150), label = "replacement") { choice ->
                PracticeLabel(choice, editing = true)
            }
        } else PracticeLabel(practice, editing)
    }
}

@Composable
private fun PracticeLabel(practice: Practice, editing: Boolean) {
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Icon(practiceIcon(practice.id), contentDescription = null, Modifier.size(22.dp),
            tint = if (practice.available) Akarui.colors.accent else Akarui.colors.muted)
        Spacer(Modifier.width(8.dp))
        Text(practice.name, Modifier.weight(1f))
        if (editing) Icon(Icons.Filled.ExpandMore, null, Modifier.size(16.dp), tint = Akarui.colors.muted)
    }
}

private fun practiceIcon(id: String) = when (id) {
    "characters" -> Icons.Filled.GridView
    "words" -> Icons.AutoMirrored.Filled.MenuBook
    "handwriting" -> Icons.Filled.Draw
    "listening" -> Icons.Filled.Hearing
    "difficult", "difficult-characters", "difficult-words" -> Icons.Filled.Flag
    "saved-characters", "saved-words" -> Icons.Filled.Bookmark
    else -> Icons.Filled.AutoAwesome
}
