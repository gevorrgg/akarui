package app.akarui.android

import android.accessibilityservice.AccessibilityService
import android.os.SystemClock
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createEmptyComposeRule
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTouchInput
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
        val shows = listOf(
            "Cards" to null,
            "Lessons" to "JLPT N5",
            "Reading" to "Quick Reading",
            "Exercises" to "Sessions",
            "Progress" to "Study Days",
            "Settings" to "Theme",
            "Learn" to "Start Learning",
        )

        for ((page, text) in shows) {
            openPage(page)
            compose.waitForIdle()
            text?.let { waitFor(hasText(it), READING_TIMEOUT) }
        }
    }

    /** A deck opens as a page of its own, with its kanji, and Back returns to the library. */
    @Test
    fun aDeckOpensAndBackReturns() {
        openPage("Lessons")
        tap(hasText("Sun, Moon and Land") and hasClickAction())
        waitFor(hasText("Start lesson"), STEP_TIMEOUT)
        waitFor(hasContentDescription("山, mountain", substring = true), STEP_TIMEOUT)
        tap(hasContentDescription("Back to the lessons"))
        waitFor(hasText("JLPT N5"), STEP_TIMEOUT)
    }

    /** Quick Reading finds a text, which opens in the reader with its source and licence. */
    @Test
    fun quickReadingOpensATextInTheReader() {
        openPage("Reading")
        tap(hasText("Find a Text") and hasClickAction())
        tap(hasText("Read") and hasClickAction())
        waitFor(hasContentDescription("Text options"), READING_TIMEOUT)
        waitFor(hasContentDescription("Mark as read"), STEP_TIMEOUT)
        tap(hasContentDescription("Back to Reading"))
        waitFor(hasText("Quick Reading"), STEP_TIMEOUT)
    }

    /** Settings holds the app's own settings; what sessions ask is on Exercises, and only there. */
    @Test
    fun settingsAndExercisesEachHoldTheirOwnSettings() {
        openPage("Settings")
        waitFor(hasText("Theme"), STEP_TIMEOUT)
        assertFalse(exists(hasText("New characters a day")))

        openPage("Exercises")
        openExerciseSettings()
        waitFor(hasText("New characters a day"), STEP_TIMEOUT)
        assertFalse(exists(hasText("Theme")))
    }

    /** A change to the session type is saved by the engine, not only shown. */
    @Test
    fun aChangedSessionTypeStaysChanged() {
        openPage("Exercises")
        openExerciseSettings()
        tap(hasContentDescription("Difficulty, Adapts to you"))
        tap(hasText("Hard") and hasClickAction())
        waitFor(hasContentDescription("Difficulty, Hard"), STEP_TIMEOUT)

        tap(hasText("Learn") and hasClickAction())
        waitFor(hasText("Start Learning"), STEP_TIMEOUT)
        openPage("Exercises")
        openExerciseSettings()
        waitFor(hasContentDescription("Difficulty, Hard"), STEP_TIMEOUT)
    }

    /** Exercise Settings holds everything; its characters and its exercises open pages of their own, and back returns. */
    @Test
    fun eachPartOfExerciseSettingsOpensItsOwnPage() {
        openPage("Exercises")
        openExerciseSettings()

        tap(hasText("Characters") and hasClickAction())
        waitFor(hasText("Take them from"), STEP_TIMEOUT)
        tap(hasContentDescription("Back"))

        // The row of the page, not the navigation item: it also says how many are on.
        tap(hasText("Exercises") and hasText(" on", substring = true) and hasClickAction())
        tap(hasContentDescription("Options: ", substring = true))
        waitFor(hasText("Always include"), STEP_TIMEOUT)
        tap(hasText("Done"))

        tap(hasContentDescription("Back"))
        waitFor(hasText("Likes and dislikes"), STEP_TIMEOUT)
    }

    /** As on the Mac: a kind of exercise lists its exercises, and a liked one appears in Favorites. */
    @Test
    fun aLikedExerciseAppearsInFavorites() {
        openPage("Exercises")
        tap(hasText("Writing") and hasClickAction())
        tap(hasContentDescription("Like Guided strokes"))
        waitFor(hasContentDescription("Liked Guided strokes", substring = true), STEP_TIMEOUT)
        tap(hasContentDescription("Back"))
        waitFor(hasText("Favorites"), STEP_TIMEOUT)

        // Back to as it was, for the other tests.
        tap(hasContentDescription("Liked Guided strokes", substring = true))
        compose.waitUntil(STEP_TIMEOUT) { !exists(hasText("Favorites")) }
    }

    /** A character marked "Repeat more often" is listed under Difficult cards until it is removed there. */
    @Test
    fun aMarkedCardIsListedUntilItIsRemoved() {
        // Only a character that has been met can be marked. The tests share one learner, who may have
        // met it already: the session then opens with a question instead of its card.
        tap(hasText("Start Learning"))
        waitFor(hasText("Got it") or hasText("I don't know"), STEP_TIMEOUT)
        tapIfShown(hasText("Got it"))
        tap(hasContentDescription("End the session"))
        waitFor(hasText("Start Learning"), STEP_TIMEOUT)
        openPage("Cards")
        val tile = hasContentDescription("$FIRST_KANJI, ", substring = true)
        waitFor(tile, READING_TIMEOUT)
        tap(tile)
        tap(hasContentDescription("Repeat more often"))
        InstrumentationRegistry.getInstrumentation().uiAutomation.performGlobalAction(AccessibilityService.GLOBAL_ACTION_BACK)

        openPage("Exercises")
        tap(hasText("Difficult cards") and hasClickAction())
        waitFor(hasText("Practise these now"), STEP_TIMEOUT)
        tap(hasContentDescription("Remove: $FIRST_KANJI"))
        waitFor(hasText("No cards yet.", substring = true), STEP_TIMEOUT)
    }

    /** "I already know hiragana" asks first, and then has nothing left to offer. */
    @Test
    fun aKnownAlphabetIsMarkedOnceConfirmed() {
        tap(hasText("Hiragana"))
        val offer = hasText("I already know hiragana")
        tap(offer)
        waitFor(hasText("Cancel"), STEP_TIMEOUT)
        compose.onAllNodes(hasText("know", substring = true) and hasClickAction()).onLast().performClick()
        compose.waitUntil(STEP_TIMEOUT) { !exists(offer) }

        // Back to as it was, for the other tests: they share the running app.
        tap(hasText("Kanji"))
        val application = InstrumentationRegistry.getInstrumentation().targetContext.applicationContext as AkaruiApplication
        compose.waitUntil(STEP_TIMEOUT) { application.state.settings.value?.study?.script == "kanji" }
    }

    /** Holding a card shows it over the page; letting go hides it, and nothing opens. */
    @Test
    fun holdingACardPeeksWithoutOpeningIt() {
        openPage("Cards")
        val tile = hasContentDescription("日, ", substring = true)
        waitFor(tile, READING_TIMEOUT)

        compose.onAllNodes(tile).onFirst().performTouchInput {
            down(center)
            advanceEventTime(600)
        }
        waitFor(hasText("strokes", substring = true), STEP_TIMEOUT)

        compose.onAllNodes(tile).onFirst().performTouchInput { up() }
        compose.waitUntil(STEP_TIMEOUT) { !exists(hasText("strokes", substring = true)) }
        assertFalse(exists(hasText("Study it now")))
    }

    /**
     * Opens a page from the navigation; on a phone Reading and Exercises are not in the bar but in
     * Learn's, so they are opened from there.
     */
    private fun openPage(page: String) {
        val item = hasText(page) and hasClickAction()
        if (page in listOf("Reading", "Exercises")) {
            waitFor(hasText("Learn") and hasClickAction(), STEP_TIMEOUT)
            if (!exists(item)) {
                tapIfShown(hasContentDescription("Back to Learn"))
                tap(hasText("Learn") and hasClickAction())
                tap(hasContentDescription(page))
                return
            }
        }
        tap(item)
    }

    /** Exercise Settings, opened with the gear beside the title of Exercises. */
    private fun openExerciseSettings() {
        tap(hasContentDescription("Exercise Settings"))
        waitFor(hasText("Start Learning uses"), STEP_TIMEOUT)
    }

    private fun exists(matcher: SemanticsMatcher): Boolean =
        compose.onAllNodes(matcher, useUnmergedTree = false).fetchSemanticsNodes().isNotEmpty()

    private fun tap(matcher: SemanticsMatcher) {
        waitFor(matcher, STEP_TIMEOUT)
        val node = compose.onAllNodes(matcher).onFirst()
        // Rows further down a page are scrolled to first, as a finger would.
        runCatching { node.performScrollTo() }
        node.performClick()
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
        /** The reading library is copied out of the app the first time it is opened. */
        const val READING_TIMEOUT = 60_000L
        const val MAX_STEPS = 120
        /** The kanji a new learner meets first. */
        const val FIRST_KANJI = "日"
        const val POLL_MILLIS = 200L
    }
}
