package app.akarui.android.ui

import app.akarui.android.ui.components.Loaded
import app.akarui.android.ui.learn.moving
import org.junit.Assert.*
import org.junit.Test

class PageProjectionTest {
    @Test fun warmRevisitsUseOnlyTheLastMatchingProjectionAtThisRevisionAndTime() {
        val page = PageProjection<String>()
        assertNull(page.find(1, 123))
        val initial = Loaded.Ready("first")
        page.store(1, 123, initial)
        assertSame(initial, page.find(1, 123))
        assertNull(page.find(1, 124))
        assertNull(page.find(2, 123))
        page.store(2, 123, Loaded.Ready("next"))
        assertNull(page.find(1, 123))
        assertEquals("next", page.find(2, 123)?.value)
    }

    @Test fun everyGridDestinationUsesInsertionWithoutLosingAnyOtherSlot() {
        val order = listOf(0, 1, 2, 3)
        for (slot in order) for (target in order.indices) {
            val moved = order.moving(slot, target)
            assertEquals(slot, moved[target])
            assertEquals(order - slot, moved - slot)
            assertEquals(order, moved.moving(slot, slot))
        }
        assertSame(order, order.moving(0, -1))
    }
}
