package app.akarui.android.ui.components

import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.sizeIn
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.CompositingStrategy
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.layout.onPlaced
import androidx.compose.ui.layout.positionInParent
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.theme.Akarui
import kotlin.math.roundToInt

private val OverflowFade = 8.dp

/** A short list of mutually exclusive filters. Only the strip scrolls, never the page width. */
@Composable
internal fun LibraryPicker(
    choices: List<Choice>,
    selected: String,
    label: String,
    choose: (String) -> Unit,
    modifier: Modifier = Modifier,
) {
    FilterCapsules(choices.map { it.valueText to it.label }, selected, label, choose, modifier)
}

/**
 * Keep every choice in the semantics tree, even when large text needs a horizontal viewport.
 * Reposition only on selection or remeasurement, not as the reader browses neighbouring chips.
 * Using local coordinates avoids scrolling any ancestor (e.g. the entire Reading page).
 */
@Composable
internal fun <Value> FilterCapsules(
    options: List<Pair<Value, String>>,
    selected: Value,
    label: String,
    choose: (Value) -> Unit,
    modifier: Modifier = Modifier,
) {
    val scroll = rememberScrollState()
    val rtl = LocalLayoutDirection.current == LayoutDirection.Rtl
    var active by remember(selected, options) { mutableStateOf<IntRange?>(null) }
    val viewport = scroll.viewportSize
    val edge = with(LocalDensity.current) { OverflowFade.roundToPx() }
    LaunchedEffect(active, viewport, rtl, scroll.maxValue, edge) {
        val chip = active ?: return@LaunchedEffect
        if (viewport == 0 || scroll.maxValue == Int.MAX_VALUE) return@LaunchedEffect
        val width = chip.last - chip.first
        val start = if (rtl) scroll.maxValue + viewport - chip.last else chip.first
        val offset = revealFilter(scroll.value, viewport, start, width, edge).coerceIn(0, scroll.maxValue)
        if (offset != scroll.value) scroll.scrollTo(offset)
    }

    Box(modifier.testTag("$label control").fadeOverflow(scroll).horizontalScroll(scroll)) {
        Row(
            Modifier.selectableGroup(),
            horizontalArrangement = Arrangement.spacedBy(6.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            for ((value, name) in options) {
                val chosen = value == selected
                val bounds = if (!chosen) Modifier else Modifier.onPlaced { coordinates ->
                    val left = coordinates.positionInParent().x.roundToInt()
                    active = left..(left + coordinates.size.width)
                }
                Box(
                    bounds.testTag("$label: $value").clip(CircleShape)
                        .selectable(chosen, role = Role.RadioButton) { if (!chosen) choose(value) }
                        .sizeIn(minWidth = 48.dp, minHeight = 48.dp),
                    contentAlignment = Alignment.Center,
                ) {
                    CapsuleFace(chosen) { labelColor ->
                        Text(
                            name, Modifier.padding(horizontal = 10.dp), maxLines = 1,
                            fontSize = 14.sp, lineHeight = 20.sp, fontWeight = FontWeight.Medium, letterSpacing = 0.sp,
                            color = labelColor,
                        )
                    }
                }
            }
        }
    }
}

/** Smallest scroll that reveals the selected label; long labels start at their leading edge. */
internal fun revealFilter(offset: Int, viewport: Int, start: Int, width: Int, edge: Int = 0): Int {
    val margin = minOf(edge, (viewport - width).coerceAtLeast(0) / 2)
    return when {
        start - margin < offset || width > viewport -> start - margin
        start + width + margin > offset + viewport -> start + width + margin - viewport
        else -> offset
    }
}

/** Soften a partially visible neighbouring choice, never the ends of a fully visible strip. */
private fun Modifier.fadeOverflow(scroll: ScrollState): Modifier {
    if (scroll.maxValue == 0 || scroll.maxValue == Int.MAX_VALUE) return this
    return graphicsLayer { compositingStrategy = CompositingStrategy.Offscreen }.drawWithContent {
        drawContent()
        val rtl = layoutDirection == LayoutDirection.Rtl
        val fade = OverflowFade.toPx()
        val clippedLeft = if (rtl) scroll.canScrollForward else scroll.canScrollBackward
        val clippedRight = if (rtl) scroll.canScrollBackward else scroll.canScrollForward
        if (clippedLeft) {
            drawRect(Brush.horizontalGradient(listOf(Color.Transparent, Color.Black), endX = fade), blendMode = BlendMode.DstIn)
        }
        if (clippedRight) {
            drawRect(Brush.horizontalGradient(listOf(Color.Black, Color.Transparent), startX = size.width - fade), blendMode = BlendMode.DstIn)
        }
    }
}

/** Text and the adjacent Saved action share the same face, inside independent 48 dp targets. */
@Composable
internal fun CapsuleFace(active: Boolean, square: Boolean = false, content: @Composable (Color) -> Unit) {
    val colors = Akarui.colors
    val blue = if (colors.isDark) Color(0xFF76C5FF) else Color(0xFF0065C9)
    val sky = if (colors.isDark) Color(0xFF173855) else Color(0xFFE2F1FF)
    val height = with(LocalDensity.current) { maxOf(36.dp, 20.sp.toDp() + 14.dp) }
    val fill = if (active) sky else colors.surface
    val background = if (Akarui.appearance.usesAnimations) {
        animateColorAsState(fill, tween(140), label = "Filter selection").value
    } else fill
    Box(
        (if (square) Modifier.size(height) else Modifier.heightIn(min = height))
            .background(background, CircleShape),
        contentAlignment = Alignment.Center,
    ) { content(if (active) blue else colors.muted) }
}
