package app.akarui.android

import android.accessibilityservice.AccessibilityService
import android.os.SystemClock
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotSelected
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isOn
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.unit.dp
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performScrollToIndex
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeDown
import app.akarui.android.ui.AkaruiApp
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/**
 * The learner's main paths, driven through the real app as a learner would: study a whole session,
 * end one early, open every page, and change what sessions ask. Each run uses a fresh, in-memory learner.
 */
@RunWith(AndroidJUnit4::class)
class StudyFlowTest {
    @get:Rule
    val compose = createComposeRule()

    private lateinit var learner: TestLearner
    private val state get() = learner.state

    @Before
    fun launchWithNoProgress() {
        learner = TestLearner()
        compose.setContent { AkaruiApp(state) }
        waitFor(hasText("Start Learning"), LAUNCH_TIMEOUT)
    }

    @After
    fun close() = learner.close()

    @Test
    fun aWholeSessionFromTheFirstCardToTheSummary() {
        tap(hasText("Start Learning"))

        val continueButton = hasText("Continue") and hasClickAction()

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
        compose.onRoot().saveLearningScreenshot("results")
        tap(hasText("Done"))
        waitFor(hasText("Continue Learning"), STEP_TIMEOUT)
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
        // A button inside a page can have the same label as its destination in the bar.
        fun destination(name: String) = hasText(name) and hasClickAction() and
            SemanticsMatcher.keyIsDefined(SemanticsProperties.Selected)
        val learn = compose.onNode(destination("Learn")).getBoundsInRoot()
        val cards = compose.onNode(destination("Cards")).getBoundsInRoot()
        val sidebar = cards.top >= learn.bottom
        val titles = listOf("Learn", "Lessons", "Reading", "Cards", "Profile")
        for (formerTab in listOf("Exercises", "Progress", "Settings")) assertFalse(exists(destination(formerTab)))
        val positions = titles.map { title ->
            val bounds = compose.onNode(destination(title)).getBoundsInRoot()
            if (sidebar) bounds.top else bounds.left
        }
        assertTrue("Unexpected navigation order: $positions", positions.zipWithNext().all { (first, second) -> first < second })

        val shows = listOf(
            "Lessons" to hasContentDescription("New lesson"),
            "Cards" to (hasText("Start Exam") or hasContentDescription("Start Exam")),
            "Reading" to hasText("Quick Reading"),
            "Profile" to hasText("Study Days"),
            "Exercises" to hasText("Sessions"),
            "Settings" to hasText("Theme"),
            "Learn" to hasText("Start Learning"),
        )

        for ((page, content) in shows) {
            if (page in titles) compose.onNode(destination(page)).performClick() else openPage(page)
            waitFor(content, READING_TIMEOUT)
            if (page == "Lessons") waitFor(hasText("あいう"), STEP_TIMEOUT)
            if (page == "Cards") waitFor(hasText("Basic"), STEP_TIMEOUT)
            compose.waitForIdle()
            val selected = if (page in titles) page else "Profile"
            for (title in titles) {
                val item = compose.onNode(destination(title))
                if (title == selected) item.assertIsSelected() else item.assertIsNotSelected()
            }
            val line = compose.onNodeWithTag("$page header").getBoundsInRoot()
            val label = compose.onNode(hasText(page) and !hasClickAction()).getBoundsInRoot()
            assertEquals(page, (line.left + line.right).value, (label.left + label.right).value, 2f)
            if (sidebar) {
                compose.onRoot().saveLearningScreenshot("sidebar-${page.lowercase()}")
            }
        }
    }

    /** A deck opens as a page of its own, with its kanji, and Back returns to the library. */
    @Test
    fun aDeckOpensAndBackReturns() {
        openPage("Lessons")
        chooseLibraryScript("Kanji")
        tap(hasText("Sun, Moon and Land") and hasClickAction())
        waitFor(hasText("Start Lesson"), STEP_TIMEOUT)
        waitFor(hasContentDescription("山, mountain", substring = true), STEP_TIMEOUT)
        tap(hasContentDescription("Back to the lessons"))
        waitFor(hasText("JLPT N5"), STEP_TIMEOUT)
    }

    /** Browsing a different shelf leaves both Cards and Start Learning on their own selections. */
    @Test
    fun cardsKeepKanaInRowsAndLessonsHaveAnIndependentShelf() {
        val studyScript = state.settings.value!!.study.script
        val originalScript = state.libraryScript

        fun tile(symbol: String) = hasContentDescription("$symbol, ", substring = true)

        fun scriptControl() = filterCapsule("Kanji")

        try {
            openPage("Cards")
            chooseLibraryScript("Hiragana")
            waitFor(hasText("Basic"), STEP_TIMEOUT)
            waitFor(tile("か"), STEP_TIMEOUT)
            val first = compose.onAllNodes(tile("あ")).onFirst().getBoundsInRoot()
            val fifth = compose.onAllNodes(tile("お")).onFirst().getBoundsInRoot()
            val next = compose.onAllNodes(tile("か")).onFirst().getBoundsInRoot()
            assertEquals(first.top, fifth.top)
            assertTrue(fifth.left > first.left)
            assertTrue(next.top >= first.bottom)
            val label = compose.onNode(hasText("A")).getBoundsInRoot()
            assertTrue(label.bottom < first.top)
            assertEquals(first.left.value, label.left.value, 1f)
            assertEquals((first.bottom - first.top).value, (first.right - first.left).value, 1f)
            val chart = compose.onNodeWithTag("Kana chart")
            val centre = chart.getBoundsInRoot().let { (it.left + it.right).value / 2 }
            assertEquals(centre, (first.left + fifth.right).value / 2, 1f)
            chart.performScrollToNode(tile("きゃ"))
            waitFor(tile("きょ"), STEP_TIMEOUT)
            val kya = compose.onNode(tile("きゃ")).getBoundsInRoot()
            val kyo = compose.onNode(tile("きょ")).getBoundsInRoot()
            assertEquals(centre, (kya.left + kyo.right).value / 2, 1f)
            assertEquals(kya.top.value, kyo.top.value, 1f)
            compose.onRoot().saveLearningScreenshot("combined")
            // Scrolling down hides the phone navigation bar. A programmatic jump does not
            // represent the upward gesture which brings it back for the next tab selection.
            chart.performTouchInput { swipeDown() }
            chart.performScrollToIndex(0)
            compose.onNode(hasText("Lessons") and hasClickAction()).assertIsDisplayed()

            openPage("Lessons")
            waitFor(hasText("あいう"), STEP_TIMEOUT)
            compose.onNodeWithTag("Lesson level").assertDoesNotExist()
            chooseLibraryScript("Hiragana")
            waitFor(hasText("Basic"), STEP_TIMEOUT)
            waitFor(hasContentDescription("New lesson"), STEP_TIMEOUT)
            compose.onRoot().saveLearningScreenshot("hiragana-lessons")
            fun assertCentredPickers() {
                val line = compose.onNodeWithTag("Lesson pickers").getBoundsInRoot()
                val scripts = compose.onNodeWithTag("Lesson script").getBoundsInRoot()
                compose.onNodeWithTag("Lesson level").assertDoesNotExist()
                val count = compose.onNodeWithTag("Lesson progress").getBoundsInRoot()
                val centre = (line.left + line.right).value / 2
                assertEquals(centre, (scripts.left + scripts.right).value / 2, 1f)
                assertEquals(centre, (count.left + count.right).value / 2, 1f)
                assertTrue(count.top >= scripts.bottom)
            }
            assertCentredPickers()
            val search = hasContentDescription("Search")
            val searchPosition = compose.onNode(search).getBoundsInRoot()
            val selector = compose.onNode(scriptControl()).getBoundsInRoot()
            chooseLibraryScript("Kanji")
            waitFor(hasText("JLPT N5"), STEP_TIMEOUT)
            assertCentredPickers()
            assertEquals(searchPosition, compose.onNode(search).getBoundsInRoot())
            assertEquals(selector.top, compose.onNode(scriptControl()).getBoundsInRoot().top)
            chooseLibraryScript("Hiragana")
            waitFor(hasText("あいう"), STEP_TIMEOUT)
            assertEquals(searchPosition, compose.onNode(search).getBoundsInRoot())
            tap(hasContentDescription("Search"))
            waitFor(hasSetTextAction(), STEP_TIMEOUT)
            compose.onNode(hasSetTextAction()).performTextInput("kya")
            compose.onNode(hasSetTextAction()).performImeAction()
            waitFor(hasText("きゃ"), STEP_TIMEOUT)
            chooseLibraryScript("Katakana")
            waitFor(hasText("アイウ"), STEP_TIMEOUT)
            assertFalse(exists(hasText("きゃ")))
            tap(hasContentDescription("Search"))
            waitFor(hasSetTextAction(), STEP_TIMEOUT)
            compose.onNode(hasSetTextAction()).performTextInput("キャ")
            compose.onNode(hasSetTextAction()).performImeAction()
            waitFor(hasText("キャ"), STEP_TIMEOUT)
            waitFor(hasText("Kya + Gya"), STEP_TIMEOUT)
            assertFalse(exists(hasText("きゃ")))
            chooseLibraryScript("Hiragana")
            waitFor(hasText("きゃ"), STEP_TIMEOUT)
            assertFalse(exists(hasText("あいう")))

            openPage("Cards")
            waitFor(tile("あ"), STEP_TIMEOUT)
            chooseLibraryScript("Katakana")
            waitFor(tile("ア"), STEP_TIMEOUT)
            compose.onRoot().saveLearningScreenshot("katakana-cards")
            assertEquals(studyScript, state.settings.value!!.study.script)
        } finally {
            compose.runOnIdle { state.libraryScript = originalScript }
        }
    }

    /** Quick Reading finds a text, which opens in the reader with its source and licence. */
    @Test
    fun quickReadingOpensATextInTheReader() {
        openPage("Reading")
        tap(hasText("Find a Text") and hasClickAction())
        val suggestion = SemanticsMatcher("Quick Reading suggestion") {
            it.config.getOrNull(SemanticsProperties.TestTag)?.startsWith("Quick Reading: ") == true
        }
        waitFor(suggestion, READING_TIMEOUT)
        val firstTag = compose.onNode(suggestion).fetchSemanticsNode().config[SemanticsProperties.TestTag]
        tap(hasText("Read") and hasClickAction())
        waitFor(hasContentDescription("Text options"), READING_TIMEOUT)
        waitFor(hasContentDescription("Mark as read"), STEP_TIMEOUT)
        compose.onRoot().saveLearningScreenshot("reader")
        tap(hasContentDescription("Back to Reading"))
        waitFor(hasTestTag(firstTag), STEP_TIMEOUT)
        val another = hasText("Another Text") and hasClickAction()
        tap(another)
        compose.waitUntil(READING_TIMEOUT) { exists(suggestion) && !exists(hasTestTag(firstTag)) }
        val secondTag = compose.onNode(suggestion).fetchSemanticsNode().config[SemanticsProperties.TestTag]
        tap(hasText("Read") and hasClickAction())
        waitFor(hasContentDescription("Text options"), READING_TIMEOUT)
        InstrumentationRegistry.getInstrumentation().uiAutomation.performGlobalAction(AccessibilityService.GLOBAL_ACTION_BACK)
        waitFor(hasTestTag(secondTag), STEP_TIMEOUT)
        waitFor(another, STEP_TIMEOUT)
    }

    /** Settings holds the app's own settings; what sessions ask is on Exercises, and only there. */
    @Test
    fun settingsAndExercisesEachHoldTheirOwnSettings() {
        openPage("Settings")
        waitFor(hasText("Theme"), STEP_TIMEOUT)
        waitFor(hasText(String.format("Recommended: %.1f×", 0.9)), STEP_TIMEOUT)
        waitFor(hasText("Recommended: 1"), STEP_TIMEOUT)
        assertFalse(exists(hasText("New characters a day")))
        assertFalse(exists(hasText("Data")))
        assertFalse(exists(hasText("Backup")))

        openPage("Exercises")
        openExerciseSettings()
        waitFor(hasText("New characters a day"), STEP_TIMEOUT)
        for (value in listOf("50%", "15%", "20%", "5%", "10%", "10", "200", "90%")) {
            waitFor(hasText("Recommended: $value"), STEP_TIMEOUT)
        }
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
        // A tab visit now restores the open subpage. Reopening from the gear must agree.
        waitFor(hasContentDescription("Difficulty, Hard"), STEP_TIMEOUT)
        tap(hasContentDescription("Back"))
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

    /** Even an unseen character can now be flagged and unflagged without studying it. */
    @Test
    fun aMarkedCardIsListedUntilItIsRemoved() {
        openPage("Cards")
        chooseLibraryScript("Kanji")
        val symbol = "日"
        val tile = hasContentDescription("$symbol, ", substring = true)
        waitFor(tile, READING_TIMEOUT)
        tap(tile)
        val repeatSwitch = hasContentDescription("Mark as difficult")
        tap(repeatSwitch)
        waitFor(repeatSwitch and isOn(), STEP_TIMEOUT)
        InstrumentationRegistry.getInstrumentation().uiAutomation.performGlobalAction(AccessibilityService.GLOBAL_ACTION_BACK)

        openPage("Exercises")
        tap(hasText("Difficult cards") and hasClickAction())
        waitFor(hasText("Marked by you"), STEP_TIMEOUT)
        val remove = hasContentDescription("Mark as difficult: $symbol") and isOn()
        tap(remove)
        waitFor(hasText("No difficult characters yet.", substring = true), STEP_TIMEOUT)
        assertFalse(exists(remove))
    }

    /** "I already know hiragana" asks first, and then has nothing left to offer. */
    @Test
    fun aKnownAlphabetIsMarkedOnceConfirmed() {
        val offer = hasText("I already know hiragana")
        tap(offer)
        waitFor(hasText("Cancel"), STEP_TIMEOUT)
        compose.onAllNodes(hasText("know", substring = true) and hasClickAction()).onLast().performClick()
        compose.waitUntil(STEP_TIMEOUT) { !exists(offer) }

        waitFor(hasText("I already know katakana"), STEP_TIMEOUT)
        assertEquals("katakana", state.settings.value?.study?.script)
    }

    /** Holding a card shows it over the page; letting go hides it, and nothing opens. */
    @Test
    fun holdingACardPeeksWithoutOpeningIt() {
        openPage("Cards")
        chooseLibraryScript("Kanji")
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

    private fun chooseLibraryScript(label: String) {
        compose.waitForIdle()
        val option = filterCapsule(label)
        waitFor(option, STEP_TIMEOUT)
        compose.onNode(option).performScrollTo().performClick()
    }

    /** Profile is both the parent and the selected destination for its two distinct detail pages. */
    private fun openPage(page: String) {
        if (page == "Exercises" || page == "Settings") {
            tap(hasText("Profile") and hasClickAction())
            waitFor(hasText("Study Days"), STEP_TIMEOUT)
            if (page == "Settings") tap(hasContentDescription("Settings"))
            else tap(hasText("Exercises") and hasClickAction())
        } else {
            tap(hasText(page) and hasClickAction() and SemanticsMatcher.keyIsDefined(SemanticsProperties.Selected))
        }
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
        try {
            node.performScrollTo()
        } catch (_: AssertionError) {
            // Tabs and toolbar actions have no scrollable parent. Clicking must still succeed.
        }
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
        const val MAX_STEPS = 220
        const val POLL_MILLIS = 200L
    }
}
