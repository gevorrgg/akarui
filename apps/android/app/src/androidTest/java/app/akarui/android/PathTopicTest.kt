package app.akarui.android

import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.AkaruiApp
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Exercises the real path from the first kanji stage, not an independently constructed list. */
@RunWith(AndroidJUnit4::class)
class PathTopicTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private val state get() = learner.state
    private val current = hasText("Current ·", substring = true) and hasClickAction()

    @After fun close() = learner.close()

    @Test fun firstKanjiStageShowsStaticTopicAboveTheNumberLessons() {
        assertEquals("一", openPathAfterKana())
        compose.onNode(current).assertIsDisplayed().assertTextContains("Count 1 to 5")
        val stage = compose.onNodeWithTag("Path section: 5")
        stage.assertHasClickAction().assertTextContains("JLPT N5")
        val topic = compose.onNodeWithText("Numbers & Counters")
            .assert(SemanticsMatcher.keyIsDefined(SemanticsProperties.Heading))
            .assert(!hasClickAction()).assertIsDisplayed()
        val first = compose.onNodeWithTag("Lesson: lesson-5-1").getBoundsInRoot()
        val second = compose.onNodeWithTag("Lesson: lesson-5-2").assertIsDisplayed().getBoundsInRoot()
        val caption = topic.getBoundsInRoot()
        assertTrue(caption.bottom <= first.top)
        assertTrue(first.bottom <= second.top)
        compose.onRoot().saveLearningScreenshot("path-stage-n5")
    }

    @Test fun currentLessonPeekDetailAndStartUseOnlyTheReadyWord() {
        assertEquals("学生", openPathAfterKana("学生"))
        val fullLesson = runBlocking {
            state.engine.send("deck", arguments("id" to "topic-words-school"), DeckDetail.serializer())
        }
        assertTrue(fullLesson.words.any { it.text == "学校" })
        val readyWord = fullLesson.words.single { it.text == "学生" }
        val row = compose.onNode(current).assertIsDisplayed()
        row.performTouchInput { down(center); advanceEventTime(500) }
        val inPreview = hasAnyAncestor(hasTestTag("Lesson vocabulary peek"))
        waitFor(inPreview and hasText("学生"))
        compose.onNode(inPreview and hasText("学校")).assertDoesNotExist()
        compose.onRoot().saveLearningScreenshot("path-stage-ready-word")
        row.performTouchInput { up() }
        compose.waitUntil(10_000) { compose.onAllNodesWithTag("Held preview").fetchSemanticsNodes().isEmpty() }
        row.performClick()
        waitFor(hasContentDescription("Save: 学生"))
        compose.onNodeWithContentDescription("Save: 学校").assertDoesNotExist()
        compose.onNodeWithText("Start Lesson").performClick()
        waitFor(hasText("New word"))
        // Furigana may use separate text nodes for 学 and 生.
        compose.onNodeWithText(readyWord.meaning).assertIsDisplayed()
    }

    private fun openPathAfterKana(known: String = ""): String {
        val next = runBlocking {
            for (script in listOf("hiragana", "katakana")) state.engine.send("kana.mark-known", arguments("script" to script))
            for (sign in known) state.engine.send("character.mark-known", arguments("symbol" to sign.toString()))
            state.reloadAfterProgressChange()
            state.home().nextSymbol
        }
        state.launchPage = "Decks"
        compose.setContent { AkaruiApp(state) }
        waitFor(current)
        return next
    }

    private fun waitFor(matcher: SemanticsMatcher) {
        compose.waitUntil(20_000) { compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty() }
    }
}
