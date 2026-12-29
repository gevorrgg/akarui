package app.akarui.android

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.mutableStateOf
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
import androidx.compose.ui.test.performClick
import androidx.compose.ui.text.font.FontFamily
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.ui.WordNavigation
import app.akarui.android.ui.theme.AkaruiAppearance
import app.akarui.android.ui.theme.AkaruiTheme
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** The outgoing word must remain visible during Back, without offering its old controls. */
@RunWith(AndroidJUnit4::class)
class WordNavigationTest {
    private val motion = object : MotionDurationScale { override var scaleFactor = 1f }
    @get:Rule val compose = createComposeRule(ComposeUiTestConfig(effectContext = motion))
    private val word = mutableStateOf<String?>(null)

    @Test fun backFadesOutTheWordAndCanReverseBeforeItLeaves() {
        showLibrary(animate = true)
        compose.runOnIdle { word.value = "日本" }
        compose.mainClock.advanceTimeBy(96)
        assertTrue(libraryVisibility() in 0.02f..0.98f)
        compose.mainClock.advanceTimeBy(300)
        compose.onNodeWithTag("日本").performClick()
        compose.mainClock.advanceTimeBy(80)
        compose.onNodeWithTag("日本").assertDoesNotExist()
        assertTrue(libraryVisibility() in 0.02f..0.98f)
        compose.runOnIdle { word.value = "学校" }
        compose.mainClock.advanceTimeBy(350)
        compose.onNodeWithTag("学校").assertExists()
        assertTrue(libraryVisibility() < 0.02f)
    }

    @Test fun disablingAnimationsShowsTheLibraryImmediatelyOnBack() {
        showLibrary(animate = false)
        compose.runOnIdle { word.value = "日本" }
        compose.mainClock.advanceTimeBy(48)
        compose.onNodeWithTag("日本").performClick()
        compose.mainClock.advanceTimeBy(48)
        assertTrue(libraryVisibility() > 0.98f)
    }

    private fun libraryVisibility(): Float {
        val image = compose.onRoot().captureToImage()
        return image.toPixelMap()[image.width / 2, image.height / 2].red
    }

    private fun showLibrary(animate: Boolean) {
        val application = InstrumentationRegistry.getInstrumentation().targetContext.applicationContext as AkaruiApplication
        val appearance = AkaruiAppearance(
            application.state.tokens.colors("blue", false), FontFamily.Default, 96f, 336f,
            isCompact = false, usesAnimations = animate,
        )
        compose.setContent {
            AkaruiTheme(appearance) {
                Box(Modifier.fillMaxSize().background(Color.White)) {
                    WordNavigation(word.value, back = { word.value = null }) { id, back ->
                        Box(Modifier.fillMaxSize().background(Color.Black).testTag(id).clickable(onClick = back))
                    }
                }
            }
        }
        compose.waitForIdle()
        compose.mainClock.autoAdvance = false
    }
}
