package app.akarui.android.ui.components

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.unit.IntRect
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class FoldTest {
    @Test
    fun aBookFoldPutsTheHalvesLeftAndRightOfTheHinge() {
        val fold = Fold(Rect(1000f, 0f, 1040f, 2000f), isVertical = true)

        val halves = splitAround(fold, Offset.Zero, width = 2000, height = 1800)

        assertEquals(IntRect(0, 0, 1000, 1800) to IntRect(1040, 0, 2000, 1800), halves)
    }

    @Test
    fun aTabletopFoldPutsTheHalvesAboveAndBelowTheHinge() {
        val fold = Fold(Rect(0f, 900f, 1800f, 900f), isVertical = false)

        val halves = splitAround(fold, Offset.Zero, width = 1800, height = 2000)

        assertEquals(IntRect(0, 0, 1800, 900) to IntRect(0, 900, 1800, 2000), halves)
    }

    @Test
    fun theHingeIsMeasuredFromWhereTheLayoutSitsInTheWindow() {
        val fold = Fold(Rect(1000f, 0f, 1000f, 2000f), isVertical = true)

        val halves = splitAround(fold, Offset(100f, 80f), width = 1800, height = 1800)

        assertEquals(IntRect(0, 0, 900, 1800) to IntRect(900, 0, 1800, 1800), halves)
    }

    @Test
    fun aFoldOutsideTheLayoutDoesNotSplitIt() {
        val fold = Fold(Rect(1000f, 0f, 1040f, 2000f), isVertical = true)

        assertNull(splitAround(fold, Offset(1100f, 0f), width = 900, height = 1800))
        assertNull(splitAround(fold, Offset.Zero, width = 1000, height = 1800))
    }
}
