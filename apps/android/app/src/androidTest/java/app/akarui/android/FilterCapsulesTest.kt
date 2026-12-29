package app.akarui.android

import android.content.res.Configuration
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.widthIn
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.dp
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.ui.AkaruiApp
import app.akarui.android.ui.reading.readingPreferences
import app.akarui.android.ui.components.FilterPanelState
import app.akarui.android.ui.components.rememberFilterPanel
import org.junit.After
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** A section header can have the same text as a filter; only capsules have a selected state. */
internal fun filterCapsule(label: String) = hasText(label) and hasClickAction() and
    SemanticsMatcher.keyIsDefined(SemanticsProperties.Selected)

/** Exercise real lazy lists and the bundled engine without touching learner data. */
@RunWith(AndroidJUnit4::class)
class FilterCapsulesTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private var orientationOverride by mutableIntStateOf(Configuration.ORIENTATION_UNDEFINED)

    @After fun close() = learner.close()

    private fun launch(page: String, narrow: Boolean = false) {
        val state = learner.state
        state.launchPage = page
        compose.setContent {
            val configuration = Configuration(LocalConfiguration.current)
            if (orientationOverride != Configuration.ORIENTATION_UNDEFINED) configuration.orientation = orientationOverride
            CompositionLocalProvider(LocalConfiguration provides configuration) {
                if (narrow) {
                    val density = LocalDensity.current
                    CompositionLocalProvider(LocalDensity provides Density(density.density, fontScale = 1.6f)) {
                        Box(Modifier.widthIn(max = 320.dp)) { AkaruiApp(state) }
                    }
                } else AkaruiApp(state)
            }
        }
    }

    private fun awaitTag(tag: String) {
        compose.waitUntil(15_000) { compose.onAllNodesWithTag(tag).fetchSemanticsNodes().isNotEmpty() }
        compose.waitForIdle()
    }

    @Test fun oneHalfSecondStartsAtTheFirstReversalAndEndsWithThePageOrSelection() {
        var selection by mutableStateOf<String?>("words")
        lateinit var current: FilterPanelState
        compose.setContent {
            val landscape = Configuration(LocalConfiguration.current).apply { orientation = Configuration.ORIENTATION_LANDSCAPE }
            CompositionLocalProvider(LocalConfiguration provides landscape) {
                selection?.let { current = rememberFilterPanel(it) }
            }
        }
        compose.mainClock.autoAdvance = false
        fun scroll(distance: Float) = compose.runOnIdle {
            current.onPostScroll(Offset(0f, distance), Offset.Zero, NestedScrollSource.UserInput)
        }
        scroll(-200f)
        scroll(200f)
        compose.mainClock.advanceTimeBy(320)
        scroll(20f)
        compose.mainClock.advanceTimeBy(144)
        assertFalse(current.visible)
        compose.mainClock.advanceTimeBy(96)
        assertTrue(current.visible)

        for (destination in listOf("kanji", null)) {
            scroll(-200f)
            scroll(200f)
            compose.mainClock.advanceTimeBy(128)
            val previous = current
            compose.runOnIdle { selection = destination }
            compose.mainClock.advanceTimeBy(650)
            assertFalse(previous.visible)
            if (destination != null) assertTrue(current.visible)
        }
    }

    @Test fun narrowCardFiltersKeepWordsAndSavedReachableAndDoNotOpenAMenu() {
        learner.state.libraryScript = "kanji"
        launch("Cards", narrow = true)
        awaitTag("Level: 5")
        compose.onNodeWithContentDescription("Script").assertDoesNotExist()
        compose.onNodeWithTag("Level: 5").assertIsSelected()
        compose.onNodeWithTag("Level: 0").performScrollTo().assertIsDisplayed().performClick()
        compose.onNodeWithTag("Level: 0").assertIsSelected()
        compose.onNodeWithTag("Script: words").performScrollTo().assertIsDisplayed().performClick()
        awaitTag("Word list")
        compose.onNodeWithTag("Script: words").assertIsSelected()
        compose.onNodeWithTag("Show: unseen").performScrollTo().assertIsDisplayed().performClick()
        compose.onNodeWithContentDescription("Show Saved").assertIsDisplayed().performClick()
        compose.onNodeWithTag("Show: unseen").assertIsSelected()
        compose.onNodeWithContentDescription("Show Saved").assertIsOn()
        compose.onNodeWithTag("Script: words").assertIsSelected()
        compose.onRoot().saveLearningScreenshot("narrow-filter-capsules")
    }

    @Test fun landscapeWordsWaitsOnReverseAndRestoresImmediatelyOnRotation() {
        orientationOverride = Configuration.ORIENTATION_LANDSCAPE
        learner.state.libraryScript = "words"
        launch("Cards")
        awaitTag("Word list")
        val panel = compose.onNodeWithTag("Filter panel")
        val list = compose.onNodeWithTag("Word list")
        panel.assertIsDisplayed()
        list.performTouchInput { swipeUp() }
        compose.waitForIdle()
        panel.assertIsNotDisplayed()
        compose.onNodeWithContentDescription("Search").assertIsDisplayed()
        compose.mainClock.autoAdvance = false
        list.performTouchInput { swipeDown() }
        compose.mainClock.advanceTimeBy(128)
        panel.assertIsNotDisplayed()
        list.performTouchInput { swipeUp() }
        compose.mainClock.advanceTimeBy(800)
        panel.assertIsNotDisplayed()
        list.performTouchInput { swipeDown() }
        compose.mainClock.advanceTimeBy(800)
        panel.assertIsDisplayed()
        compose.mainClock.autoAdvance = true
        compose.onNodeWithTag("Script: words").assertIsSelected()
        list.performTouchInput { swipeUp() }
        compose.waitForIdle()
        panel.assertIsNotDisplayed()
        compose.runOnIdle { orientationOverride = Configuration.ORIENTATION_PORTRAIT }
        panel.assertIsDisplayed()
        list.performTouchInput { swipeUp() }
        panel.assertIsDisplayed()
        compose.onNodeWithTag("Script: words").assertIsSelected()
        compose.onNodeWithTag("Show: all").assertIsSelected()
    }

    @Test fun portraitPathKeepsFiltersAndLandscapeLessonsReturnAtTheTop() {
        orientationOverride = Configuration.ORIENTATION_PORTRAIT
        launch("Decks")
        awaitTag("My Path list")
        val panel = compose.onNodeWithTag("Filter panel")
        compose.onNodeWithTag("My Path list").performTouchInput { swipeUp() }
        panel.assertIsDisplayed()
        compose.onNodeWithTag("Script: words").performScrollTo().performClick()
        awaitTag("Lessons: words")
        compose.runOnIdle { orientationOverride = Configuration.ORIENTATION_LANDSCAPE }
        val words = compose.onNodeWithTag("Lessons: words")
        words.performTouchInput { swipeUp() }
        panel.assertIsNotDisplayed()
        words.performScrollToIndex(0)
        panel.assertIsDisplayed()
        compose.onNodeWithTag("Script: words").assertIsSelected()
    }

    @Test fun lessonsAndProgressUseInlineFilters() {
        launch("Decks")
        awaitTag("My Path list")
        compose.onNodeWithTag("Script: path").assertIsSelected()
        compose.onNodeWithTag("Script: words").performScrollTo().assertIsDisplayed().performClick()
        awaitTag("Lessons: words")
        compose.onNodeWithTag("Script: words").assertIsSelected()
        compose.onNode(hasText("Profile") and hasClickAction()).performClick()
        awaitTag("Activity metric: time")
        // Scroll the page to the strip first. Scrolling a capsule only moves its horizontal parent.
        compose.onNodeWithTag("Study year control").performScrollTo()
        compose.onNodeWithTag("Study year: null").performScrollTo().assertIsDisplayed().assertIsSelected()
        compose.onNodeWithTag("Activity metric control").performScrollTo()
        compose.onNodeWithTag("Activity metric: answers").performScrollTo().assertIsDisplayed().performClick()
        compose.onNodeWithTag("Activity metric: answers").assertIsSelected()
        compose.onNodeWithTag("Activity range control").performScrollTo()
        compose.onNodeWithTag("Activity range: month").performScrollTo().assertIsDisplayed().performClick()
        compose.onNodeWithTag("Activity range: month").assertIsSelected()
        compose.onNodeWithText("Last 30 Days").assertExists()
    }

    @Test fun readingOffersInlineLevelsAndScriptsBesideTheTopicMenu() {
        val preferences = readingPreferences(InstrumentationRegistry.getInstrumentation().targetContext)
        val length = preferences.getString("quick.length", "automatic") ?: "automatic"
        val script = preferences.getString("quick.script", "any") ?: "any"
        launch("Reading")
        awaitTag("Quick reading script: any")
        compose.onNodeWithTag("Quick reading script: $script").assertIsSelected()
        compose.onNodeWithTag("Quick reading length: $length").assertIsSelected()
        val reading = compose.onNodeWithTag("Reading list")
        reading.performScrollToNode(hasTestTag("Reading level control"))
        compose.onNodeWithTag("Reading level: 0").performScrollTo().assertIsDisplayed()
        compose.onNodeWithTag("Reading script: kana").performScrollTo().assertIsDisplayed()
    }

    @Test fun stickyReadingControlsFollowTheSameRotationAndReverseDelayAsCards() {
        orientationOverride = Configuration.ORIENTATION_LANDSCAPE
        launch("Reading")
        awaitTag("Quick reading script: any")
        val list = compose.onNodeWithTag("Reading list")
        val panel = compose.onNodeWithTag("Reading filter panel")
        list.performScrollToIndex(20)
        panel.assertIsDisplayed()
        list.performTouchInput { swipeUp() }
        panel.assertIsNotDisplayed()
        compose.mainClock.autoAdvance = false
        list.performTouchInput { swipeDown() }
        compose.mainClock.advanceTimeBy(128)
        panel.assertIsNotDisplayed()
        compose.mainClock.advanceTimeBy(720)
        panel.assertIsDisplayed()
        compose.mainClock.autoAdvance = true
        list.performTouchInput { swipeUp() }
        panel.assertIsNotDisplayed()
        compose.runOnIdle { orientationOverride = Configuration.ORIENTATION_PORTRAIT }
        panel.assertIsDisplayed()
        list.performTouchInput { swipeUp() }
        panel.assertIsDisplayed()
    }
}
