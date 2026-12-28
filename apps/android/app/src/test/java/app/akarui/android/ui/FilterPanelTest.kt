package app.akarui.android.ui

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import app.akarui.android.ui.components.FilterPanelState
import app.akarui.android.ui.components.revealFilter
import org.junit.Assert.*
import org.junit.Test

class FilterPanelTest {
    @Test fun aSmallDragMayAccumulateButHorizontalSwipesAndProgrammaticMovesCannotHideFilters() {
        val panel = FilterPanelState(12f)
        fun drag(horizontal: Float, vertical: Float, remaining: Float = 0f) {
            val consumed = panel.onPostScroll(Offset(horizontal, vertical), Offset(0f, remaining), NestedScrollSource.UserInput)
            assertEquals(Offset.Zero, consumed)
        }

        drag(-300f, 0f)
        drag(0f, 0f, -50f)
        panel.onPostScroll(Offset(0f, -400f), Offset.Zero, NestedScrollSource.SideEffect)
        assertTrue(panel.visible)
        drag(0f, -5f)
        assertTrue(panel.visible)
        drag(0f, -7f)
        assertFalse(panel.visible)
        drag(0f, 1f)
        assertTrue(panel.visible)
        drag(0f, -15f)
        assertFalse(panel.visible)
        drag(0f, 0f, 5f)
        assertTrue(panel.visible)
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
