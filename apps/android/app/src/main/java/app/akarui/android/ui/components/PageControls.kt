package app.akarui.android.ui.components

import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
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
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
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
