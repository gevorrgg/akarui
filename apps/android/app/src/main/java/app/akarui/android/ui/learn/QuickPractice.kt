package app.akarui.android.ui.learn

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
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.Practice
import app.akarui.android.protocol.PracticeLibrary
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** Launch immediately. Only Edit needs the full library of alternatives. */
@Composable
internal fun QuickPractice(state: AppState, pinned: List<Practice>, navigator: Navigator, compact: Boolean) {
    var editing by rememberSaveable { mutableStateOf(false) }
    Row(verticalAlignment = Alignment.CenterVertically) {
        Heading("Quick Practice", Modifier.weight(1f))
        LinkButton("Edit", onClick = { editing = true })
    }
    PracticeGrid(compact) {
        for (practice in pinned) {
            PracticeButton(practice) {
                navigator.startSession(focus = SessionFocus(quickId = practice.id))
            }
        }
    }
    if (editing) {
        // Do not insert a loading message into the scrolling dashboard while opening a sheet.
        var library by remember { mutableStateOf<PracticeLibrary?>(null) }
        LaunchedEffect(state) {
            library = state.attempt("Loading Quick Practice") {
                state.engine.send("quick.list", arguments(), PracticeLibrary.serializer())
            }
            if (library == null) editing = false
        }
        library?.let { PracticeEditorSheet(state, it) { editing = false } }
    }
}

/**
 * Intrinsic height at the final column width lets a long label wrap naturally and gives every
 * shortcut, not just its neighbour, the same height. No second layout pass or saved geometry.
 */
@Composable
private fun PracticeGrid(compact: Boolean, content: @Composable () -> Unit) {
    val columns = if (LocalDensity.current.fontScale >= 1.8f) 1 else 2
    Layout(content = content, modifier = Modifier.fillMaxWidth()) { buttons, constraints ->
        val gap = 8.dp.roundToPx()
        val width = ((constraints.maxWidth - gap * (columns - 1)) / columns).coerceAtLeast(1)
        val minimumHeight = if (compact) 48.dp else 64.dp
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
private fun PracticeButton(practice: Practice, start: () -> Unit) {
    val icon = when (practice.id) {
        "characters" -> Icons.Filled.GridView
        "words" -> Icons.AutoMirrored.Filled.MenuBook
        "handwriting" -> Icons.Filled.Draw
        "listening" -> Icons.Filled.Hearing
        "difficult", "difficult-characters", "difficult-words" -> Icons.Filled.Flag
        "saved-characters", "saved-words" -> Icons.Filled.Bookmark
        else -> Icons.Filled.AutoAwesome
    }
    FilledTonalButton(
        onClick = start,
        enabled = practice.available,
        colors = ButtonDefaults.filledTonalButtonColors(containerColor = Akarui.colors.accentSoft, contentColor = Akarui.colors.ink),
        contentPadding = PaddingValues(horizontal = 10.dp, vertical = 12.dp),
        shape = RoundedCornerShape(Radius.option),
    ) {
        Icon(icon, contentDescription = null, Modifier.size(22.dp), tint = if (practice.available) Akarui.colors.accent else Akarui.colors.muted)
        Spacer(Modifier.width(8.dp))
        Text(practice.name, Modifier.weight(1f))
    }
}
