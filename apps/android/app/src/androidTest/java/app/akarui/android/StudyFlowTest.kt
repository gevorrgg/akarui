package app.akarui.android

import android.os.SystemClock
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createEmptyComposeRule
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.performClick
import androidx.test.core.app.ActivityScenario
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.After
import org.junit.Assert.assertFalse
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/**
 * The learner's main paths, driven through the real app as a learner would: study a whole session,
 * end one early, open every page, and change what sessions ask. The tests start from no progress: they erase the app's
 * progress on the device they run on, so run them on a test device or emulator.
 */
@RunWith(AndroidJUnit4::class)
class StudyFlowTest {
    @get:Rule
    val compose = createEmptyComposeRule()

    private lateinit var scenario: ActivityScenario<MainActivity>

    @Before
    fun launchWithNoProgress() {
        InstrumentationRegistry.getInstrumentation().targetContext.deleteDatabase("progress.db")
        scenario = ActivityScenario.launch(MainActivity::class.java)
        waitFor(hasText("Start Learning"), LAUNCH_TIMEOUT)
    }

    @After
    fun close() = scenario.close()

    @Test
    fun aWholeSessionFromTheFirstCardToTheSummary() {
        tap(hasText("Start Learning"))

        val continueButton = hasText("Continue", substring = true) and hasClickAction()

        for (step in 1..MAX_STEPS) {
            if (exists(hasText("By kind of question"))) {
                break
            }

            // Steps slide in and out, so a button seen a moment ago may be gone: each pass looks again.
            val tapped = tapIfShown(hasText("Got it")) || tapIfShown(continueButton) || tapIfShown(hasText("I don't know"))

            if (!tapped) {
                SystemClock.sleep(POLL_MILLIS) // The next step is still on its way.
            }

            compose.waitForIdle()
        }

        waitFor(hasText("By kind of question"), STEP_TIMEOUT)
        tap(hasText("Done"))
        waitFor(hasText("Start Learning"), STEP_TIMEOUT)
    }

    @Test
    fun endingASessionEarlyReturnsToLearn() {
        tap(hasText("Start Learning"))
        waitFor(hasText("Got it"), STEP_TIMEOUT)

        tap(hasContentDescription("End the session"))

        waitFor(hasText("Start Learning"), STEP_TIMEOUT)
    }

    @Test
    fun everyPageOpens() {
        val shows = listOf("Cards" to null, "Exercises" to "Session types", "Progress" to null, "Settings" to "Light or dark", "Learn" to "Start Learning")

        for ((page, text) in shows) {
            tap(hasText(page) and hasClickAction())
            compose.waitForIdle()
            text?.let { waitFor(hasText(it), STEP_TIMEOUT) }
        }
    }

    /** Settings holds the app's own settings; what sessions ask is on Exercises, and only there. */
    @Test
    fun settingsAndExercisesEachHoldTheirOwnSettings() {
        tap(hasText("Settings") and hasClickAction())
        waitFor(hasText("Light or dark"), STEP_TIMEOUT)
        assertFalse(exists(hasText("New characters a day")))

        tap(hasText("Exercises") and hasClickAction())
        tap(hasText("Study") and hasClickAction())
        waitFor(hasText("New characters a day"), STEP_TIMEOUT)
        assertFalse(exists(hasText("Light or dark")))
    }

    /** A change to the session type is saved by the engine, not only shown. */
    @Test
    fun aChangedSessionTypeStaysChanged() {
        tap(hasText("Exercises") and hasClickAction())
        openSmartSession()
        tap(hasContentDescription("Difficulty, Adapts to you"))
        tap(hasText("Hard") and hasClickAction())
        waitFor(hasContentDescription("Difficulty, Hard"), STEP_TIMEOUT)

        tap(hasText("Learn") and hasClickAction())
        waitFor(hasText("Start Learning"), STEP_TIMEOUT)
        tap(hasText("Exercises") and hasClickAction())
        openSmartSession()
        waitFor(hasContentDescription("Difficulty, Hard"), STEP_TIMEOUT)
    }

    /** A session type is a short page; its mix and its exercises open pages of their own, and back returns. */
    @Test
    fun eachPartOfASessionTypeOpensItsOwnPage() {
        tap(hasText("Exercises") and hasClickAction())
        openSmartSession()

        tap(hasText("Mix") and hasClickAction())
        waitFor(hasText("Lean toward weak skills"), STEP_TIMEOUT)
        tap(hasContentDescription("Back"))

        // The row of the page, not the navigation item: it also says how many are on.
        tap(hasText("Exercises") and hasText(" on", substring = true) and hasClickAction())
        tap(hasContentDescription("Options: ", substring = true))
        waitFor(hasText("Always include"), STEP_TIMEOUT)
        tap(hasText("Done"))

        tap(hasContentDescription("Back"))
        waitFor(hasText("What it asks"), STEP_TIMEOUT)
    }

    /** The session type Start Learning uses, opened from the list (on a phone, over it). */
    private fun openSmartSession() {
        waitFor(hasText("Smart session"), STEP_TIMEOUT)

        if (!exists(hasText("What it asks"))) {
            tap(hasText("Smart session") and hasClickAction())
        }

        waitFor(hasText("What it asks"), STEP_TIMEOUT)
    }

    private fun exists(matcher: SemanticsMatcher): Boolean =
        compose.onAllNodes(matcher, useUnmergedTree = false).fetchSemanticsNodes().isNotEmpty()

    private fun tap(matcher: SemanticsMatcher) {
        waitFor(matcher, STEP_TIMEOUT)
        compose.onAllNodes(matcher).onFirst().performClick()
    }

    /** Taps the first node that matches, if there is one when it is tapped. */
    private fun tapIfShown(matcher: SemanticsMatcher): Boolean {
        val nodes = compose.onAllNodes(matcher)

        if (nodes.fetchSemanticsNodes().isEmpty()) {
            return false
        }

        return runCatching { nodes.onFirst().performClick() }.isSuccess
    }

    private fun waitFor(matcher: SemanticsMatcher, timeoutMillis: Long) {
        compose.waitUntil(timeoutMillis) { exists(matcher) }
    }

    private companion object {
        const val LAUNCH_TIMEOUT = 60_000L
        const val STEP_TIMEOUT = 15_000L
        const val MAX_STEPS = 120
        const val POLL_MILLIS = 200L
    }
}
