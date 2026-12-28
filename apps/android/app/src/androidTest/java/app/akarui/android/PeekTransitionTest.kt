package app.akarui.android

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.size
import androidx.compose.ui.Modifier
import androidx.compose.ui.MotionDurationScale
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toPixelMap
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.test.ComposeUiTestConfig
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.unit.dp
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.ui.components.PeekOverlay
import app.akarui.android.ui.components.PeekState
import app.akarui.android.ui.theme.AkaruiAppearance
import app.akarui.android.ui.theme.AkaruiTheme
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Sample rendered pixels, not merely the presence of a semantics node during the transition. */
@RunWith(AndroidJUnit4::class)
class PeekTransitionTest {
    private val motion = object : MotionDurationScale { override var scaleFactor = 1f }
    @get:Rule val compose = createComposeRule(ComposeUiTestConfig(effectContext = motion))
    private val peek = PeekState()
    private val firstPress = Any()

    @Test fun releaseFadesThePreviewWithItsBackdropAndAnInterruptedExitCannotDismissANewHold() {
        showFirstPreview(animate = true)
        val bounds = compose.onNodeWithTag("Held preview").fetchSemanticsNode().boundsInRoot
        val center = bounds.center
        val initial = compose.onRoot().captureToImage().toPixelMap()
        compose.runOnIdle { peek.hide(firstPress) }
        assertNull(peek.card)
        compose.mainClock.advanceTimeBy(80)
        val intermediate = compose.onRoot().captureToImage().toPixelMap()

        // The card is red over white, the scrim is black over white. Both lose opacity
        // together; dropping the content before fading the background would fail here.
        for (sample in listOf(center, center.copy(x = 4f), center.copy(x = bounds.right + 2f))) {
            val horizontal = sample.x.toInt()
            val vertical = sample.y.toInt()
            val before = initial[horizontal, vertical].green
            val during = intermediate[horizontal, vertical].green
            assertTrue("Expected partial fade at $sample: $before -> $during", during > before + 0.02f && during < 0.98f)
        }

        val nextPress = Any()
        compose.runOnIdle {
            peek.show(nextPress) { Box(Modifier.size(96.dp).background(Color.Blue).testTag("Second")) }
            peek.hide(firstPress)
        }
        compose.mainClock.advanceTimeBy(450)
        compose.onNodeWithTag("First").assertDoesNotExist()
        compose.onNodeWithTag("Second").assertExists()
        compose.runOnIdle { peek.hide(nextPress) }
        compose.mainClock.advanceTimeBy(220)
        compose.onNodeWithTag("Held preview").assertDoesNotExist()
    }

    @Test fun systemMotionDisabledDoesNotLeaveAnOutgoingPreview() {
        motion.scaleFactor = 0f
        showFirstPreview(animate = true)
        assertImmediateDismissal()
    }

    @Test fun appAnimationsDisabledDoesNotLeaveAnOutgoingPreview() {
        showFirstPreview(animate = false)
        assertImmediateDismissal()
    }

    private fun assertImmediateDismissal() {
        compose.runOnIdle { peek.hide(firstPress) }
        compose.mainClock.advanceTimeBy(48)
        compose.onNodeWithTag("Held preview").assertDoesNotExist()
    }

    private fun showFirstPreview(animate: Boolean) {
        val application = InstrumentationRegistry.getInstrumentation().targetContext.applicationContext as AkaruiApplication
        val appearance = AkaruiAppearance(
            application.state.tokens.colors("blue", false), FontFamily.Default, 96f, 336f,
            isCompact = false, usesAnimations = animate,
        )
        compose.mainClock.autoAdvance = false
        compose.setContent {
            AkaruiTheme(appearance) {
                Box(Modifier.fillMaxSize().background(Color.White)) { PeekOverlay(peek) }
            }
        }
        compose.runOnIdle {
            peek.show(firstPress) { Box(Modifier.size(96.dp).background(Color.Red).testTag("First")) }
        }
        compose.mainClock.advanceTimeBy(250)
        compose.onNodeWithTag("First").assertExists()
    }
}
