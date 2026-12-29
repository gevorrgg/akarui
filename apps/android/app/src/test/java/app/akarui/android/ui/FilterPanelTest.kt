package app.akarui.android.ui

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import app.akarui.android.ui.components.FilterPanelState
import app.akarui.android.ui.components.revealFilter
import org.junit.Assert.*
import org.junit.Test

class FilterPanelTest {
    private fun FilterPanelState.drag(vertical: Float, horizontal: Float = 0f, remaining: Float = 0f) {
        val consumed = onPostScroll(Offset(horizontal, vertical), Offset(0f, remaining), NestedScrollSource.UserInput)
        assertEquals(Offset.Zero, consumed)
    }

    @Test fun aSmallDragMayAccumulateButHorizontalSwipesAndProgrammaticMovesCannotHideFilters() {
        val panel = FilterPanelState(12f, landscape = true)
        panel.drag(0f, horizontal = -300f)
        panel.drag(0f, remaining = -50f)
        panel.onPostScroll(Offset(0f, -400f), Offset.Zero, NestedScrollSource.SideEffect)
        assertTrue(panel.visible)
        panel.drag(-5f)
        assertTrue(panel.visible)
        panel.drag(-7f)
        assertFalse(panel.visible)
        panel.reachedTop()
        assertTrue(panel.visible)
    }

    @Test fun portraitAndInlineReadingControlsNeverCollapse() {
        val portrait = FilterPanelState(12f, landscape = false)
        portrait.drag(-1000f)
        portrait.drag(200f)
        assertTrue(portrait.visible)
        assertNull(portrait.pendingReveal)

        var pinned = false
        val reading = FilterPanelState(12f, landscape = true) { pinned }
        reading.drag(-500f)
        assertTrue(reading.visible)
        pinned = true
        reading.drag(-12f)
        assertFalse(reading.visible)
    }

    @Test fun reversingSchedulesOnceAndDownwardTravelInvalidatesEvenASameFrameReversal() {
        val panel = FilterPanelState(12f, landscape = true)
        panel.drag(-30f)
        panel.drag(5f)
        assertNull(panel.pendingReveal)
        panel.drag(7f)
        val first = checkNotNull(panel.pendingReveal)
        panel.drag(80f)
        panel.drag(0f, remaining = 30f)
        panel.reachedTop()
        assertEquals(first, panel.pendingReveal)
        assertFalse(panel.visible)
        panel.drag(-1f)
        assertNull(panel.pendingReveal)
        panel.drag(12f)
        val second = checkNotNull(panel.pendingReveal)
        panel.reveal(first)
        assertFalse(panel.visible)
        panel.reveal(second)
        assertTrue(panel.visible)
        assertNull(panel.pendingReveal)
    }

    @Test fun narrowFiltersRevealTheLastChoiceWithoutRecenteringVisibleOnes() {
        assertEquals(109, revealFilter(offset = 0, viewport = 250, start = 287, width = 72))
        assertEquals(30, revealFilter(offset = 30, viewport = 250, start = 40, width = 60))
        assertEquals(0, revealFilter(offset = 80, viewport = 250, start = 0, width = 70))
        assertEquals(44, revealFilter(offset = 0, viewport = 100, start = 44, width = 132))
        assertEquals(117, revealFilter(offset = 0, viewport = 250, start = 287, width = 72, edge = 8))
        assertEquals(32, revealFilter(offset = 80, viewport = 250, start = 40, width = 60, edge = 8))
        assertEquals(44, revealFilter(offset = 0, viewport = 100, start = 44, width = 132, edge = 8))
    }
}
