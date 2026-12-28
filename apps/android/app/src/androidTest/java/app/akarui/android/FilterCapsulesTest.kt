package app.akarui.android

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.widthIn
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.dp
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.ui.AkaruiApp
import org.junit.After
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

    @After fun close() = learner.close()

    private fun launch(page: String, narrow: Boolean = false) {
        val state = learner.state
        state.launchPage = page
        compose.setContent {
            if (narrow) {
                val density = LocalDensity.current
                CompositionLocalProvider(LocalDensity provides Density(density.density, fontScale = 1.6f)) {
                    Box(Modifier.widthIn(max = 320.dp)) { AkaruiApp(state) }
                }
            } else AkaruiApp(state)
        }
    }

    private fun awaitTag(tag: String) {
        compose.waitUntil(15_000) { compose.onAllNodesWithTag(tag).fetchSemanticsNodes().isNotEmpty() }
        compose.waitForIdle()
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

    @Test fun wordListRevealsFiltersOnReverseAndWhenReturningToTheTop() {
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
        list.performTouchInput { swipeDown() }
        compose.waitForIdle()
        panel.assertIsDisplayed()
        compose.onNodeWithTag("Script: words").assertIsSelected()
        list.performTouchInput { swipeUp() }
        compose.waitForIdle()
        list.performScrollToIndex(0)
        panel.assertIsDisplayed()
        compose.onNodeWithTag("Show: all").assertIsSelected()
    }

    @Test fun lessonsAndProgressUseInlineFilters() {
        launch("Decks")
        awaitTag("My Path list")
        compose.onNodeWithTag("Script: path").assertIsSelected()
        compose.onNodeWithTag("Script: words").performScrollTo().assertIsDisplayed().performClick()
        awaitTag("Lessons: words")
        compose.onNodeWithTag("Script: words").assertIsSelected()
        compose.onNode(hasText("Progress") and hasClickAction()).performClick()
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
        launch("Reading")
        awaitTag("Quick reading script: any")
        compose.onNodeWithTag("Quick reading length: automatic").assertIsSelected()
        val reading = compose.onNodeWithTag("Reading list")
        reading.performScrollToNode(hasTestTag("Reading level control"))
        compose.onNodeWithTag("Reading level: 0").performScrollTo().assertIsDisplayed()
        compose.onNodeWithTag("Reading script: kana").performScrollTo().assertIsDisplayed()
    }
}
