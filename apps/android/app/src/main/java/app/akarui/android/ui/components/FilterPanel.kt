package app.akarui.android.ui.components

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.snap
import androidx.compose.animation.core.tween
import androidx.compose.foundation.gestures.ScrollableState
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.Saver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import app.akarui.android.ui.theme.Akarui
import kotlin.math.roundToInt

/** Follow actual vertical list movement without consuming drag distance from the list or navigation. */
internal class FilterPanelState(private val threshold: Float, initiallyVisible: Boolean = true) : NestedScrollConnection {
    var visible by mutableStateOf(initiallyVisible)
        private set
    private var travelled = 0f

    fun show() {
        travelled = 0f
        visible = true
    }

    override fun onPostScroll(consumed: Offset, available: Offset, source: NestedScrollSource): Offset {
        if (available.y > 0f) show()
        if (source != NestedScrollSource.UserInput || consumed.y == 0f) return Offset.Zero
        if (consumed.y > 0f) {
            show()
        } else if (visible) {
            travelled -= consumed.y
            if (travelled >= threshold) visible = false
        }
        return Offset.Zero
    }
}

private val LocalPanel = compositionLocalOf<FilterPanelState?> { null }

/** Returning to the start by keyboard, accessibility or a smaller result set also restores filters. */
@Composable
internal fun RevealFiltersAtTop(scroll: ScrollableState) {
    val panel = LocalPanel.current ?: return
    LaunchedEffect(panel, scroll) {
        snapshotFlow { scroll.canScrollBackward }.collect { if (!it) panel.show() }
    }
}

@Composable
internal fun rememberFilterPanel(selection: Any): FilterPanelState {
    val threshold = with(LocalDensity.current) { 12.dp.toPx() }
    val saver = Saver<FilterPanelState, Boolean>(
        save = { it.visible },
        restore = { FilterPanelState(threshold, initiallyVisible = it) },
    )
    return rememberSaveable(selection, threshold, saver = saver) { FilterPanelState(threshold) }
}

/**
 * Keep controls composed and move only their clipped viewport. A pinned LazyColumn header
 * retains its slot: resizing an off-screen slot would also move the first visible text.
 */
@Composable
internal fun Modifier.collapsingFilters(visible: Boolean, pinned: Boolean = false): Modifier {
    val fraction by animateFloatAsState(
        targetValue = if (visible) 1f else 0f,
        animationSpec = if (Akarui.appearance.usesAnimations) tween(170) else snap(),
        label = "filter panel",
    )
    return clipToBounds().layout { measurable, constraints ->
        val panel = measurable.measure(constraints)
        val shownHeight = (panel.height * fraction).roundToInt()
        layout(panel.width, if (pinned) panel.height else shownHeight) {
            panel.placeRelative(0, shownHeight - panel.height)
        }
    }
}

/**
 * Reserve space for results even in landscape with a keyboard or a large font. Only the
 * results drive collapse: swiping along a row of capsules never dismisses the filters.
 */
@Composable
internal fun ColumnScope.FilteredResults(
    selection: Any,
    filters: @Composable () -> Unit,
    results: @Composable () -> Unit,
) {
    val panel = rememberFilterPanel(selection)
    BoxWithConstraints(Modifier.fillMaxWidth().weight(1f)) {
        val filterLimit = maxHeight * 0.6f
        Column(Modifier.fillMaxSize()) {
            Column(
                Modifier.fillMaxWidth().testTag("Filter panel").collapsingFilters(panel.visible)
                    .heightIn(max = filterLimit).verticalScroll(rememberScrollState()),
            ) { filters() }
            Box(Modifier.fillMaxWidth().weight(1f).nestedScroll(panel)) {
                CompositionLocalProvider(LocalPanel provides panel) { results() }
            }
        }
    }
}
