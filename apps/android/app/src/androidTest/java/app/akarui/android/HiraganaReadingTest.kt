package app.akarui.android

import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.ui.AkaruiApp
import app.akarui.android.ui.reading.readingPreferences
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Follow a real N4 story through the assisted edition, the library and Continue Reading. */
@RunWith(AndroidJUnit4::class)
class HiraganaReadingTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private val uid = "aozora:055356"
    private val preferences = readingPreferences(InstrumentationRegistry.getInstrumentation().targetContext)
    private val previous = preferences.all
    private val keys = listOf("quick.category", "quick.level", "quick.length", "quick.script",
        "script", "level", "category", "hiraganaOnly:$uid")

    @After fun close() {
        val restore = preferences.edit()
        for (key in keys) {
            when (val value = previous[key]) {
                is String -> restore.putString(key, value)
                is Int -> restore.putInt(key, value)
                is Boolean -> restore.putBoolean(key, value)
                null -> restore.remove(key)
            }
        }
        restore.apply()
        learner.close()
    }

    @Test fun assistedStoryRetainsOneUidAndNeverOverridesAnExplicitOriginal() {
        preferences.edit()
            .putString("quick.category", "fiction").putInt("quick.level", -1)
            .putString("quick.script", "hiragana").putString("quick.length", "long")
            .putString("script", "hiragana").putInt("level", 6).putString("category", "").apply()
        val state = learner.state
        val moon = runBlocking {
            state.reading.open()
            checkNotNull(state.reading.library).document(uid).paragraphs.flatMap { it.pieces }.first { it.text == "月" }
        }
        state.launchPage = "Reading"
        compose.setContent { AkaruiApp(state) }
        val list = compose.onNodeWithTag("Reading list")
        val suggestion = hasTestTag("Quick Reading: $uid")
        val story = hasText("ひよりげた") and hasClickAction()
        val word = hasTestTag("Reading word: ${moon.start}")
        fun verifyEdition(spelling: String, checkTranslation: Boolean = false) {
            await(hasTestTag("Reading body")).performScrollToNode(word)
            compose.onNode(word).assertIsDisplayed().assertTextContains(spelling)
            if (checkTranslation) {
                compose.onRoot().saveLearningScreenshot("hiragana-edition")
                compose.onNode(word).performTouchInput { longClick() }
                compose.onNodeWithText("Translate").performClick()
                val passage = compose.onNodeWithTag("Selection translation")
                passage.assertTextEquals("When the moon came out, the wet bamboo leaves glistened.")
                passage.saveLearningScreenshot("hiragana-moon", isModal = true)
                compose.onNodeWithText("Close").performClick()
                compose.onNodeWithContentDescription("Clear selection").performClick()
            }
            compose.onNodeWithContentDescription("Back to Reading").performClick()
            await(hasTestTag("Reading list"))
        }

        await(hasText("Find a Text")).performScrollTo().performClick()
        await(suggestion)
        compose.onNodeWithText("Read").performScrollTo().performClick()
        verifyEdition("つき", checkTranslation = true)
        await(suggestion)
        list.performScrollToNode(story)
        compose.onNode(story).performClick()
        verifyEdition("つき")

        compose.onNodeWithContentDescription("Search texts").performClick()
        val search = await(hasSetTextAction())
        search.performTextReplacement("ひよりげた")
        search.performImeAction()
        val projectedResult = story and hasText("25 min", substring = true)
        await(projectedResult).performScrollTo().performClick()
        verifyEdition("つき")
        await(projectedResult)
        compose.onNodeWithTag("Reading script: any").performScrollTo().performClick()
        compose.onNodeWithTag("Reading level: -1").performScrollTo().performClick()
        await(story and hasText("19 min", substring = true)).performScrollTo().performClick()
        verifyEdition("月")
        assertEquals(4, state.reading.entry(uid)?.openCount)
        assertEquals(1, state.reading.historySnapshot.newestFirst.size)
    }

    private fun await(matcher: SemanticsMatcher): SemanticsNodeInteraction {
        compose.waitUntil(20_000) { compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty() }
        return compose.onNode(matcher)
    }
}
