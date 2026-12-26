package app.akarui.android

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.width
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.assertIsNotEnabled
import kotlinx.serialization.json.JsonElement
import app.akarui.android.protocol.Answers
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.unit.dp
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.protocol.Pair
import app.akarui.android.protocol.Question
import app.akarui.android.protocol.SessionStep
import app.akarui.android.ui.session.questions.PairingView
import app.akarui.android.ui.session.questions.QuestionContext
import app.akarui.android.ui.theme.AkaruiAppearance
import app.akarui.android.ui.theme.AkaruiTheme
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** The two columns must stay aligned even on a narrow phone with a long meaning. */
@RunWith(AndroidJUnit4::class)
class PairingLayoutTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    fun examLocksEachPairOnceAndRecordsWhatWasActuallyChosen() {
        val application = InstrumentationRegistry.getInstrumentation().targetContext.applicationContext as AkaruiApplication
        val state = application.state
        val appearance = AkaruiAppearance(state.tokens.colors("blue", false), FontFamily.Default, 96f, 336f, isCompact = true, usesAnimations = false)
        val question = Question.Pairing(
            pairs = listOf(Pair("a", "あ", "あ", "a"), Pair("i", "い", "い", "i")),
            leftOrder = listOf("a", "i"),
            rightOrder = listOf("i", "a"),
        )
        val step = SessionStep("question", question = question, isExam = true)
        var answer: JsonElement? = null
        val context = QuestionContext(state, step, feedback = null) { answer = it }
        compose.setContent { AkaruiTheme(appearance) { PairingView(context, question) } }
        compose.onNodeWithText("あ").performClick()
        compose.onNodeWithText("i").performClick()
        compose.onNodeWithText("あ").assertIsNotEnabled()
        compose.onNodeWithText("i").assertIsNotEnabled()
        compose.onRoot().saveLearningScreenshot("exam-matching")
        compose.onNodeWithText("い").performClick()
        compose.onNodeWithText("a").performClick()
        assertEquals(Answers.pairing(listOf("a", "i"), mapOf("a" to "i", "i" to "a")), answer)
    }

    @Test
    fun aLongMeaningWrapsWithoutWideningItsColumnOrShiftingTheNextRow() {
        val application = InstrumentationRegistry.getInstrumentation().targetContext.applicationContext as AkaruiApplication
        val state = application.state
        val appearance = AkaruiAppearance(state.tokens.colors("blue", false), FontFamily.Default, 96f, 336f, isCompact = true, usesAnimations = false)
        val meaning = "a place where many different kinds of trees grow"
        val question = Question.Pairing(
            pairs = listOf(Pair("1", "日", "日", "day"), Pair("2", "森", "森", meaning)),
            leftOrder = listOf("1", "2"),
            rightOrder = listOf("2", "1"),
        )
        var answer: JsonElement? = null
        val context = QuestionContext(state, SessionStep("question", question = question), feedback = null) { answer = it }

        compose.setContent {
            AkaruiTheme(appearance) {
                Box(Modifier.width(280.dp).testTag("board")) { PairingView(context, question) }
            }
        }

        fun tile(label: String) = compose.onNode(hasText(label) and hasClickAction()).getBoundsInRoot()
        val board = compose.onNodeWithTag("board").getBoundsInRoot()
        val firstLeft = tile("日")
        val firstRight = tile(meaning)
        val secondLeft = tile("森")
        val secondRight = tile("day")
        val expectedWidth = (board.right - board.left - 12.dp) / 2

        for (bounds in listOf(firstLeft, firstRight, secondLeft, secondRight)) {
            assertEquals(expectedWidth.value, (bounds.right - bounds.left).value, 1f)
        }

        assertEquals(board.left, firstLeft.left)
        assertEquals(board.right, firstRight.right)
        assertEquals(firstLeft.top, firstRight.top)
        assertEquals(firstLeft.bottom, firstRight.bottom)
        assertEquals(secondLeft.top, secondRight.top)
        assertEquals(secondLeft.bottom, secondRight.bottom)
        assertTrue(firstLeft.bottom - firstLeft.top > secondLeft.bottom - secondLeft.top)
        assertEquals(8f, (secondLeft.top - firstLeft.bottom).value, 1f)

        val layouts = mutableListOf<TextLayoutResult>()
        compose.onNodeWithText(meaning, useUnmergedTree = true).performSemanticsAction(SemanticsActions.GetTextLayoutResult) { assertTrue(it(layouts)) }
        assertTrue(layouts.single().lineCount > 1)
        assertFalse(layouts.single().hasVisualOverflow)
        compose.onRoot().saveLearningScreenshot("matching")
        for (label in listOf("日", meaning, "day", "森", meaning)) compose.onNodeWithText(label).performClick()
        assertEquals(Answers.pairing(listOf("1"), mapOf("1" to meaning)), answer)
    }
}
