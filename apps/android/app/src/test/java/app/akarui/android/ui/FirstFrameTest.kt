package app.akarui.android.ui

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class FirstFrameTest {
    @Test fun firstCompositionAndRestoredDetailMustBothBeReady() {
        val launch = FirstFrame()
        assertFalse(launch.shouldDraw(hasProblem = false))
        launch.beginLoading()
        launch.beginLoading()
        launch.contentComposed()
        launch.finishLoading()
        assertFalse(launch.shouldDraw(hasProblem = false))
        launch.finishLoading()
        assertTrue(launch.shouldDraw(hasProblem = false))
        // A later tab switch or resumed activity never brings back the splash.
        launch.beginLoading()
        assertTrue(launch.shouldDraw(hasProblem = false))
    }

    @Test fun aReadyPageHasNoMinimumDurationAndAnErrorCannotBeHidden() {
        val home = FirstFrame()
        home.contentComposed()
        assertTrue(home.shouldDraw(hasProblem = false))
        val failedDetail = FirstFrame()
        failedDetail.beginLoading()
        failedDetail.contentComposed()
        assertTrue(failedDetail.shouldDraw(hasProblem = true))
    }
}
