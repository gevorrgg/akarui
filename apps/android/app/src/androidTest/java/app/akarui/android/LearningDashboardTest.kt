package app.akarui.android

import android.accessibilityservice.AccessibilityService
import android.graphics.Bitmap
import android.graphics.Rect
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.isImeVisible
import androidx.compose.runtime.SideEffect
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.unit.height
import androidx.compose.ui.unit.width
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.protocol.*
import app.akarui.android.engine.EngineConnection
import app.akarui.android.ui.AkaruiApp
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.JsonPrimitive
import org.json.JSONObject
import org.junit.*
import org.junit.Assert.*
import org.junit.runner.RunWith
import java.io.File
import java.time.LocalDate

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
    fun todayStaysAtTheBottomWhenLessonActionsDisappear() {
        val title = compose.onNodeWithTag("Learn lesson title")
        val practice = compose.onNodeWithText("Quick Practice")
        val titleTop = title.getUnclippedBoundsInRoot().top
        val today = compose.onNodeWithTag("Daily goal")
        val practiceToGoal = today.getUnclippedBoundsInRoot().top - practice.getUnclippedBoundsInRoot().top

        fun checkDashboard(name: String, symbol: String) {
            compose.onNodeWithTag("Learn lesson symbol").assertTextEquals(symbol).performScrollTo().assertIsDisplayed()
            val goalOffset = today.getUnclippedBoundsInRoot().top - practice.getUnclippedBoundsInRoot().top
            assertEquals("$name: Quick Practice moved away from Today", practiceToGoal.value, goalOffset.value, 1f)
            assertEquals("$name: lesson title moved", titleTop.value, title.getUnclippedBoundsInRoot().top.value, 1f)
            today.performScrollTo().assertIsDisplayed()
            compose.onNodeWithText("Today").assertIsDisplayed()
            val viewport = compose.onNodeWithTag("Learn viewport").getBoundsInRoot()
            val gap = viewport.bottom - today.getBoundsInRoot().bottom
            assertTrue("$name: unused space below Today: $gap", gap.value in -0.5f..22.5f)
            screenshot(name)
        }

        compose.onNodeWithText("Start Learning").assertHasClickAction()
        checkDashboard("first-lesson", "あ")
        runBlocking {
            for (script in listOf("hiragana", "katakana")) {
                state.engine.send("kana.mark-known", arguments("script" to script))
            }
            for (symbol in listOf("日", "月", "山", "川")) {
                state.engine.send("character.mark-known", arguments("symbol" to symbol))
            }
            state.reloadAfterProgressChange()
        }
        waitFor(hasText("Words · Mountains and valleys"))
        compose.onNodeWithText("Continue Learning").assertHasClickAction()
        checkDashboard("word-lesson", "山川")

        val emptyProfile = runBlocking {
            state.changeSetting("study", "newPerDay", JsonPrimitive(0))
            state.engine.send("profile.save", arguments("profile" to arguments(
                "id" to "smart", "source" to "custom", "customSymbols" to "",
            )))
            state.reloadAfterProgressChange()
            state.home()
        }
        assertFalse(emptyProfile.canStartSession)
        waitFor(hasText(emptyProfile.sessionText.ifEmpty { emptyProfile.workText }))
        waitFor(hasTestTag("Learn lesson symbol") and hasText("一"))
        compose.onNodeWithText("Continue Learning").assertDoesNotExist()
        compose.onNodeWithText("Start Learning").assertDoesNotExist()
        checkDashboard("no-practice", "一")
    }

    @Test
    fun reachingTheDailyGoalKeepsTheSameCourseAction() {
        val next = runBlocking {
            state.engine.send("kana.mark-known", arguments("script" to "hiragana"))
            state.changeSetting("study", "questionsPerDay", JsonPrimitive(20))
            val backup = state.engine.send("backup.export", arguments(), BackupExport.serializer())
            val snapshot = JSONObject(backup.text)
            val today = JSONObject().put("answerCount", 20).put("correctCount", 20)
                .put("activeMilliseconds", 60_000).put("introducedCount", 0)
                .put("introducedWordCount", 0).put("learnedCount", 0)
            snapshot.getJSONObject("general").getJSONObject("days").put(LocalDate.now().toString(), today)
            state.engine.send("backup.import", arguments("text" to snapshot.toString()))
            state.reloadAfterImport()
            state.home()
        }
        assertTrue(next.hasReachedLimit && next.canStartSession)
        assertEquals("ア", next.nextSymbol)
        waitFor(hasText(next.limitText))
        compose.onNodeWithText("Extra Practice").assertDoesNotExist()
        screenshot("daily-goal")
        tap("Continue Learning")
        waitFor(hasText("New katakana"))
    }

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
        waitFor(hasTestTag("Replace characters"))
        compose.onNodeWithText("Restore Defaults").assertIsNotEnabled()
        val editor = initial.map { compose.onNodeWithTag("Replace " + it.lowercase()).getBoundsInRoot() }
        assertEquals(editor[0].top, editor[1].top)
        assertEquals(editor[0].left, editor[2].left)
        assertEquals(editor[2].top, editor[3].top)
        screenshot("pins", hasText("Edit Quick Practice"))
        tap(hasTestTag("Replace words"))
        waitFor(hasTestTag("Choose words"))
        compose.onNodeWithTag("Choose words").assertIsSelected()
        assertFalse(exists(hasTestTag("Choose characters")))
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
        tap("Profile")
        tap("Exercises")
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
        val handle = hasTestTag("Replace words")
        waitFor(handle)
        compose.onNode(handle).performTouchInput {
            down(center)
            advanceEventTime(viewConfiguration.longPressTimeoutMillis + 100L)
            moveTo(Offset(center.x - width * 1.05f, center.y + height * 1.1f), 100L)
            up()
        }
        tap("Done")
        waitForEditorToClose()
        val pinned = reopenedHome().quickPractice.map { it.id }
        assertEquals(listOf("characters", "handwriting", "words", "listening"), pinned)
        assertEquals(originalExercises, runBlocking { state.engine.send("exercises") })
    }

    @Test
    fun accessibilityMoveCanReachEitherDiagonalAndRestoreOnlyChangesTheDraft() {
        val original = reopenedHome().quickPractice.map { it.id }
        tap("Edit")
        val tile = compose.onNodeWithTag("Replace characters")
        waitFor(hasTestTag("Practice editor grid"))
        val actions = tile.fetchSemanticsNode().config[SemanticsActions.CustomActions]
        assertEquals(3, actions.size)
        compose.runOnIdle { assertTrue(actions.single { it.label == "Move to position 4" }.action()) }
        compose.waitForIdle()
        tile.assert(SemanticsMatcher.expectValue(SemanticsProperties.StateDescription, "Position 4 of 4"))
        compose.onNodeWithTag("Choose characters").assertDoesNotExist()
        assertEquals(original, runBlocking { state.home().quickPractice.map { it.id } })
        tap("Restore Defaults")
        tile.assert(SemanticsMatcher.expectValue(SemanticsProperties.StateDescription, "Position 1 of 4"))
        compose.onNodeWithText("Restore Defaults").assertIsNotEnabled()
        // Switch the real sheet window out of touch mode before requesting keyboard focus.
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(android.view.KeyEvent.KEYCODE_TAB)
        tile.performSemanticsAction(SemanticsActions.RequestFocus).assertIsFocused()
        tile.performKeyInput { withKeyDown(Key.CtrlLeft) { pressKey(Key.DirectionDown) } }
        tile.assert(SemanticsMatcher.expectValue(SemanticsProperties.StateDescription, "Position 3 of 4"))
        tap("Cancel")
        waitForEditorToClose()
        assertEquals(original, runBlocking { state.home().quickPractice.map { it.id } })
    }

    @Test
    fun everyReplacementMenuContainsOnlyAvailableNamesAndOneCurrentChoice() {
        val library = runBlocking { state.home() }.quickPracticeLibrary
        tap("Edit")
        val menu = hasTestTag("Replacement choices")
        for (pin in library.pinned) {
            tap(hasTestTag("Replace " + pin.id))
            waitFor(menu)
            val expected = library.choices.filter { choice ->
                choice.id == pin.id || (choice.available && library.pinned.none { it.id == choice.id })
            }
            val rows = compose.onAllNodes(hasClickAction() and hasAnyAncestor(menu)).fetchSemanticsNodes()
            assertEquals(expected.map { it.name }, rows.map { it.config[SemanticsProperties.Text].single().text })
            assertEquals(1, rows.count { it.config[SemanticsProperties.Selected] })
            compose.onNodeWithTag("Choose " + pin.id).assertIsSelected()
            if (pin.id == "words") screenshot("pin-choices", menu)
            compose.onNodeWithTag("Choose " + expected.last().id).performScrollTo().assertIsDisplayed()
            tap(hasTestTag("Choose " + pin.id))
            compose.waitUntil(5_000) { !exists(menu) }
        }
        compose.onNodeWithText("Restore Defaults").assertIsNotEnabled()
        tap(hasTestTag("Replace " + library.pinned.last().id))
        tap(hasTestTag("Choose saved-characters"))
        compose.waitUntil(5_000) { !exists(menu) }
        val replacement = compose.onNodeWithTag("Replace saved-characters")
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(android.view.KeyEvent.KEYCODE_TAB)
        replacement.performSemanticsAction(SemanticsActions.RequestFocus).assertIsFocused()
        screenshot("pin-focus", hasTestTag("Practice editor grid"))
        tap("Cancel")
        waitForEditorToClose()
    }

    @Test
    fun cancellingTheMenuPreservesTheGridAndBackCancelsTheDraft() {
        val original = reopenedHome().quickPractice.map { it.id }
        tap("Edit")
        tap(hasTestTag("Replace characters"))
        tap(hasTestTag("Choose saved-words"))
        tap(hasTestTag("Replace words"))
        waitFor(hasTestTag("Choose words"))
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(android.view.KeyEvent.KEYCODE_BACK)
        waitFor(hasTestTag("Replace saved-words"))
        compose.onNodeWithTag("Choose words").assertDoesNotExist()
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(android.view.KeyEvent.KEYCODE_BACK)
        waitForEditorToClose()
        assertEquals(original, reopenedHome().quickPractice.map { it.id })
    }

    @Test
    fun guidedThenBlankWritingKeepsHelpOutOfTheBlankAttempt() {
        val start = compose.onNodeWithText("Start Learning").getBoundsInRoot()
        assertTrue(start.width.value <= 241f)
        assertTrue(start.height.value >= 47.5f)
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
        val resume = compose.onNodeWithText("Continue Learning").getBoundsInRoot()
        assertTrue(resume.width > start.width)
        assertTrue(resume.height.value >= 55.5f)
        assertEquals((start.left + start.right).value, (resume.left + resume.right).value, 2f)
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
        tap("Profile")
        tap(hasContentDescription("Settings"))
        waitFor(hasText("Theme"))
        back()
        waitFor(hasTestTag("Profile header"))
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
        waitFor(hasTestTag("Introduction check"))
        tap("I don't know")
        tap("Continue")
        // A missed ungraded check brings the same card back, without counting a review.
        waitFor(hasText("New word"))
        for (step in 1..48) {
            val card = hasText("Got it")
            val check = hasTestTag("Introduction check")
            val practice = hasTestTag("Practice question")
            waitFor(card or check or practice)
            if (exists(practice)) break
            if (exists(card)) tap("Got it") else {
                tap("I don't know")
                tap("Continue")
            }
        }
        waitFor(hasTestTag("Practice question"))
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
        tap("Profile")
        waitFor(hasText("Study Days"))
        assertFalse(exists(hasText("Exam history")))
        screenshot("profile-after-exam")
        tap("Cards")
        waitFor(hasText("Last exam: 0%"))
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

internal fun SemanticsNodeInteraction.saveLearningScreenshot(name: String, isModal: Boolean = false, appBounds: Rect? = null) {
    val directory = InstrumentationRegistry.getInstrumentation().targetContext.getExternalFilesDir(null) ?: return
    val bitmap = if (isModal) {
        assertExists()
        captureActiveLearningSheet(appBounds)
    } else {
        captureToImage().asAndroidBitmap()
    }
    File(directory, "learning-$name.png").outputStream().use { bitmap.compress(Bitmap.CompressFormat.PNG, 100, it) }
}

/** A dropdown takes focus in a small popup. Remember the full test window before opening it. */
internal fun learningWindowBounds(): Rect = Rect().also { activeLearningWindow().getBoundsInScreen(it) }

private fun activeLearningWindow(): android.view.accessibility.AccessibilityNodeInfo {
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
    return root
}

/** Compose captures the activity behind a bottom sheet. Capture only the active test app's bounds. */
private fun captureActiveLearningSheet(appBounds: Rect?): Bitmap {
    val automation = InstrumentationRegistry.getInstrumentation().uiAutomation
    val root = activeLearningWindow()
    val bounds = appBounds ?: Rect().also { root.getBoundsInScreen(it) }
    val image = checkNotNull(automation.takeScreenshot())
    check(automation.rootInActiveWindow?.windowId == root.windowId) { "The active window changed during capture" }
    check(bounds.intersect(0, 0, image.width, image.height)) { "The test window is not visible" }
    return Bitmap.createBitmap(image, bounds.left, bounds.top, bounds.width(), bounds.height())
}
