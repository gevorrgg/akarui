package app.akarui.android.ui.components

import androidx.compose.material3.adaptive.currentWindowAdaptiveInfoV2
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.layout.onPlaced
import androidx.compose.ui.layout.positionInWindow
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.IntRect
import kotlin.math.roundToInt

/**
 * A fold that separates the screen into two halves: the hinge of a half-opened foldable (book or
 * tabletop posture) or the gap between two physical screens. A flat, seamless foldable has none,
 * so it keeps the ordinary layout.
 */
data class Fold(val bounds: Rect, val isVertical: Boolean)

/** The separating fold of the current window, or null. */
@Composable
fun currentFold(): Fold? {
    val hinge = currentWindowAdaptiveInfoV2().windowPosture.hingeList.firstOrNull { it.isSeparating }
    return hinge?.let { Fold(it.bounds, it.isVertical) }
}

/**
 * Where the two halves go inside a [width] × [height] area whose top left corner is at [origin] in
 * the window, so neither half lies under the fold. Null when the fold does not cross the area or
 * would leave one half with no room.
 */
fun splitAround(fold: Fold, origin: Offset, width: Int, height: Int): Pair<IntRect, IntRect>? {
    val local = fold.bounds.translate(-origin.x, -origin.y)

    return if (fold.isVertical) {
        val start = local.left.roundToInt()
        val end = local.right.roundToInt()

        if (start <= 0 || end >= width) null else IntRect(0, 0, start, height) to IntRect(end, 0, width, height)
    } else {
        val top = local.top.roundToInt()
        val bottom = local.bottom.roundToInt()

        if (top <= 0 || bottom >= height) null else IntRect(0, 0, width, top) to IntRect(0, bottom, width, height)
    }
}

/**
 * Puts [first] before the fold (left, or above) and [second] after it. Until the layout knows where
 * it sits in the window, or if the fold does not cross it, the halves share the space evenly.
 */
@Composable
fun FoldSplit(fold: Fold, modifier: Modifier = Modifier, first: @Composable () -> Unit, second: @Composable () -> Unit) {
    var origin by remember { mutableStateOf<Offset?>(null) }

    Layout(
        contents = listOf(first, second),
        modifier = modifier.onPlaced { origin = it.positionInWindow() },
    ) { (firstMeasurables, secondMeasurables), constraints ->
        val width = constraints.maxWidth
        val height = constraints.maxHeight
        val halves = origin?.let { splitAround(fold, it, width, height) } ?: if (fold.isVertical) {
            IntRect(0, 0, width / 2, height) to IntRect(width / 2, 0, width, height)
        } else {
            IntRect(0, 0, width, height / 2) to IntRect(0, height / 2, width, height)
        }
        val firstPlaceables = firstMeasurables.map { it.measure(Constraints.fixed(halves.first.width, halves.first.height)) }
        val secondPlaceables = secondMeasurables.map { it.measure(Constraints.fixed(halves.second.width, halves.second.height)) }

        layout(width, height) {
            firstPlaceables.forEach { it.place(halves.first.left, halves.first.top) }
            secondPlaceables.forEach { it.place(halves.second.left, halves.second.top) }
        }
    }
}
