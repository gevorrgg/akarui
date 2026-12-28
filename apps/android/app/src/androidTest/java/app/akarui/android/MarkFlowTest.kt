package app.akarui.android

import androidx.compose.runtime.mutableStateOf
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.protocol.MarkLookup
import app.akarui.android.protocol.MarkState
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.AkaruiApp
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Drive the actual session and collection screens. The runtime and Room store are test-only. */
@RunWith(AndroidJUnit4::class)
class MarkFlowTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private val active = mutableStateOf<AppState?>(learner.state)
    private val flag = hasContentDescription("Mark as difficult")
    private val bookmark = hasContentDescription("Save")

    @After fun close() = learner.close()

    @Test fun examMatchExposesIndividualTogglesOnlyAfterSubmitting() {
        compose.setContent { AkaruiApp(learner.state) }
        tap("Cards")
        val exam = (hasText("Start Exam") or hasContentDescription("Start Exam")) and isEnabled()
        tap(exam)
        tap("Matching")
        tap("Begin Exam")
        waitFor(hasText("Match each kana with its sound."))
        val flags = hasContentDescription("Mark as difficult", substring = true)
        val bookmarks = hasContentDescription("Save:", substring = true)
        compose.onAllNodes(flags).assertCountEquals(0)
        compose.onAllNodes(bookmarks).assertCountEquals(0)
        tap("I don't know")
        waitFor(hasText("Continue"))
        val rows = compose.onAllNodes(flags)
        val targets = rows.fetchSemanticsNodes().size
        check(targets > 1)
        compose.onAllNodes(bookmarks).assertCountEquals(targets)
        rows.onFirst().performScrollTo().performClick()
        waitFor(flags and isOn())
        compose.onAllNodes(flags and isOn()).assertCountEquals(1)
        compose.onAllNodes(bookmarks and isOn()).assertCountEquals(0)
        runBlocking { learner.state.marks.awaitWrites() }
        screenshot("marks-matching")
    }

    @Test fun searchKeepsTheCaretAfterEachLetterAndFindsTheSavedWord() {
        val word = runBlocking { lookup("word", "美しい") }
        runBlocking {
            learner.state.engine.send("marks.set", arguments("id" to word.id, "field" to "saved", "value" to true))
        }
        compose.setContent { AkaruiApp(learner.state) }
        tap("Cards")
        tap(hasContentDescription("Show Saved"))
        val menu = hasContentDescription("Script")
        if (compose.onAllNodes(menu).fetchSemanticsNodes().isNotEmpty()) tap(menu)
        tap("Words")
        tap(hasContentDescription("Search"))
        waitFor(hasSetTextAction() and isFocused())
        val field = compose.onNode(hasSetTextAction())
        for (letter in "utsukushii") {
            field.performTextInput(letter.toString())
            compose.waitForIdle()
        }
        field.assertTextContains("utsukushii")
        field.performImeAction()
        waitFor(hasContentDescription("Save: 美しい") and isOn())
        tap(hasContentDescription("Search"))
        waitFor(hasSetTextAction())
        compose.onNode(hasSetTextAction()).assertTextContains("utsukushii")
        tap(hasContentDescription("Clear the search"))
        waitFor(hasContentDescription("Save: 美しい") and isOn())
    }

    private fun startSavedWord(text: String) {
        // A one-word collection makes the question deterministic without revealing its id in UI.
        runBlocking {
            val state = learner.state
            val target = lookup("word", text)
            state.engine.send("marks.set", arguments("id" to target.id, "field" to "saved", "value" to true))
            val pins = listOf("characters", "saved-words", "handwriting", "listening")
            state.engine.send("quick.save", arguments("ids" to pins))
        }
        compose.setContent { active.value?.let { AkaruiApp(it) } }
        tap("Saved Words")
        waitFor(hasText("New word"))
        waitFor(bookmark and isOn())
        tap("Got it")
    }

    @Test fun aTouchOnTheFlagPreservesTypingAndDoesNotFlagTheSameSpellingAsACharacter() {
        learner.state.useDeviceDarkMode(true)
        startSavedWord("日")
        waitFor(hasSetTextAction())
        val field = compose.onNode(hasSetTextAction())
        field.performTextInput("h")
        compose.onNode(flag).performTouchInput { click() }
        waitFor(flag and isOn())
        field.assertIsFocused().assertTextContains("h")
        field.performTextInput("i")
        field.assertTextContains("hi")
        runBlocking {
            learner.state.marks.awaitWrites()
            assertEquals(true, lookup("word", "日").difficult)
            assertFalse(lookup("character", "日").difficult)
        }
        screenshot("marks-typing")
    }

    @Test fun wordMarksSurviveAnswerCollectionAndRestart() {
        val state = learner.state
        startSavedWord("美しい")
        waitFor(hasText("Rebuild the word from its meaning."))
        tap("美")
        val counter = hasTestTag("Session count")
        val original = compose.onNode(counter).fetchSemanticsNode().config[SemanticsProperties.Text]
        tap(flag and isOff())
        waitFor(flag and isOn())
        tap(bookmark)
        waitFor(bookmark and isOff())
        tap(bookmark)
        waitFor(bookmark and isOn())
        waitFor(flag and isOn())
        runBlocking { state.marks.awaitWrites() }
        assertEquals(original, compose.onNode(counter).fetchSemanticsNode().config[SemanticsProperties.Text])
        screenshot("marks-word")
        assertFalse(runBlocking { lookup("character", "美") }.difficult)
        // Finishing the partially assembled word also verifies the mark did not reset the board.
        tap("し")
        tap("い")
        tap("Check")
        waitFor(hasText("Continue"))
        waitFor(flag and isOn())
        waitFor(bookmark and isOn())
        screenshot("marks-feedback")
        tap("Continue")
        // The first reconstruction is a check, not the graded retrieval.
        waitFor(hasTestTag("Practice question"))
        waitFor(flag and isOn())
        waitFor(bookmark and isOn())
        tap("美")
        tap("し")
        tap("い")
        tap("Check")
        tap("Continue")
        waitFor(hasText("1 of 1 right"))
        tap("Done")
        openSavedWord()
        screenshot("marks-collection")

        compose.runOnIdle { active.value = null }
        compose.waitForIdle()
        learner.restart()
        compose.runOnIdle { active.value = learner.state }
        openSavedWord()
        tap(hasText("美しい") and hasClickAction())
        waitFor(flag and isOn())
        waitFor(bookmark and isOn())
        screenshot("marks-reopened")
        tap(flag)
        waitFor(flag and isOff())
        waitFor(bookmark and isOn())
        runBlocking { learner.state.marks.awaitWrites() }
        val saved = runBlocking { lookup("word", "美しい") }
        assertFalse(saved.difficult)
        assertEquals(true, saved.saved)
    }

    private suspend fun lookup(kind: String, text: String): MarkState {
        val request = arguments("kind" to kind, "text" to text)
        return checkNotNull(learner.state.engine.send("marks.get", request, MarkLookup.serializer()).mark)
    }

    private fun openSavedWord() {
        tap("Cards")
        tap(hasContentDescription("Show Saved"))
        val menu = hasContentDescription("Script")
        if (compose.onAllNodes(menu).fetchSemanticsNodes().isNotEmpty()) tap(menu)
        tap("Words")
        waitFor(hasContentDescription("Mark as difficult: 美しい") and isOn())
        waitFor(hasContentDescription("Save: 美しい") and isOn())
    }

    private fun screenshot(name: String) {
        compose.waitForIdle()
        compose.onRoot().saveLearningScreenshot(name)
    }

    private fun tap(text: String) = tap(hasText(text) and hasClickAction())

    private fun tap(matcher: SemanticsMatcher) {
        waitFor(matcher)
        compose.onAllNodes(matcher).onLast().performClick()
    }

    private fun waitFor(matcher: SemanticsMatcher) {
        try {
            compose.waitUntil(25_000) { compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty() }
        } catch (timeout: ComposeTimeoutException) {
            val tree = compose.onAllNodes(isRoot()).onLast().printToString()
            throw AssertionError("Missing $matcher: ${tree.take(4500)}", timeout)
        }
    }
}
