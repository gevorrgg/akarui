package app.akarui.android

import android.accessibilityservice.AccessibilityService
import android.graphics.Bitmap
import android.graphics.Rect
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.isImeVisible
import androidx.compose.runtime.SideEffect
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.protocol.*
import app.akarui.android.engine.EngineConnection
import app.akarui.android.ui.AkaruiApp
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.JsonPrimitive
import org.junit.*
import org.junit.Assert.*
import org.junit.runner.RunWith
import java.io.File

/** Fresh in-memory databases, including reading history. Screenshots contain only these test sessions. */
@RunWith(AndroidJUnit4::class)
class LearningDashboardTest {
    @get:Rule val compose = createComposeRule()
    private lateinit var learner: TestLearner
    private val state get() = learner.state
    @Volatile private var keyboardVisible = false
    private val exam = (hasText("Start Exam") or hasContentDescription("Start Exam")) and hasClickAction()

    @Before
    @OptIn(ExperimentalLayoutApi::class)
    fun start() {
        learner = TestLearner()
        compose.setContent {
            val hasKeyboard = WindowInsets.isImeVisible
            SideEffect { keyboardVisible = hasKeyboard }
            AkaruiApp(state)
        }
        waitFor(hasText("Quick Practice"))
    }

    @After
    fun close() = learner.close()

    @Test
    fun dashboardPinsAndCourseSettings() {
        assertFalse(exists(hasText("Hiragana") and hasClickAction()))
        assertFalse(exists(hasText("Kanji") and hasClickAction()))
        compose.onNodeWithTag("Study streak").assertTextEquals("0").assertHasClickAction()
        compose.onNodeWithText("Today").assertExists()
        assertFalse(exists(hasText("Study Days")))
        screenshot("learn")
        val initial = listOf("Characters", "Words", "Handwriting", "Listening")
        for (name in initial) waitFor(hasText(name))
        val bounds = initial.map { compose.onNodeWithText(it).getBoundsInRoot() }
        for (tile in bounds) {
            assertEquals((bounds.first().right - bounds.first().left).value, (tile.right - tile.left).value, 1f)
            assertEquals((bounds.first().bottom - bounds.first().top).value, (tile.bottom - tile.top).value, 1f)
        }
        assertEquals(bounds.first().top, bounds[1].top)
        assertEquals(bounds.first().left, bounds[2].left)
        assertTrue(bounds[2].top > bounds.first().bottom)
        tap("Edit")
        waitFor(hasContentDescription("Reorder Characters"))
        screenshot("pins", hasText("Edit Quick Practice"))
        tap(hasTestTag("Replace words"))
        waitFor(hasText("Replace Words"))
        assertFalse(exists(hasTestTag("Choose handwriting")))
        tap(hasTestTag("Choose difficult-characters"))
        tap("Done")
        waitForEditorToClose()
        waitFor(hasText("Difficult Characters"))
        assertFalse(exists(hasText("Words")))
        val custom = listOf("characters", "difficult-characters", "handwriting", "listening")
        assertEquals(custom, reopenedHome().quickPractice.map { it.id })
        tap("Edit")
        tap("Restore Defaults")
        tap("Cancel")
        waitForEditorToClose()
        assertEquals(custom, runBlocking { state.home() }.quickPractice.map { it.id })
        tap("Edit")
        tap("Restore Defaults")
        tap("Done")
        waitForEditorToClose()
        waitFor(hasText("Words"))
        assertEquals(initial, reopenedHome().quickPractice.map { it.name })
    }

    private fun reopenedHome(): HomeState = runBlocking {
        val assets = InstrumentationRegistry.getInstrumentation().targetContext.assets
        val (connection, home) = EngineConnection.start(assets, state.database.progress(), hasAudio = false)
        connection.close()
        EngineJson.decodeFromJsonElement(HomeState.serializer(), home)
    }

    @Test
    fun learningUsesTheProfileFromExerciseSettingsWithoutShowingAMenu() {
        val initial = runBlocking { state.home() }.profile
        assertEquals("Smart session", initial.name)
        assertFalse(exists(hasContentDescription("Learning Mode")))
        assertFalse(exists(hasText(initial.name)))
        val button = compose.onNodeWithText("Start Learning").getBoundsInRoot()
        val known = compose.onNodeWithText("I already know hiragana").getBoundsInRoot()
        assertEquals((button.left + button.right).value, (known.left + known.right).value, 2f)
        val custom = runBlocking {
            val saved = state.engine.send("profile.copy", arguments("id" to initial.id), SavedSessionType.serializer())
            state.engine.send("profile.activate", arguments("id" to initial.id))
            SessionType(saved.profile)
        }
        if (exists(hasContentDescription("Exercises"))) tap(hasContentDescription("Exercises")) else tap("Exercises")
        tap(hasContentDescription("Exercise Settings"))
        tap(hasContentDescription("Start Learning uses, " + initial.name))
        tap(custom.name)
        waitFor(hasContentDescription("Start Learning uses, " + custom.name))
        assertEquals(custom.id, reopenedHome().profile.id)
        tap("Learn")
        waitFor(hasText("Start Learning"))
        assertFalse(exists(hasText(custom.name)))
        tap("Characters")
        waitFor(hasContentDescription("End the session"))
        tap(hasContentDescription("End the session"))
        waitFor(hasText("Quick Practice"))
        assertEquals(custom.id, reopenedHome().profile.id)
        tap("Start Learning")
        waitFor(hasText("New hiragana"))
    }

    @Test
    fun dragChangesPinOrderWithoutChangingLikes() {
        val originalExercises = runBlocking { state.engine.send("exercises") }
        tap("Edit")
        val handle = hasContentDescription("Reorder Words")
        waitFor(handle)
        compose.onNode(handle).performTouchInput {
            swipe(center, Offset(center.x, center.y + height * 1.2f), 450L)
        }
        tap("Done")
        waitForEditorToClose()
        val pinned = reopenedHome().quickPractice.map { it.id }
        assertEquals(listOf("characters", "handwriting", "words", "listening"), pinned)
        assertEquals(originalExercises, runBlocking { state.engine.send("exercises") })
    }

    @Test
    fun guidedThenBlankWritingKeepsHelpOutOfTheBlankAttempt() {
        tap("Start Learning")
        waitFor(hasText("New hiragana"))
        waitFor(hasText("0 / ", substring = true))
        screenshot("new-hiragana")
        tap("Got it")
        val pad = hasContentDescription("Writing pad")
        waitFor(pad)
        waitFor(hasText("1 / ", substring = true))
        waitFor(hasText("Hint"))
        screenshot("guided")
        tap("I don't know")
        waitFor(hasText("2 / ", substring = true))
        tap("Continue")
        waitFor(hasText("2 / ", substring = true))
        waitFor(hasText("Check"))
        compose.onNodeWithText("Hint").assertIsEnabled()
        val paper = compose.onNode(pad).getBoundsInRoot()
        assertEquals((paper.right - paper.left).value, (paper.bottom - paper.top).value, 1f)
        screenshot("blank")
        compose.onNode(pad).performTouchInput { swipe(Offset(width * .2f, height * .5f), Offset(width * .8f, height * .5f), 250L) }
        compose.onNodeWithText("Undo").assertIsEnabled().performClick()
        compose.onNodeWithText("Check").assertIsNotEnabled()
        tap("I don't know")
        tap("Continue")
        waitFor(hasText("3 / ", substring = true))
        waitFor(hasText("Which sound is this?"))
        screenshot("choice")
        tap("I don't know")
        tap("Continue")
        waitFor(hasText("Got it"))
        waitFor(hasText("4 / ", substring = true))
        tap(hasContentDescription("End the session"))
        // Introduction checks do not count as graded answers and need no completion summary.
        waitFor(hasText("Continue Learning"))
        screenshot("returning")
    }

    @Test
    fun streakOpensCalendarAndSystemBackRetracesTabsAndPractice() {
        fun back() {
            compose.waitForIdle()
            assertTrue(InstrumentationRegistry.getInstrumentation().uiAutomation.performGlobalAction(AccessibilityService.GLOBAL_ACTION_BACK))
        }

        tap(hasTestTag("Study streak"))
        waitFor(hasText("Study Days"))
        compose.waitForIdle()
        compose.onNodeWithText("Study Days").assertIsDisplayed()
        back()
        waitFor(hasText("Quick Practice"))
        tap("Cards")
        waitFor(hasText("Basic"))
        tap(hasContentDescription("Search"))
        waitFor(hasSetTextAction())
        compose.onNode(hasSetTextAction()).performTextReplacement("日")
        compose.onNode(hasSetTextAction()).performImeAction()
        val filteredTile = hasContentDescription("日, ", substring = true)
        waitFor(filteredTile)
        // Android consumes Back for a closing IME before the Activity gets a chance to navigate.
        compose.waitUntil(10_000) { !keyboardVisible && !exists(hasSetTextAction()) }
        tap("Settings")
        waitFor(hasText("Theme"))
        back()
        waitFor(hasTestTag("Cards header"))
        compose.onNode(hasText("Cards") and hasClickAction()).assertIsSelected()
        waitFor(filteredTile)
        back()
        waitFor(hasText("Quick Practice"))
        tap("Start Learning")
        waitFor(hasText("Got it"))
        back()
        waitFor(hasText("Quick Practice"))
    }

    @Test
    fun wordPracticeOpensAWordAndReturnsToTheDashboard() {
        runBlocking {
            state.engine.send("kana.mark-known", arguments("script" to "hiragana"))
            state.changeSetting("study", "script", JsonPrimitive("hiragana"))
            state.reloadAfterProgressChange()
        }
        waitFor(hasText("Continue Learning"))
        tap("Words")
        waitFor(hasText("New word"))
        assertFalse(exists(hasText("New hiragana")))
        screenshot("word")
        tap("Got it")
        tap("I don't know")
        tap("Continue")
        tap(hasContentDescription("End the session"))
        waitFor(hasText("Review missed words"))
        screenshot("word-results")
        tap("Done")
        waitFor(hasText("Quick Practice"))
    }

    @Test
    fun examTracksEligibleCardsEvenWhenGlobalSearchFindsAnotherScript() {
        tap("Cards")
        waitFor(hasText("Basic"))
        waitFor(exam and isEnabled())
        val title = compose.onNode(hasText("Cards") and !hasClickAction()).getBoundsInRoot()
        val count = compose.onNode(hasText(" learned", substring = true)).getBoundsInRoot()
        val start = compose.onNode(exam).getBoundsInRoot()
        val search = hasContentDescription("Search")
        val glass = compose.onNode(search).getBoundsInRoot()
        assertTrue(start.right <= title.left && title.right <= glass.left)
        assertEquals((title.left + title.right).value, (count.left + count.right).value, 2f)
        assertTrue(count.top >= start.bottom)
        tap(search)
        waitFor(hasSetTextAction())
        compose.onNode(hasSetTextAction()).performTextReplacement("日")
        waitFor(hasContentDescription("日, ", substring = true))
        compose.onNode(exam).assertIsNotEnabled()
        screenshot("cards-search")
        tap(hasContentDescription("Clear the search"))
        waitFor(hasText("Basic"))
        waitFor(exam and isEnabled())
        val filter = hasContentDescription("Show")
        if (exists(filter)) tap(filter)
        tap("Strong")
        waitFor(exam and !isEnabled())
        assertFalse(exists(hasText("Begin Exam")))
    }

    @Test
    fun oneQuestionExamRetakeAndLastScoreDoNotTeachTheCards() {
        tap("Cards")
        waitFor(hasText("Basic"))
        screenshot("cards")
        tap(exam and isEnabled())
        tap("Recognition")
        tap("Custom")
        waitFor(hasSetTextAction())
        compose.onNode(hasSetTextAction()).performTextReplacement("1")
        compose.onNode(hasSetTextAction()).performImeAction()
        screenshot("exam-setup", hasText("Begin Exam"))
        tap("Begin Exam")
        waitFor(hasText("0 / 1"))
        val flag = hasContentDescription("Mark as difficult")
        val bookmark = hasContentDescription("Save")
        assertFalse(exists(flag) || exists(bookmark))
        screenshot("exam-question")
        tap("I don't know")
        waitFor(flag and isOff())
        tap(bookmark)
        waitFor(bookmark and isOn())
        tap("Continue")
        waitFor(hasText("Exam results · 0%"))
        waitFor(hasText("Your answer: No answer"))
        screenshot("exam-results")
        tap("Retake Exam")
        waitFor(hasText("0 / 1"))
        tap("I don't know")
        tap("Continue")
        waitFor(hasText("0 pp"))
        tap("Done")
        waitFor(hasText("Last exam: 0%"))
        screenshot("cards-last-exam")
        assertFalse(runBlocking { state.home() }.hasStarted)
        tap("Progress")
        waitFor(hasText("Exam history"))
        screenshot("progress")
        compose.onNodeWithText("Exam history").performScrollTo()
        screenshot("exam-history")
    }

    private fun waitForEditorToClose() = compose.waitUntil(15_000) {
        !exists(hasText("Edit Quick Practice")) && exists(hasText("Quick Practice"))
    }

    private fun screenshot(name: String, inside: SemanticsMatcher? = null) {
        compose.waitForIdle()
        val root = if (inside == null) isRoot() else isRoot() and hasAnyDescendant(inside)
        compose.onAllNodes(root).onLast().saveLearningScreenshot(name, isModal = inside != null)
    }

    private fun tap(label: String) = tap(hasText(label) and hasClickAction())

    private fun tap(matcher: SemanticsMatcher) {
        waitFor(matcher)
        val node = compose.onAllNodes(matcher).onLast()
        try {
            node.performScrollTo()
        } catch (_: AssertionError) {
            // Tabs and toolbar actions have no scrollable parent. Clicking must still succeed.
        }
        node.performClick()
    }

    private fun waitFor(matcher: SemanticsMatcher) {
        try {
            compose.waitUntil(25_000) { exists(matcher) }
        } catch (timeout: ComposeTimeoutException) {
            val tree = runCatching { compose.onAllNodes(isRoot()).onLast().printToString() }.getOrNull()
            throw AssertionError("Missing $matcher; keyboard=$keyboardVisible. UI:\n${tree?.take(5000)}", timeout)
        }
    }

    private fun exists(matcher: SemanticsMatcher) = compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty()
}

internal fun SemanticsNodeInteraction.saveLearningScreenshot(name: String, isModal: Boolean = false) {
    val directory = InstrumentationRegistry.getInstrumentation().targetContext.getExternalFilesDir(null) ?: return
    val bitmap = if (isModal) {
        assertExists()
        captureActiveLearningSheet()
    } else {
        captureToImage().asAndroidBitmap()
    }
    File(directory, "learning-$name.png").outputStream().use { bitmap.compress(Bitmap.CompressFormat.PNG, 100, it) }
}

/** Compose captures the activity behind a bottom sheet. Capture only the active test app's bounds. */
private fun captureActiveLearningSheet(): Bitmap {
    val instrumentation = InstrumentationRegistry.getInstrumentation()
    val automation = instrumentation.uiAutomation
    val app = instrumentation.targetContext.packageName
    // On first use the accessibility connection can lag the Compose idle signal.
    val deadline = android.os.SystemClock.uptimeMillis() + 5_000
    var active = automation.rootInActiveWindow
    while (active == null && android.os.SystemClock.uptimeMillis() < deadline) {
        android.os.SystemClock.sleep(50)
        active = automation.rootInActiveWindow
    }
    val root = checkNotNull(active) { "No active test window" }
    check(root.packageName?.toString() == app) { "Akarui must be in the foreground" }

    val bounds = Rect().also { root.getBoundsInScreen(it) }
    val image = checkNotNull(automation.takeScreenshot())
    check(automation.rootInActiveWindow?.windowId == root.windowId) { "The active window changed during capture" }
    check(bounds.intersect(0, 0, image.width, image.height)) { "The test window is not visible" }
    return Bitmap.createBitmap(image, bounds.left, bounds.top, bounds.width(), bounds.height())
}
