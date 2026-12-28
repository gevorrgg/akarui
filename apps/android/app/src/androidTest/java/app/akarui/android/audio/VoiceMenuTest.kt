package app.akarui.android.audio

import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.TestLearner
import app.akarui.android.learningWindowBounds
import app.akarui.android.saveLearningScreenshot
import app.akarui.android.ui.AkaruiApp
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Exercise the same Sound menu on compact and expanded layouts, using only an in-memory learner. */
@RunWith(AndroidJUnit4::class)
class VoiceMenuTest {
    @get:Rule val compose = createComposeRule()

    @Test
    fun canChooseBothNaturalVoicesInSettings() {
        TestLearner().use { learner ->
            val state = learner.state
            state.launchPage = "Settings"
            compose.setContent { AkaruiApp(state) }
            for ((before, after) in listOf("female" to "male", "male" to "female")) {
                val selection = compose.onNodeWithText("Natural, $before ▾").performScrollTo()
                compose.waitForIdle()
                val bounds = if (before == "female") learningWindowBounds() else null
                selection.performClick()
                val replacement = compose.onNodeWithText("Natural, $after")
                if (bounds != null) {
                    compose.waitForIdle()
                    replacement.saveLearningScreenshot("voices", isModal = true, appBounds = bounds)
                }
                replacement.performClick()
                compose.waitUntil(timeoutMillis = 5_000) { state.settings.value?.sound?.voiceName == after }
                compose.onNodeWithText("Natural, $after ▾").assertExists()
            }
        }
    }
}
