package app.akarui.android

import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTextReplacement
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.EngineJson
import app.akarui.android.protocol.HomeState
import app.akarui.android.ui.AkaruiApp
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Each test starts a new learner in memory, independent of the activity's shared app state. */
@RunWith(AndroidJUnit4::class)
class LearningCourseTest {
    @get:Rule
    val compose = createComposeRule()

    private val context = InstrumentationRegistry.getInstrumentation().targetContext
    private lateinit var learner: TestLearner
    private val state get() = learner.state

    @Before
    fun startCourse() {
        learner = TestLearner()
        compose.setContent { AkaruiApp(state) }
        waitFor("I already know hiragana")
        assertEquals("hiragana", state.libraryScript)
    }

    @After
    fun close() = learner.close()

    @Test
    fun startLearningShowsTheFirstHiraganaAndManualSelectionDoesNotGrantKnowledge() {
        assertFalse(exists("Skip kana and study kanji"))
        tap("Start Learning")
        waitFor("New hiragana")
        waitFor("あ")
        compose.onNodeWithContentDescription("End the session").performClick()
        waitFor("Start Learning")
        assertFalse(exists("Kanji"))
        compose.onNode(hasText("Cards") and hasClickAction()).performClick()
        waitFor("Basic")
        chooseOtherScript("Kanji")
        waitFor("N5")
        assertEquals("kanji", state.libraryScript)
        assertEquals("hiragana", state.settings.value?.study?.script)
        compose.onNode(hasText("Learn") and hasClickAction()).performClick()
        waitFor("I already know hiragana")

        val reopened = runBlocking {
            val (reopened, home) = EngineConnection.start(context.assets, state.database.progress(), hasAudio = false)
            reopened.close()
            EngineJson.decodeFromJsonElement(HomeState.serializer(), home)
        }
        assertEquals("hiragana", reopened.script)
        assertEquals("Automatic: Hiragana → Katakana → Kanji", reopened.automaticRoute?.description)
        assertFalse(reopened.hasStarted)

        tap("Start Learning")
        waitFor("New hiragana")
    }

    @Test
    fun confirmingEachAlphabetAdvancesTheCourseAndTheLibraries() {
        confirmKnown("hiragana")
        waitFor("I already know katakana")
        assertEquals("katakana", state.settings.value?.study?.script)
        assertEquals("katakana", state.libraryScript)
        confirmKnown("katakana")
        waitForManualStudy("kanji")
    }

    @Test
    fun manualStudyStillAdvancesWhenTheLearnerExplicitlyConfirmsAnAlphabet() {
        runBlocking { state.changeSetting("study", "script", JsonPrimitive("hiragana")) }
        waitForManualStudy("hiragana")
        confirmKnown("hiragana")
        waitFor("I already know katakana")
        assertEquals("katakana", state.settings.value?.study?.script)
        confirmKnown("katakana")
        waitForManualStudy("kanji")
    }

    @Test
    fun customKanaLessonsKeepCombinedSoundsAndStayInTheirOwnLibrary() {
        compose.onNode(hasText("Lessons") and hasClickAction()).performClick()
        waitFor("あいう")
        chooseOtherScript("Hiragana")
        waitFor("Basic")
        makeAndEditLesson("hiragana", first = "きゃ", second = "きゅ", otherScript = "キャ")

        chooseOtherScript("Katakana")
        waitFor("アイウ")
        assertFalse(exists("My hiragana"))
        makeAndEditLesson("katakana", first = "キャ", second = "キュ", otherScript = "きゃ")

        chooseOtherScript("Hiragana")
        waitFor("My hiragana")
        assertFalse(exists("My katakana"))
        compose.onNode(hasText("Cards") and hasClickAction()).performClick()
        waitFor("Basic")
        compose.onNode(hasText("Lessons") and hasClickAction()).performClick()
        waitFor("My hiragana")

        chooseOtherScript("Katakana")
        waitFor("My katakana")
        compose.onNode(hasText("My katakana") and hasClickAction()).performClick()
        tap("Start Lesson")
        waitFor("New katakana")
        waitFor("キャ")
        assertEquals("hiragana", state.settings.value?.study?.script)
    }

    private fun makeAndEditLesson(script: String, first: String, second: String, otherScript: String) {
        compose.onNodeWithContentDescription("New lesson").performClick()
        val fields = compose.onAllNodes(hasSetTextAction())
        compose.waitUntil(TIMEOUT) { fields.fetchSemanticsNodes().size == 3 }
        waitFor("Only $script are kept", substring = true)
        fields[0].performTextReplacement("Draft")
        fields[2].performClick()
        waitFor("Type or paste $script")
        fields[2].performTextReplacement("$first $first $otherScript 日")
        tap("Save")
        waitFor("1 kana ·", substring = true)
        waitFor(first)
        assertFalse(exists(otherScript))
        assertFalse(exists("Add to study"))

        compose.onNodeWithContentDescription("Edit or delete this lesson").performClick()
        compose.onNodeWithText("Edit lesson").performClick()
        compose.waitUntil(TIMEOUT) { fields.fetchSemanticsNodes().size == 3 }
        waitFor("Only $script are kept", substring = true)
        fields[0].performTextReplacement("My $script")
        fields[2].performTextReplacement("$first $second")
        tap("Save")
        waitFor("2 kana ·", substring = true)
        waitFor(second)
        compose.onRoot().saveLearningScreenshot("custom-$script")
        compose.onNodeWithContentDescription("Back to the lessons").performClick()
        waitFor("My lessons")
        waitFor("My $script")
    }

    private fun chooseOtherScript(label: String) {
        val menu = hasContentDescription("Script")
        val compact = compose.onAllNodes(menu).fetchSemanticsNodes().isNotEmpty()
        if (compact) compose.onNode(menu).performClick()
        val matches = compose.onAllNodes(hasText(label) and hasClickAction())
        (if (compact) matches.onLast() else matches.onFirst()).performClick()
    }

    @Test
    fun recommendationsStayAtTheOriginalValuesAfterEditingTheCourseSettings() {
        compose.onNode(hasText("Exercises") or hasContentDescription("Exercises")).performClick()
        val gear = hasContentDescription("Exercise Settings")
        compose.waitUntil(TIMEOUT) { compose.onAllNodes(gear).fetchSemanticsNodes().isNotEmpty() }
        compose.onNode(gear).performClick()
        waitFor("Recall from memory")
        compose.onRoot().saveLearningScreenshot("practice-settings")

        fun setSlider(title: String, value: Float) {
            val slider = hasContentDescription(title) and SemanticsMatcher.keyIsDefined(SemanticsActions.SetProgress)
            compose.onNode(slider).performScrollTo().performSemanticsAction(SemanticsActions.SetProgress) { setProgress ->
                check(setProgress(value)) { "The $title slider did not accept $value" }
            }
        }

        setSlider("Recall from memory", 80f)
        compose.waitUntil(TIMEOUT) { state.sessionTypesVersion.value >= 1 }
        waitFor("80%")
        waitFor("Recommended: 50%")

        setSlider("Structure", 25f)
        compose.waitUntil(TIMEOUT) { state.sessionTypesVersion.value >= 2 }
        waitFor("21%") // 25 out of 120 in the new mix. Recommendations use the original mix.
        waitFor("Recommended: 5%")

        setSlider("Remember at least", 0.97f)
        compose.waitUntil(TIMEOUT) { state.settings.value?.study?.desiredRetention == 0.97 }
        waitFor("97%")
        waitFor("Recommended: 90%")
        tap("Recommended: 90%")
        compose.waitUntil(TIMEOUT) { state.settings.value?.study?.desiredRetention == 0.9 }
        waitFor("80%")
        waitFor("21%")
    }

    private fun confirmKnown(script: String) {
        tap("I already know $script")
        waitFor("Mark as known")
        compose.onNodeWithText("Mark as known").performClick()
    }

    private fun waitForManualStudy(script: String) {
        compose.waitUntil(TIMEOUT) {
            state.settings.value?.study?.script == script &&
                state.settings.value?.study?.followsKanaCourse == false
        }
        val study = checkNotNull(state.settings.value).study
        assertEquals(script, study.script)
        assertFalse(study.followsKanaCourse)
        assertEquals(script, state.libraryScript)
    }

    private fun tap(label: String) {
        waitFor(label)
        compose.onNodeWithText(label).performScrollTo().performClick()
    }

    private fun waitFor(label: String, substring: Boolean = false) = compose.waitUntil(TIMEOUT) {
        compose.onAllNodes(hasText(label, substring = substring)).fetchSemanticsNodes().isNotEmpty()
    }

    private fun exists(label: String) = compose.onAllNodes(hasText(label)).fetchSemanticsNodes().isNotEmpty()

    private companion object {
        const val TIMEOUT = 15_000L
    }
}
