package app.akarui.android

import android.graphics.Bitmap
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createEmptyComposeRule
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.test.core.app.ActivityScenario
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import androidx.window.layout.FoldingFeature
import androidx.window.testing.layout.FoldingFeature
import androidx.window.testing.layout.TestWindowLayoutInfo
import androidx.window.testing.layout.WindowLayoutInfoPublisherRule
import org.junit.After
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import java.io.File

/**
 * A session on a half-opened foldable: the hinge is given to the real activity the way the system
 * reports one, and the step and its answers must each keep to their own side of it.
 */
@RunWith(AndroidJUnit4::class)
class FoldLayoutTest {
    @get:Rule(order = 0)
    val publisher = WindowLayoutInfoPublisherRule()

    @get:Rule(order = 1)
    val compose = createEmptyComposeRule()

    private lateinit var scenario: ActivityScenario<MainActivity>

    @Before
    fun startASession() {
        InstrumentationRegistry.getInstrumentation().targetContext.deleteDatabase("progress.db")
        scenario = ActivityScenario.launch(MainActivity::class.java)
        compose.waitUntil(LAUNCH_TIMEOUT) { exists(hasText("Start Learning")) }
        compose.onAllNodes(hasText("Start Learning")).onFirst().performClick()
        compose.waitUntil(STEP_TIMEOUT) { exists(hasText("Got it")) }
    }

    @After
    fun close() = scenario.close()

    @Test
    fun aBookFoldPutsTheCardLeftAndTheAnswersRight() {
        fold(FoldingFeature.Orientation.VERTICAL)

        val hinge = rootBounds().width / 2
        val title = bounds(hasText("Take a good look"))
        val answer = bounds(hasText("Got it") and hasClickAction())

        keepScreenshot("fold-book")
        assertTrue("The card should be left of the hinge: $title", title.right <= hinge)
        assertTrue("The answers should be right of the hinge: $answer", answer.left >= hinge)
    }

    @Test
    fun aTabletopFoldPutsTheCardAboveAndTheAnswersBelow() {
        fold(FoldingFeature.Orientation.HORIZONTAL)

        val root = rootBounds()
        val hinge = root.height / 2
        val title = bounds(hasText("Take a good look"))
        val answer = bounds(hasText("Got it") and hasClickAction())

        keepScreenshot("fold-tabletop")
        assertTrue("The card should be above the hinge: $title", title.bottom <= hinge)
        assertTrue("The answers should be below the hinge: $answer", answer.top >= hinge)
    }

    private fun fold(orientation: FoldingFeature.Orientation) {
        scenario.onActivity { activity ->
            val hinge = FoldingFeature(activity = activity, state = FoldingFeature.State.HALF_OPENED, orientation = orientation)
            publisher.overrideWindowLayoutInfo(TestWindowLayoutInfo(listOf(hinge)))
        }
        compose.waitForIdle()
    }

    private fun exists(matcher: SemanticsMatcher): Boolean = compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty()

    private fun bounds(matcher: SemanticsMatcher) = compose.onAllNodes(matcher).onFirst().getBoundsInRoot().toRect()

    private fun rootBounds() = compose.onRoot().getBoundsInRoot().toRect()

    private fun androidx.compose.ui.unit.DpRect.toRect() = Rect(left.value, top.value, right.value, bottom.value)

    /** Kept in the app's files for looking at the layout: adb pull /sdcard/Android/data/app.akarui.android/files/. */
    private fun keepScreenshot(name: String) {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val folder = context.getExternalFilesDir(null) ?: return
        val image = compose.onRoot().captureToImage().asAndroidBitmap()

        File(folder, "$name.png").outputStream().use { image.compress(Bitmap.CompressFormat.PNG, 100, it) }
    }

    private companion object {
        const val LAUNCH_TIMEOUT = 60_000L
        const val STEP_TIMEOUT = 15_000L
    }
}
