package app.akarui.android

import androidx.compose.ui.MotionDurationScale
import androidx.compose.ui.test.ComposeUiTestConfig
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.performClick
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.DeckLevel
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.decks.LessonSections
import app.akarui.android.ui.theme.AkaruiTheme
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Check the moving list boundary, not the arrow or the final state of its semantics. */
@RunWith(AndroidJUnit4::class)
class LessonDisclosureTest {
    private val motion = object : MotionDurationScale { override var scaleFactor = 1f }
    @get:Rule val compose = createComposeRule(ComposeUiTestConfig(effectContext = motion))
    private val learner = TestLearner()

    @After fun close() = learner.close()

    @Test fun wordsMoveTheNextHeadingContinuouslyAndCanReverseMidCollapse() {
        val levels = showTopics()
        val first = compose.onNodeWithTag("Path section: ${levels.first().level}")
        val next = compose.onNodeWithTag("Path section: ${levels[1].level}")
        fun nextHeadingTop() = next.assertIsDisplayed().fetchSemanticsNode().boundsInRoot.top
        val open = nextHeadingTop()
        first.performClick()
        compose.mainClock.advanceTimeBy(128)
        val closing = nextHeadingTop()
        assertTrue(closing < open)
        first.performClick()
        compose.mainClock.advanceTimeBy(112)
        val reopening = nextHeadingTop()
        assertTrue(reopening > closing && reopening < open)
        compose.mainClock.advanceTimeBy(250)
        assertEquals(open, nextHeadingTop(), 1f)
        first.performClick()
        compose.mainClock.advanceTimeBy(300)
        val closed = nextHeadingTop()
        assertTrue(closed < closing)
        first.performClick()
        compose.mainClock.advanceTimeBy(112)
        val opening = nextHeadingTop()
        assertTrue(opening > closed && opening < open)
    }

    @Test fun disablingSystemMotionSettlesWithoutWaitingForTheNormalDuration() {
        motion.scaleFactor = 0f
        assertImmediateFold(animate = true)
    }

    @Test fun disablingAppAnimationsAlsoFoldsImmediately() = assertImmediateFold(animate = false)

    private fun assertImmediateFold(animate: Boolean) {
        val first = showTopics(animate).first()
        val row = compose.onNodeWithTag("Lesson: ${first.decks.first().id}")
        row.assertIsDisplayed()
        compose.onNodeWithTag("Path section: ${first.level}").performClick()
        compose.mainClock.advanceTimeBy(64)
        row.assertDoesNotExist()
    }

    /** Use a short section of real lessons so both headings fit even in landscape. */
    private fun showTopics(animate: Boolean = true): List<DeckLevel> {
        val state = learner.state
        val source = runBlocking {
            state.engine.send("decks", arguments("script" to "words"), DeckLibrary.serializer())
        }
        val levels = source.levels!!.take(2).map { it.copy(decks = it.decks.take(1)) }
        val library = source.copy(levels = levels)
        val appearance = checkNotNull(state.appearance.value).copy(usesAnimations = animate)
        compose.setContent { AkaruiTheme(appearance) { LessonSections(state, library) {} } }
        compose.waitForIdle()
        compose.mainClock.autoAdvance = false
        return levels
    }
}
