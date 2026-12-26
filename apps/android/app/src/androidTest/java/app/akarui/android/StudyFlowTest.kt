package app.akarui.android

import android.accessibilityservice.AccessibilityService
import android.os.SystemClock
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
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
        val titles = when {
            sidebar -> listOf("Learn", "Lessons", "Cards", "Exercises", "Reading", "Progress", "Settings")
            exists(destination("Reading")) -> listOf("Learn", "Cards", "Lessons", "Reading", "Exercises", "Progress", "Settings")
            else -> listOf("Learn", "Cards", "Lessons", "Progress", "Settings")
        }
        val positions = titles.map { title ->
            val bounds = compose.onNode(destination(title)).getBoundsInRoot()
            if (sidebar) bounds.top else bounds.left
        }
        assertTrue("Unexpected navigation order: $positions", positions.zipWithNext().all { (first, second) -> first < second })

        val shows = listOf(
            "Lessons" to hasContentDescription("New lesson"),
            "Cards" to (hasText("Start Exam") or hasContentDescription("Start Exam")),
            "Reading" to hasText("Quick Reading"),
            "Exercises" to hasText("Sessions"),
            "Progress" to hasText("Study Days"),
            "Settings" to hasText("Theme"),
            "Learn" to hasText("Start Learning"),
        )

        for ((page, content) in shows) {
            if (page in titles) compose.onNode(destination(page)).performClick() else openPage(page)
            waitFor(content, READING_TIMEOUT)
            if (page == "Lessons") waitFor(hasText("あいう"), STEP_TIMEOUT)
            if (page == "Cards") waitFor(hasText("Basic"), STEP_TIMEOUT)
            compose.waitForIdle()
            // Reading and Exercises open from Learn on phones and keep Learn selected.
            val selected = if (page in titles) page else "Learn"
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

    /** Browsing a different script is shared by the two libraries, never by Start Learning. */
    @Test
    fun cardsKeepKanaInRowsAndLessonsFollowTheBrowsedScript() {
        val studyScript = state.settings.value!!.study.script
        val originalScript = state.libraryScript

        fun tile(symbol: String) = hasContentDescription("$symbol, ", substring = true)

        fun scriptControl() = if (exists(hasContentDescription("Script"))) {
            hasContentDescription("Script")
        } else {
            hasText("Kanji") and hasClickAction()
        }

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
            chart.performScrollToIndex(0)

            openPage("Lessons")
            waitFor(hasText("あいう"), STEP_TIMEOUT)
            waitFor(hasContentDescription("New lesson"), STEP_TIMEOUT)
            compose.onRoot().saveLearningScreenshot("hiragana-lessons")
            fun assertCentredPickers() {
                val line = compose.onNodeWithTag("Lesson pickers").getBoundsInRoot()
                val scripts = compose.onNodeWithTag("Lesson script").getBoundsInRoot()
                val levels = compose.onNodeWithTag("Lesson level").getBoundsInRoot()
                val count = compose.onAllNodes(hasText(" learned", substring = true)).onFirst().getBoundsInRoot()
                val centre = (line.left + line.right).value / 2
                val required = (scripts.right - scripts.left) + 12.dp + (levels.right - levels.left)
                if (required <= line.right - line.left) {
                    assertEquals(scripts.top.value, levels.top.value, 1f)
                    assertEquals(centre, (scripts.left + levels.right).value / 2, 1f)
                    assertEquals(12f, (levels.left - scripts.right).value, 1f)
                } else {
                    assertEquals(centre, (scripts.left + scripts.right).value / 2, 1f)
                    assertEquals(centre, (levels.left + levels.right).value / 2, 1f)
                    assertEquals(12f, (levels.top - scripts.bottom).value, 1f)
                }
                assertEquals(centre, (count.left + count.right).value / 2, 1f)
                assertTrue(count.top >= levels.bottom)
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
            waitFor(hasText("キャ"), STEP_TIMEOUT)
            waitFor(hasText("Kya + Gya"), STEP_TIMEOUT)
            assertFalse(exists(hasText("きゃ")))

            openPage("Cards")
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
        tap(hasText("Read") and hasClickAction())
        waitFor(hasContentDescription("Text options"), READING_TIMEOUT)
        waitFor(hasContentDescription("Mark as read"), STEP_TIMEOUT)
        compose.onRoot().saveLearningScreenshot("reader")
        tap(hasContentDescription("Back to Reading"))
        waitFor(hasText("Quick Reading"), STEP_TIMEOUT)
    }

    /** Settings holds the app's own settings; what sessions ask is on Exercises, and only there. */
    @Test
    fun settingsAndExercisesEachHoldTheirOwnSettings() {
        openPage("Settings")
        waitFor(hasText("Theme"), STEP_TIMEOUT)
        waitFor(hasText(String.format("Recommended: %.1f×", 0.9)), STEP_TIMEOUT)
        waitFor(hasText("Recommended: 1"), STEP_TIMEOUT)
        assertFalse(exists(hasText("New characters a day")))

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
        // Only a character that has been met can be marked. The next automatic session can start
        // with a word or a different character, so study the exact card we intend to mark.
        openPage("Cards")
        chooseLibraryScript("Kanji")
        val symbol = "日"
        val tile = hasContentDescription("$symbol, ", substring = true)
        waitFor(tile, READING_TIMEOUT)
        if (exists(hasContentDescription("$symbol, not studied yet"))) {
            tap(tile)
            tap(hasText("Study it now"))
            tap(hasText("Got it"))
            tap(hasContentDescription("End the session"))
            waitFor(hasText("Start Exam") or hasContentDescription("Start Exam"), STEP_TIMEOUT)
        }
        waitFor(tile and hasContentDescription("% strong", substring = true), READING_TIMEOUT)
        tap(tile)
        val repeatSwitch = hasContentDescription("Repeat more often")
        tap(repeatSwitch)
        waitFor(repeatSwitch and isOn(), STEP_TIMEOUT)
        InstrumentationRegistry.getInstrumentation().uiAutomation.performGlobalAction(AccessibilityService.GLOBAL_ACTION_BACK)

        openPage("Exercises")
        tap(hasText("Difficult cards") and hasClickAction())
        waitFor(hasText("Practise these now"), STEP_TIMEOUT)
        tap(hasContentDescription("Remove: $symbol"))
        waitFor(hasText("No cards yet.", substring = true), STEP_TIMEOUT)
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

    /** The library starts on the study script, with a menu on phones and joined buttons on tablets. */
    private fun chooseLibraryScript(label: String) {
        compose.waitForIdle()
        val menu = hasContentDescription("Script")
        waitFor(menu or (hasText("Kanji") and hasClickAction()), STEP_TIMEOUT)
        if (exists(menu and hasText(label))) return
        if (exists(menu)) tap(menu)
        tap(hasText(label) and hasClickAction())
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
