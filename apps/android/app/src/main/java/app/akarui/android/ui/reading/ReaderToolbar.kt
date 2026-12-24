package app.akarui.android.ui.reading

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.FormatSize
import androidx.compose.material.icons.outlined.TaskAlt
import androidx.compose.material.icons.outlined.TextDecrease
import androidx.compose.material.icons.outlined.TextIncrease
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.ui.theme.Akarui

/** The reader's top bar: back, the text's title, the text options menu, and Mark as Read. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun ReaderToolbar(
    title: String,
    textSize: Float,
    furiganaMode: FuriganaMode,
    isFinished: Boolean,
    canMarkAsRead: Boolean,
    back: () -> Unit,
    changeTextSize: (Float) -> Unit,
    chooseFurigana: (FuriganaMode) -> Unit,
    toggleFinished: () -> Unit,
) {
    val colors = Akarui.colors

    TopAppBar(
        title = { Text(title, fontFamily = Akarui.appearance.characterFont, maxLines = 1, overflow = TextOverflow.Ellipsis) },
        navigationIcon = {
            IconButton(onClick = back) { Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back to Reading") }
        },
        actions = {
            TextOptionsMenu(textSize, furiganaMode, changeTextSize, chooseFurigana)
            MarkAsReadButton(isFinished, enabled = canMarkAsRead, toggleFinished)
        },
        colors = TopAppBarDefaults.topAppBarColors(
            containerColor = colors.page,
            titleContentColor = colors.ink,
            navigationIconContentColor = colors.ink,
            actionIconContentColor = colors.ink,
        ),
        // The reader already sits below the status bar.
        windowInsets = WindowInsets(0),
    )
}

/** As in a reading app, the look of the text in one menu: its size, and which furigana show. */
@Composable
private fun TextOptionsMenu(textSize: Float, furiganaMode: FuriganaMode, changeTextSize: (Float) -> Unit, chooseFurigana: (FuriganaMode) -> Unit) {
    var isOpen by remember { mutableStateOf(false) }
    val colors = Akarui.colors

    Box {
        IconButton(onClick = { isOpen = true }) { Icon(Icons.Outlined.FormatSize, contentDescription = "Text options") }

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            TextSizeStepper(textSize, changeTextSize)
            HorizontalDivider()
            Text("Furigana", fontSize = 13.sp, color = colors.muted, modifier = Modifier.padding(start = 16.dp, top = 8.dp, bottom = 4.dp))

            for (mode in FuriganaMode.entries) {
                DropdownMenuItem(
                    text = { Text(mode.label) },
                    leadingIcon = { RadioButton(selected = mode == furiganaMode, onClick = null) },
                    onClick = { chooseFurigana(mode) },
                )
            }
        }
    }
}

/** Smaller text, the size, larger text. */
@Composable
private fun TextSizeStepper(textSize: Float, changeTextSize: (Float) -> Unit) {
    Row(Modifier.padding(horizontal = 12.dp), verticalAlignment = Alignment.CenterVertically) {
        IconButton(onClick = { changeTextSize(-ReaderTextSize.STEP) }, enabled = textSize > ReaderTextSize.SMALLEST) {
            Icon(Icons.Outlined.TextDecrease, contentDescription = "Smaller text")
        }

        Text("${textSize.toInt()}", modifier = Modifier.width(40.dp), textAlign = TextAlign.Center, color = Akarui.colors.ink)

        IconButton(onClick = { changeTextSize(ReaderTextSize.STEP) }, enabled = textSize < ReaderTextSize.LARGEST) {
            Icon(Icons.Outlined.TextIncrease, contentDescription = "Larger text")
        }
    }
}

/** A tick that marks the text as read; green once it is, and tapped again it marks it unread. */
@Composable
private fun MarkAsReadButton(isFinished: Boolean, enabled: Boolean, toggleFinished: () -> Unit) {
    IconButton(onClick = toggleFinished, enabled = enabled) {
        if (isFinished) {
            Icon(Icons.Outlined.CheckCircle, contentDescription = "Read. Tap to mark it unread.", tint = Akarui.colors.good)
        } else {
            Icon(Icons.Outlined.TaskAlt, contentDescription = "Mark as read")
        }
    }
}
