package app.akarui.android.ui.components

import android.content.res.Configuration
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
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.delay
import kotlin.math.roundToInt

private const val REVEAL_DELAY_MILLIS = 500L

/**
 * Observe vertical motion without consuming scroll from either the list or the navigation bar.
 * One request belongs to one continuous reversal. A new drag down invalidates it immediately,
 * even if the user turns back again before the next Compose frame.
 */
internal class FilterPanelState(
    private val threshold: Float,
    val landscape: Boolean,
    private val canHide: () -> Boolean = { true },
) : NestedScrollConnection {
    var visible by mutableStateOf(true)
        private set
    var pendingReveal by mutableStateOf<Int?>(null)
        private set
    private var nextRequest = 0
    private var travelled = 0f

    fun reveal(request: Int) {
        if (pendingReveal != request) return
        pendingReveal = null
        travelled = 0f
        visible = true
    }

    /** Keyboard and programmatic returns need no gesture, but a swipe to the top still waits. */
    fun reachedTop() {
        if (visible || pendingReveal != null) return
        if (travelled > 0f) pendingReveal = ++nextRequest else visible = true
    }

    override fun onPostScroll(consumed: Offset, available: Offset, source: NestedScrollSource): Offset {
        if (!landscape || source != NestedScrollSource.UserInput) return Offset.Zero
        if (consumed.y < 0f || available.y < 0f) {
            pendingReveal = null
            if (visible && canHide()) {
                travelled -= consumed.y
                if (travelled >= threshold) {
                    visible = false
                    travelled = 0f
                }
            } else travelled = 0f
        } else if (consumed.y > 0f || available.y > 0f) {
            if (visible) travelled = 0f
            else if (pendingReveal == null) {
                travelled += consumed.y + available.y
                if (travelled >= threshold) pendingReveal = ++nextRequest
            }
        }
        return Offset.Zero
    }
}

private val LocalPanel = compositionLocalOf<FilterPanelState?> { null }

/** Returning to the start by keyboard, accessibility or a smaller result set also restores filters. */
@Composable
internal fun RevealFiltersAtTop(scroll: ScrollableState, panel: FilterPanelState? = LocalPanel.current) {
    if (panel == null || !panel.landscape) return
    LaunchedEffect(panel, scroll) {
        snapshotFlow { scroll.canScrollBackward }.collect { if (!it) panel.reachedTop() }
    }
}

@Composable
internal fun rememberFilterPanel(selection: Any, canHide: () -> Boolean = { true }): FilterPanelState {
    val landscape = LocalConfiguration.current.orientation == Configuration.ORIENTATION_LANDSCAPE
    val threshold = with(LocalDensity.current) { 12.dp.toPx() }
    val mayHide by rememberUpdatedState(canHide)
    // A gesture, unlike the list position and filter values, must not survive recreation.
    val panel = remember(selection, threshold, landscape) { FilterPanelState(threshold, landscape) { mayHide() } }
    val request = panel.pendingReveal
    if (request != null) LaunchedEffect(panel, request) {
        delay(REVEAL_DELAY_MILLIS)
        panel.reveal(request)
    }
    return panel
}

/**
 * Keep controls composed and move only their clipped viewport. A pinned LazyColumn header
 * retains its slot: resizing an off-screen slot would also move the first visible text.
 */
@Composable
internal fun Modifier.collapsingFilters(panel: FilterPanelState, pinned: Boolean = false): Modifier {
    // Remove any old animated geometry in the first portrait frame, even on an in-place rotation.
    if (!panel.landscape) return this
    val fraction by animateFloatAsState(
        targetValue = if (panel.visible) 1f else 0f,
        animationSpec = if (Akarui.appearance.usesAnimations) tween(170) else snap(),
        label = "filter panel",
    )
    return clipToBounds().layout { measurable, constraints ->
        val controls = measurable.measure(constraints)
        val shownHeight = (controls.height * fraction).roundToInt()
        layout(controls.width, if (pinned) controls.height else shownHeight) {
            controls.placeRelative(0, shownHeight - controls.height)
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
                Modifier.fillMaxWidth().testTag("Filter panel").collapsingFilters(panel)
                    .heightIn(max = filterLimit).verticalScroll(rememberScrollState()),
            ) { filters() }
            Box(Modifier.fillMaxWidth().weight(1f).nestedScroll(panel)) {
                CompositionLocalProvider(LocalPanel provides panel) { results() }
            }
        }
    }
}
