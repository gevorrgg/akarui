package app.akarui.android

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.mutableStateOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.protocol.AnswerOption
import app.akarui.android.protocol.ConfusedPair
import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.Prompt
import app.akarui.android.protocol.Question
import app.akarui.android.protocol.SessionStep
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.exercises.ConfusedCards
import app.akarui.android.ui.session.questions.ChoiceQuestionView
import app.akarui.android.ui.session.questions.QuestionContext
import app.akarui.android.ui.session.questions.TypingQuestionView
import app.akarui.android.ui.session.questions.WordSprintView
import app.akarui.android.ui.theme.AkaruiTheme
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Native practice views use the engine’s exact questions, time limits and character pairs. */
@RunWith(AndroidJUnit4::class)
class PracticeComponentsTest {
    @get:Rule val compose = createComposeRule()
    private lateinit var learner: TestLearner

    @Before
    fun setUp() { learner = TestLearner() }

    @After
    fun close() = learner.close()

    @Test
    fun typedAnswerAndCheckHaveSeparateTouchTargets() {
        val state = learner.state
        val question = Question.Typing(prompt = Prompt.Text("山"), input = "reading", solution = "やま")
        compose.setContent {
            AkaruiTheme(checkNotNull(state.appearance.value)) {
                Column {
                    val context = QuestionContext(state, SessionStep("question", question = question), null) {}
                    TypingQuestionView(context, question)
                }
            }
        }
        val field = compose.onNode(hasSetTextAction())
        field.performTextInput("yama")
        try {
            compose.waitUntil(10_000) { compose.onAllNodesWithText("やま").fetchSemanticsNodes().isNotEmpty() }
        } catch (timeout: ComposeTimeoutException) {
            throw AssertionError("Missing kana preview. UI:\n${compose.onRoot().printToString().take(3000)}", timeout)
        }
        val button = compose.onNodeWithText("Check").assertIsEnabled()
        val gap = button.getBoundsInRoot().top - field.getBoundsInRoot().bottom
        assertTrue("Expected at least 10 dp between the field and Check, got $gap", gap.value >= 10f)
    }

    @Test
    fun omittedOrZeroTimeLimitsNeverSubmitAnswers() {
        val state = learner.state
        val sprint = EngineJson.decodeFromString(
            Question.serializer(),
            """{"kind":"word-sprint","symbol":"日","goalCount":2,"acceptedWords":[]}""",
        ) as Question.WordSprint
        val current = mutableStateOf<Question>(sprint)
        var submissions = 0
        compose.setContent {
            AkaruiTheme(checkNotNull(state.appearance.value)) {
                Column {
                    val question = current.value
                    val context = QuestionContext(state, SessionStep("question", question = question), null) { submissions++ }
                    when (question) {
                        is Question.WordSprint -> WordSprintView(context, question)
                        is Question.Choice -> ChoiceQuestionView(context, question)
                        else -> error("Unexpected question")
                    }
                }
            }
        }
        compose.onNodeWithText("0 of 2").assertExists()
        compose.runOnIdle {
            assertEquals(0, submissions)
            current.value = sprint.copy(timeLimitSeconds = 0)
        }
        compose.onNodeWithText("0 of 2").assertExists()
        compose.runOnIdle { assertEquals(0, submissions) }
        compose.onNodeWithText("That is all I know").performClick()
        compose.runOnIdle {
            assertEquals(1, submissions)
            current.value = Question.Choice(
                prompt = Prompt.Text("Choose"),
                options = (1..4).map { AnswerOption(it.toString(), "Item $it") },
                solution = "1",
                timeLimitSeconds = 0,
            )
        }
        compose.onNodeWithText("Item 1").performClick()
        compose.runOnIdle { assertEquals(2, submissions) }
    }

    @Test
    fun compareUsesRealStrokeModelsAndLaunchesOnlyTheDisplayedPair() {
        val state = learner.state
        val appearance = checkNotNull(state.appearance.value)
        val pair = ConfusedPair(listOf("きゃ", "ぎゃ"), 4, listOf("kya", "gya"), listOf("きゃ", "ぎゃ"))
        var launched: SessionFocus? = null
        val navigator = object : Navigator {
            override fun finishSession() = error("Unexpected navigation")
            override fun openSessionSettings() = error("Unexpected navigation")
            override fun openReader(uid: String) = error("Unexpected navigation")
            override fun openWord(id: String) = error("Unexpected navigation")
            override fun openCharacter(symbol: String) = error("Unexpected navigation")
            override fun startSession(onlySymbols: List<String>?, focus: SessionFocus?) { launched = focus }
        }
        compose.setContent {
            AkaruiTheme(appearance) {
                Column(Modifier.fillMaxSize().background(appearance.colors.page)) {
                    ConfusedCards(state, listOf(pair), navigator)
                }
            }
        }

        compose.onNodeWithText("4 mix-ups").assertExists()
        compose.onNodeWithText("Compare").performClick()
        compose.waitUntil(15_000) { compose.onAllNodesWithText("Stroke order").fetchSemanticsNodes().size == 2 }
        compose.onNodeWithText("kya").assertExists()
        compose.onNodeWithText("gya").assertExists()
        compose.onNode(isRoot() and hasAnyDescendant(hasText("Practise this pair"))).saveLearningScreenshot("compare", isModal = true)
        compose.onNodeWithText("Practise this pair").performScrollTo().performClick()
        assertEquals(SessionFocus(compare = pair.symbols), launched)
    }
}
