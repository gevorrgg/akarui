package app.akarui.android.ui.components

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.outlined.ArrowDropDown
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.CompositingStrategy
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.theme.Akarui

/**
 * A page shown over Learn on a phone (Reading, Exercises), which closes back to it: its title line
 * shows a way back. Null elsewhere.
 */
val LocalCloseToLearn = compositionLocalOf<(() -> Unit)?> { null }

/** The back arrow of a page shown over Learn; nothing elsewhere. */
@Composable
fun BackToLearnButton() {
    val close = LocalCloseToLearn.current ?: return
    IconButton(onClick = close) {
        Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back to Learn", tint = Akarui.colors.ink)
    }
}

/** Scrolling a page puts the keyboard away, and with it an open search, as a tap elsewhere does. */
@Composable
fun rememberClearsFocusOnScroll(): NestedScrollConnection {
    val focusManager = LocalFocusManager.current
    return remember(focusManager) {
        object : NestedScrollConnection {
            override fun onPreScroll(available: Offset, source: NestedScrollSource): Offset {
                if (source == NestedScrollSource.UserInput && available.y != 0f) focusManager.clearFocus()
                return Offset.Zero
            }
        }
    }
}

/**
 * One of the choices of a page as a small chip with a menu: its name is the choice made. On a phone
 * three of them take one short line where rows of segments took the room of the cards.
 */
@Composable
fun ChoiceMenu(choices: List<Choice>, chosenValue: String, label: String, choose: (String) -> Unit, isEnabled: Boolean = true) {
    val colors = Akarui.colors
    var isOpen by remember { mutableStateOf(false) }
    val chosenLabel = choices.firstOrNull { it.valueText == chosenValue }?.label ?: chosenValue

    Box {
        Row(
            Modifier
                .heightIn(min = 34.dp)
                .clip(CircleShape)
                .background(if (isEnabled) colors.accentSoft else colors.ghost, CircleShape)
                .clickable(enabled = isEnabled) { isOpen = true }
                .padding(start = 14.dp, end = 8.dp)
                .semantics {
                    role = Role.DropdownList
                    contentDescription = label
                    stateDescription = chosenLabel
                },
            verticalAlignment = Alignment.CenterVertically,
        ) {
            // Measure the arrow first. The status label can wrap at accessibility font sizes.
            Text(chosenLabel, Modifier.weight(1f, fill = false), color = if (isEnabled) colors.accent else colors.muted,
                fontSize = 14.sp, fontWeight = FontWeight.SemiBold)
            Icon(Icons.Outlined.ArrowDropDown, contentDescription = null, tint = colors.muted, modifier = Modifier.size(20.dp))
        }

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            for (choice in choices) {
                val isChosen = choice.valueText == chosenValue
                DropdownMenuItem(
                    text = { Text(choice.label, fontWeight = if (isChosen) FontWeight.SemiBold else FontWeight.Normal) },
                    leadingIcon = {
                        Box(Modifier.size(20.dp)) {
                            if (isChosen) Icon(Icons.Outlined.Check, contentDescription = "Chosen", tint = colors.accent)
                        }
                    },
                    onClick = {
                        isOpen = false
                        if (!isChosen) choose(choice.valueText)
                    },
                )
            }
        }
    }
}

/**
 * The top of a scrolling list fades out under the controls above it, as on the Mac and iPhone,
 * instead of being cut off at a hard edge.
 */
fun Modifier.fadingTopEdge(height: Dp = 18.dp): Modifier = this
    .graphicsLayer { compositingStrategy = CompositingStrategy.Offscreen }
    .drawWithContent {
        drawContent()
        val fade = height.toPx()
        drawRect(
            brush = Brush.verticalGradient(0f to Color.Transparent, 1f to Color.Black, startY = 0f, endY = fade),
            size = androidx.compose.ui.geometry.Size(size.width, fade),
            blendMode = BlendMode.DstIn,
        )
    }
