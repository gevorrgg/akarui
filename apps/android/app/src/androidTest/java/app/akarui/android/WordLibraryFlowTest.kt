package app.akarui.android

import androidx.compose.runtime.CompositionLocalProvider
import android.view.KeyEvent
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.unit.Density
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.protocol.*
import app.akarui.android.ui.AkaruiApp
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Drives the bundled engine and native UI with an isolated, in-memory learner and reading history. */
@RunWith(AndroidJUnit4::class)
class WordLibraryFlowTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private val state get() = learner.state
    private val books = hasContentDescription("Show Saved")
    private val exam = (hasText("Start Exam") or hasContentDescription("Start Exam")) and hasClickAction()

    @After fun close() = learner.close()

    @Test fun dashboardLaunchesTheSameWordAndLessonShownInItsPreview() {
        val preview = runBlocking {
            for (symbol in "あいうえお") {
                state.engine.send("character.mark-known", arguments("symbol" to symbol.toString()))
            }
            state.reloadAfterProgressChange()
            state.home()
        }
        assertEquals("word:いいえ", preview.nextWordId)
        start()
        waitFor(hasText(preview.lessonName))
        screenshot("learn-words")
        tap(preview.nextSymbol)
        waitFor(hasText("Learning progress"))
        back()
        tap("Continue Learning")
        waitFor(hasText("New word"))
        waitFor(hasText(preview.nextSymbol))
        tap("Got it")
        waitFor(hasTestTag("Introduction check"))
        tap("I don't know")
        tap("Continue")
        waitFor(hasText("New word"))
        waitFor(hasText(preview.nextSymbol))
        back()
        waitFor(hasText("Quick Practice"))
        tap("Lessons")
        waitFor(hasText("First words"))
        screenshot("path-words")
        tap("First words")
        waitFor(hasContentDescription("Save: いいえ"))
        tap("Cards")
        chooseScript("Katakana")
        waitFor(hasContentDescription("ア, ", substring = true))
        tap("Lessons")
        waitFor(hasContentDescription("Save: いいえ"))
        back()
        chooseScript("Katakana")
        waitFor(hasText("アイウ"))
        assertEquals("hiragana", state.settings.value?.study?.script)
    }

    @Test fun largeTypeKeepsTheAccessiblePeekAndEditorActionsReachable() {
        state.launchPage = "Cards"
        state.libraryScript = "words"
        compose.setContent {
            val density = LocalDensity.current
            CompositionLocalProvider(LocalDensity provides Density(density.density, fontScale = 1.8f)) {
                AkaruiApp(state)
            }
        }
        val word = hasText("ようこそ") and hasClickAction()
        waitFor(word)
        val row = compose.onNode(word)
        row.assertIsDisplayed()
        assertEquals("Open word", row.fetchSemanticsNode().config[SemanticsActions.OnClick].label)
        row.performTouchInput { down(center); advanceEventTime(510) }
        waitFor(hasTestTag("Word peek"))
        compose.onNodeWithText("Open full card").assertDoesNotExist()
        compose.onNodeWithContentDescription("Close preview").assertDoesNotExist()
        screenshot("large-peek")
        row.performTouchInput { cancel() }
        compose.waitUntil(10_000) { !exists(hasTestTag("Held preview")) }
        assertFalse(exists(hasText("Learning progress")))
        tap("Lessons")
        chooseScript("Words")
        waitFor(hasText("Greetings"))
        compose.onNodeWithText("Greetings").assert(SemanticsMatcher.keyIsDefined(SemanticsProperties.Heading))
        tap(hasContentDescription("New lesson"))
        waitFor(hasTestTag("Word lesson draft"))
        compose.onNodeWithText("Cancel").assertIsDisplayed()
        compose.onNodeWithText("Save").assertIsDisplayed()
        screenshot("large-editor", hasTestTag("Word lesson draft"))
        back()
        compose.waitUntil(10_000) { !exists(hasTestTag("Word lesson draft")) }
        tap("Learn")
        waitFor(hasText("Quick Practice"))
        compose.onNodeWithText("Edit").performScrollTo().performClick()
        waitFor(hasTestTag("Practice editor grid"))
        val top = compose.onNodeWithTag("Replace characters").getBoundsInRoot()
        val second = compose.onNodeWithTag("Replace words").getBoundsInRoot()
        assertEquals(top.left, second.left)
        assertTrue(second.top > top.bottom)
        compose.onNodeWithText("Done").performScrollTo().assertIsDisplayed()
        screenshot("large-pins", hasTestTag("Practice editor grid"))
        tap("Cancel")
        compose.waitUntil(10_000) { !exists(hasTestTag("Practice editor grid")) }
    }

    @Test fun characterShelvesStaySelectableBesideWordsAndSaved() {
        state.useDeviceDarkMode(true)
        start()
        tap("Cards")
        waitFor(hasContentDescription("あ, ", substring = true))
        screenshot("cards-hiragana")
        chooseScript("Katakana")
        waitFor(hasContentDescription("ア, ", substring = true))
        screenshot("cards-katakana")
        chooseScript("Kanji")
        waitFor(hasContentDescription("一, ", substring = true))
        screenshot("cards-kanji")
        chooseScript("Words")
        waitFor(hasContentDescription("Next words"))
        tap(hasContentDescription("Next words"))
        waitFor(hasContentDescription("Previous words") and isEnabled())
        tap(hasContentDescription("Previous words"))
        waitFor(hasContentDescription("Previous words") and !isEnabled())
        screenshot("words-dark")
        chooseScript("Hiragana")
        waitFor(hasContentDescription("あ, ", substring = true))
        compose.onNode(books).assertIsOff()
    }

    @Test fun savedIsAnInlineFilterAndSystemBackRestoresTheExactWordSearch() {
        val bookmarks = listOf("日本", "美しい", "図書館", "ありがとう", "食べる")
        runBlocking {
            for (text in bookmarks) setMark(text, "saved")
            setMark("美しい", "difficult")
        }
        start()
        tap("Cards")
        chooseScript("Words")
        waitFor(hasContentDescription("Next words"))
        screenshot("words")
        tap(books)
        waitFor(hasContentDescription("Save: 美しい") and isOn())
        compose.onNode(books).assertIsOn()
        compose.onNodeWithText("Collections").assertDoesNotExist()
        val saved = compose.onNodeWithTag("Saved filter", useUnmergedTree = true).getBoundsInRoot()
        val filters = compose.onNodeWithTag("Show control", useUnmergedTree = true).getBoundsInRoot()
        assertEquals(filters.top.value, saved.top.value, 1f)
        assertEquals(filters.bottom.value, saved.bottom.value, 1f)
        screenshot("saved-words")
        chooseStatus("Learning")
        waitFor(hasText("No saved words", substring = true))
        compose.onNode(books).assertIsOn()
        chooseStatus("Not started")
        waitFor(hasContentDescription("Save: 美しい") and isOn())
        chooseScript("Katakana")
        waitFor(hasText("No saved characters", substring = true))
        compose.onNode(exam).assertIsNotEnabled()
        screenshot("empty-saved")
        chooseScript("Words")
        waitFor(hasContentDescription("Save: 美しい"))
        tap(hasContentDescription("Search"))
        waitFor(hasSetTextAction() and isFocused())
        compose.onNode(hasSetTextAction()).performTextReplacement("utsukushii")
        compose.onNode(hasSetTextAction()).performImeAction()
        waitFor(hasText("0 of 1 learned"))
        compose.waitUntil(10_000) { !exists(hasSetTextAction()) }
        val word = hasText("美しい") and hasClickAction()
        val flag = hasContentDescription("Mark as difficult: 美しい")
        val bookmark = hasContentDescription("Save: 美しい")
        val savedVersion = state.marks.savedVersion
        val left = compose.onNode(flag).getBoundsInRoot()
        val right = compose.onNode(bookmark).getBoundsInRoot()
        assertEquals(8f, (right.left - left.right).value, 1f)
        assertEquals(left.top, right.top)
        compose.onNode(flag).performTouchInput { click() }
        waitFor(flag and isOff())
        assertFalse(exists(hasTestTag("Word peek")))
        compose.onNode(bookmark).assertIsOn()
        tap(flag)
        waitFor(flag and isOn())
        runBlocking { state.marks.awaitWrites() }
        assertEquals(savedVersion, state.marks.savedVersion)
        val wordList = compose.onNode(hasScrollToIndexAction() and hasAnyDescendant(word))
        fun scrollOffset() = wordList.fetchSemanticsNode().config[SemanticsProperties.VerticalScrollAxisRange].value()
        val original = scrollOffset()
        val row = compose.onNode(word)
        row.performTouchInput { down(center); advanceEventTime(500) }
        waitFor(hasTestTag("Word peek"))
        compose.onNode(hasText("うつくしい") and hasAnyAncestor(hasTestTag("Word peek"))).assertIsDisplayed()
        screenshot("word-peek")
        row.performTouchInput { moveTo(Offset(center.x, -height.toFloat())) }
        compose.onNodeWithTag("Word peek").assertIsDisplayed()
        row.performTouchInput { up() }
        compose.waitUntil(10_000) { !exists(hasTestTag("Held preview")) }
        compose.onNode(books).assertIsOn()
        assertEquals(original, scrollOffset())
        row.assertIsDisplayed()
        assertFalse(exists(hasText("Learning progress")))
        row.performTouchInput { click() }
        waitFor(hasText("Learning progress"))
        waitFor(hasContentDescription("Mark as difficult") and isOn())
        screenshot("word-detail")
        tap(hasText("美 · ", substring = true) and hasClickAction())
        waitFor(hasText("Study it now"))
        back()
        compose.waitUntil(10_000) { !exists(hasText("Study it now")) }
        waitFor(hasText("Learning progress"))
        back()
        waitFor(hasContentDescription("Save: 美しい") and isOn())
        compose.onNode(books).assertIsOn()
        compose.onNodeWithText("0 of 1 learned").assertExists()
        compose.onNode(books).performClick().performClick().performClick()
        waitFor(books and isOff())
        waitFor(hasText("0 of 1 learned"))
        compose.onNode(hasContentDescription("Search")).performClick()
        waitFor(hasSetTextAction())
        compose.onNode(hasSetTextAction()).assertTextContains("utsukushii")
    }

    @Test fun customWordLessonSupportsAddingReorderingEditingLaunchingAndDeleting() {
        state.useDeviceDarkMode(true)
        start()
        tap("Lessons")
        chooseScript("Words")
        waitFor(hasText("Basic greetings"))
        compose.onNodeWithText("Your Course").assertDoesNotExist()
        compose.onNodeWithText("Topics").assertDoesNotExist()
        screenshot("word-lessons")
        tap(hasContentDescription("New lesson"))
        waitFor(hasTestTag("Find words"))
        compose.onAllNodes(hasSetTextAction()).onFirst().performTextReplacement("Everyday Japanese")
        addFromSearch("utsukushii", "美しい")
        addFromSearch("日本", "日本")
        tap(hasContentDescription("Move 日本 up"))
        compose.onNode(hasContentDescription("Move 日本 up")).assertIsNotEnabled()
        screenshot("word-editor", hasTestTag("Word lesson draft"))
        tap("Cancel")
        tap("Keep editing")
        tap("Save")
        waitFor(hasContentDescription("Back to the lessons"))
        waitFor(hasContentDescription("Save: 日本"))
        val lessonWord = compose.onNode(hasClickAction() and hasText("日本"))
        lessonWord.performTouchInput { down(center); advanceEventTime(500) }
        waitFor(hasTestTag("Word peek"))
        screenshot("lesson-word-peek")
        lessonWord.performTouchInput { up() }
        compose.waitUntil(10_000) { !exists(hasTestTag("Held preview")) }
        compose.onNodeWithContentDescription("Save: 日本").assertIsOff()
        compose.onNodeWithContentDescription("Mark as difficult: 日本").assertIsOff()
        assertFalse(exists(hasText("Learning progress")))
        assertFalse(exists(hasText("Add to study")))
        val id = runBlocking { state.engine.send("decks", arguments("script" to "words"), DeckLibrary.serializer()).custom!!.single().id }
        assertEquals(listOf("word:日本", "word:美しい"), lesson(id).wordIds)
        compose.onNodeWithText("2 words · Not started").assertExists()
        screenshot("word-lesson")
        tap(hasContentDescription("Edit or delete this lesson"))
        tap("Edit lesson")
        tap(hasContentDescription("Remove 日本"))
        tap("Save")
        compose.waitUntil(10_000) { !exists(hasTestTag("Word lesson draft")) }
        assertEquals(listOf("word:美しい"), lesson(id).wordIds)

        tap("Cards")
        chooseScript("Words")
        waitFor(hasContentDescription("Next words"))
        tap("ようこそ")
        tap("Add to Lesson")
        tap("Everyday Japanese")
        waitFor(hasText("In Everyday Japanese"))
        assertEquals(listOf("word:美しい", "word:ようこそ"), lesson(id).wordIds)
        back()
        tap("Lessons")
        waitFor(hasContentDescription("Save: ようこそ"))
        tap("Start Lesson")
        waitFor(hasText("New word"))
        screenshot("word-intro")
        tap("Got it")
        waitFor(hasText("I don't know"))
        screenshot("word-exercise")
        back()
        waitFor(hasContentDescription("Edit or delete this lesson"))
        tap(hasContentDescription("Edit or delete this lesson"))
        tap("Delete lesson")
        tap("Delete")
        waitFor(hasText("Greetings"))
        assertTrue(runBlocking { state.engine.send("decks", arguments("script" to "words"), DeckLibrary.serializer()).custom.isNullOrEmpty() })
        assertEquals("hiragana", state.settings.value?.study?.script)
    }

    @Test fun submittingOnePartOfAnExamDoesNotRevealThatKanjiOrItsStrokes() {
        runBlocking { setMark("日本", "saved") }
        start()
        tap("Cards")
        chooseScript("Words")
        tap(books)
        waitFor(hasContentDescription("Save: 日本") and isOn())
        tap(exam and isEnabled())
        tap("Writing")
        tap("All")
        tap("Begin Exam")
        val pad = hasContentDescription("Writing pad")
        waitFor(pad)
        compose.onNode(pad).performTouchInput { swipeRight() }
        tap(hasText("Check") and isEnabled())
        waitFor(hasContentDescription("Part 1 submitted"))
        waitFor(pad)
        for (secret in listOf("日", "本", "日本", "Hint", "Stroke order", "Show the reading")) {
            compose.onNodeWithText(secret).assertDoesNotExist()
        }
        screenshot("word-exam-partial")
    }

    @Test fun savedWordExamAndReviewOpenTheDictionaryCardNotTheFirstKanji() {
        runBlocking { setMark("美しい", "saved") }
        start()
        tap("Cards")
        chooseScript("Words")
        tap(books)
        waitFor(hasContentDescription("Save: 美しい") and isOn())
        tap(exam and isEnabled())
        tap("Writing")
        tap("All")
        waitFor(hasText("Begin Exam"))
        screenshot("word-exam-setup", hasText("Begin Exam"))
        tap("Begin Exam")
        waitFor(hasText("0 / 1"))
        waitFor(hasText("Undo"))
        assertFalse(exists(hasText("Hint")))
        assertFalse(exists(hasText("Show the reading")))
        assertFalse(exists(hasText("New word")))
        assertFalse(exists(hasContentDescription("Save")))
        screenshot("word-exam")
        tap("I don't know")
        tap("Continue")
        waitFor(hasText("Exam results · 0%"))
        assertNull("An outgoing handwriting question must not restart its pad", state.problem.value)
        compose.onNode(isRoot() and hasAnyDescendant(hasText("Exam results · 0%")))
            .saveLearningScreenshot("word-exam-results")
        tap(hasText("Your answer:", substring = true) and hasClickAction())
        waitFor(hasText("Learning progress"))
        compose.onNode(hasContentDescription("Save")).assertIsOn()
        back()
        waitFor(hasText("Exam results · 0%"))
        tap("Done")
        waitFor(hasText("Last exam: 0%"))
        assertFalse(runBlocking { state.home() }.hasStarted)
    }

    private fun start() {
        compose.setContent { AkaruiApp(state) }
        waitFor(hasText("Quick Practice"))
    }

    private fun addFromSearch(query: String, expected: String) {
        compose.onNodeWithTag("Find words").performTextReplacement(query)
        tap(hasContentDescription("Add $expected"))
        waitFor(hasContentDescription("Remove $expected"))
    }

    private fun lesson(id: String) = runBlocking { state.engine.send("deck", arguments("id" to id), DeckDetail.serializer()) }

    private suspend fun setMark(text: String, field: String) {
        val mark = state.engine.send("marks.get", arguments("kind" to "word", "text" to text), MarkLookup.serializer()).mark!!
        state.engine.send("marks.set", arguments("id" to mark.id, "field" to field, "value" to true))
    }

    private fun chooseStatus(label: String) {
        val menu = hasContentDescription("Show")
        if (exists(menu)) tap(menu)
        tap(label)
        compose.waitForIdle()
    }

    private fun chooseScript(label: String) {
        val menu = hasContentDescription("Script")
        waitFor(menu or (hasText("Kanji") and hasClickAction()))
        if (exists(menu)) tap(menu)
        tap(label)
        compose.waitForIdle()
    }

    private fun back() {
        compose.waitForIdle()
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(KeyEvent.KEYCODE_BACK)
        compose.waitForIdle()
    }

    private fun screenshot(name: String, inside: SemanticsMatcher? = null) {
        compose.waitForIdle()
        val root = if (inside == null) isRoot() else isRoot() and hasAnyDescendant(inside)
        compose.onAllNodes(root).onLast().saveLearningScreenshot(name, isModal = inside != null)
    }

    private fun tap(label: String) = tap(hasText(label) and hasClickAction())

    private fun tap(matcher: SemanticsMatcher) {
        waitFor(matcher)
        compose.onAllNodes(matcher).onLast().performClick()
    }

    private fun exists(matcher: SemanticsMatcher) = compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty()

    private fun waitFor(matcher: SemanticsMatcher) {
        try {
            compose.waitUntil(25_000) { exists(matcher) }
        } catch (timeout: ComposeTimeoutException) {
            val tree = compose.onAllNodes(isRoot()).onLast().printToString()
            val labels = tree.lineSequence().filter { "Text = " in it || "Tag: " in it }.joinToString("\n")
            throw AssertionError("Missing ${matcher.description}: ${labels.take(5000)}", timeout)
        }
    }
}
