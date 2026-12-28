package app.akarui.android

import android.view.KeyEvent
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.text.TextLayoutResult
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.DeckSummary
import app.akarui.android.protocol.OverallCourseProgress
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.AkaruiApp
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.*
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Real Compose screens backed by the bundled engine and a disposable in-memory learner. */
@RunWith(AndroidJUnit4::class)
class MyPathTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private val state get() = learner.state
    private val sectionIds = runBlocking { library("path").levels.orEmpty().map { it.level } }
    private val originalFolds = sectionIds.associateWith { state.preferences.pathSectionChoice(it) }
    private val pathList get() = compose.onNodeWithTag("My Path list")
    private val level = hasTestTag("Lesson level")
    private val current = hasText("Current ·", substring = true) and hasClickAction()
    private val overallButton = hasContentDescription("Overall course progress") and hasClickAction()

    @Before fun useDefaultSections() {
        for (id in sectionIds) state.preferences.setPathSectionChoice(id, null)
    }

    @After fun close() {
        for ((id, expanded) in originalFolds) state.preferences.setPathSectionChoice(id, expanded)
        learner.close()
    }

    @Test fun pathIsDefaultAndCollapsedSearchBackAndOtherTabsRestoreTheExactAnchor() {
        launch()
        waitFor(current)
        val overall = runBlocking { library("path").overall }
        assertEquals(0, overall.completed)
        assertCourseHeader(overall)
        assertFalse(exists(level))
        assertCentred()
        compose.onNode(current).assertTextContains("A")
        screenshot("path-new")
        tap(section(11))
        waitFor(section(11) and hasStateDescription("Collapsed"))
        assertCourseHeader(overall)
        assertFalse(exists(current))
        assertEquals(false, state.preferences.pathSectionChoice(11))
        screenshot("path-folded")
        val stage = runBlocking { library("path").levels!![2] }
        assertEquals("JLPT N5", stage.name)
        tap(section(stage.level))
        waitFor(hasText(stage.decks.first().name))
        val selected = stage.decks.first()
        val selectedRow = hasTestTag("Lesson: " + selected.id)
        screenshot("path-expanded")
        pathList.performScrollToNode(selectedRow)
        val beforeSearch = offset()
        search("キャ")
        waitFor(hasText("Kya + Gya"))
        assertCourseHeader(overall)
        screenshot("path-search")
        choose("Words")
        waitFor(hasText("Basic greetings"))
        search("utsukushii")
        waitFor(hasStateDescription("Searching utsukushii"))
        choose("My Path")
        waitFor(hasStateDescription("Searching キャ"))
        waitFor(hasText("Kya + Gya"))
        tap(hasText("Kya + Gya") and hasClickAction())
        waitFor(hasText("Start Lesson"))
        back()
        waitFor(hasText("Kya + Gya"))
        clearSearch()
        waitFor(hasTestTag("My Path list"))
        assertEquals(beforeSearch, offset(), 0.01f)
        choose("Words")
        waitFor(hasStateDescription("Searching utsukushii"))
        clearSearch()
        waitFor(hasText("Basic greetings"))
        choose("My Path")
        waitFor(hasTestTag("My Path list"))
        assertEquals(beforeSearch, offset(), 0.01f)
        tap(selectedRow and hasClickAction())
        waitFor(hasText("Start Lesson"))
        back()
        waitFor(hasTestTag("My Path list"))
        assertEquals(beforeSearch, offset(), 0.01f)
        pathList.performScrollToIndex(0)
        compose.onNode(section(11)).assert(hasStateDescription("Collapsed"))
        compose.onNode(section(stage.level)).assert(hasStateDescription("Expanded"))
        assertFalse(runBlocking { state.home() }.hasStarted)
    }

    @Test fun experiencedLearnerOpensOnLearnTargetWithoutUnfoldingEarlierAlphabets() {
        state.useDeviceDarkMode(true)
        val preview = runBlocking {
            for (script in listOf("hiragana", "katakana")) state.engine.send("kana.mark-known", arguments("script" to script))
            val kanji = library("kanji").levels!!.first().decks.take(10)
            for (deck in kanji) {
                val detail = state.engine.send("deck", arguments("id" to deck.id), DeckDetail.serializer())
                for (entry in detail.kanji) state.engine.send("character.mark-known", arguments("symbol" to entry.symbol))
            }
            state.reloadAfterProgressChange()
            state.home()
        }
        val path = runBlocking { library("path") }
        assertEquals(listOf("Hiragana", "Katakana"), path.levels!!.take(2).map { it.name })
        assertEquals(listOf(11, 12, 5, 4, 3, 2, 1, 0), path.levels.map { it.level })
        val chapter = path.levels.single { it.isCurrent }
        assertTrue(path.progress!!.label.startsWith("JLPT N5"))
        val active = chapter.decks.single { it.isCurrent }
        assertTrue(preview.lessonName.endsWith(active.name))
        launch()
        waitFor(current)
        assertCourseHeader(path.overall)
        compose.onNode(current).assertTextContains(active.name).assertIsDisplayed()
        screenshot("path-established")
        pathList.performScrollToIndex(0)
        compose.onNode(section(11)).assert(hasStateDescription("Collapsed"))
        compose.onNode(section(12)).assert(hasStateDescription("Collapsed"))
        assertEquals("JLPT N5", path.levels[2].name)
        screenshot("path-established-totals")
    }

    @Test fun confirmingPartlyLearnedKanaUpdatesBothThePathAndShelfWithoutTeachingWords() {
        runBlocking {
            state.engine.send("character.mark-known", arguments("symbol" to "あ"))
            state.reloadAfterProgressChange()
        }
        launch()
        waitFor(current)
        tap(hasText("Learn") and hasClickAction())
        waitFor(hasText("I already know hiragana"))
        val confirmation = runBlocking { state.home().kanaToConfirm!! }
        tap(hasText(confirmation.buttonLabel) and hasClickAction())
        tap(hasText(confirmation.confirmLabel) and hasClickAction())
        waitFor(hasText("I already know katakana"))
        tap(hasText("Lessons") and hasClickAction())
        waitFor(hasTestTag("My Path list"))
        pathList.performScrollToIndex(0)
        val path = runBlocking { library("path") }
        val alphabet = path.levels!!.first()
        assertTrue(path.overall.completed > 0)
        assertCourseHeader(path.overall)
        assertEquals(104, alphabet.learnedCount)
        assertTrue(alphabet.decks.filter { it.script == "hiragana" }.any { it.isMarkedKnown })
        screenshot("path-known")
        choose("Hiragana")
        waitFor(hasText("Marked as known", substring = true))
        val hiragana = runBlocking { library("hiragana") }
        val sections = hiragana.levels!!
        assertEquals(path.overall, hiragana.overall)
        assertCourseHeader(path.overall)
        compose.onNodeWithText("104 / 104").assertIsDisplayed()
        assertEquals(listOf(71, 33), sections.map { it.learnedCount })
        assertEquals(0, runBlocking { library("words").levels!!.sumOf { it.learnedCount ?: 0 } })
        screenshot("hiragana-known")
    }

    @Test fun ringExplainsOneCompletedLessonAndStaysFixedAcrossAllShelvesAndSearch() {
        val overall = runBlocking {
            for (symbol in "あいうえお") state.engine.send("character.mark-known", arguments("symbol" to symbol.toString()))
            state.reloadAfterProgressChange()
            library("path").overall
        }
        assertEquals(1, overall.completed)
        assertTrue(overall.percent in 0.00001..0.99)
        launch()
        assertCourseHeader(overall)
        tap(overallButton)
        val explanation = hasText("${overall.label} · ${overall.detail}")
        waitFor(explanation)
        compose.onNode(explanation).saveLearningScreenshot("overall-explanation", isModal = true)
        back()
        compose.waitUntil(5_000) { !exists(explanation) }

        for ((shelf, script) in listOf("Kanji" to "kanji", "Hiragana" to "hiragana", "Katakana" to "katakana", "Words" to "words")) {
            choose(shelf)
            waitFor(hasTestTag("Lessons: $script"))
            assertCourseHeader(overall)
        }
        tap(hasContentDescription("Search"))
        waitFor(hasSetTextAction() and isFocused())
        compose.onNode(hasSetTextAction()).performTextReplacement("utsukushii")
        waitFor(hasTestTag("Lesson: topic-words-adjectives"))
        assertCourseHeader(overall)
        screenshot("overall-search")
    }

    @Test fun automaticWordLessonAppearsOnlyInPathAndSharesItsRealDetail() {
        val preview = runBlocking {
            for (symbol in "あいうえお") state.engine.send("character.mark-known", arguments("symbol" to symbol.toString()))
            state.reloadAfterProgressChange()
            state.home()
        }
        assertEquals("word:いいえ", preview.nextWordId)
        launch()
        waitFor(current)
        compose.onNode(current).assertTextContains("First words").assertTextContains("いいえ")
        screenshot("path-first-words")
        tap(current)
        waitFor(hasContentDescription("Save: いいえ"))
        back()
        waitFor(current)
        choose("Words")
        waitFor(hasText("Basic greetings"))
        assertCentred()
        assertFalse(exists(level))
        for (label in listOf("First words", "My Course", "Your Course", "Topics", "Readable", "My lessons")) {
            compose.onNodeWithText(label).assertDoesNotExist()
        }
        val greetings = runBlocking { library("words").levels!!.first().decks.first() }
        assertEquals("おはよう", greetings.preview)
        val greeting = mutableListOf<TextLayoutResult>()
        val spelling = compose.onNodeWithText(greetings.preview, useUnmergedTree = true)
        spelling.performSemanticsAction(SemanticsActions.GetTextLayoutResult) { assertTrue(it(greeting)) }
        assertEquals(1, greeting.single().lineCount)
        assertFalse(greeting.single().hasVisualOverflow)
        val title = compose.onNodeWithText(greetings.name, useUnmergedTree = true).getBoundsInRoot()
        assertTrue(spelling.getBoundsInRoot().right <= title.left)
        compose.onNodeWithText("こんばんは", useUnmergedTree = true).assertDoesNotExist()
        compose.onNodeWithTag("Lesson: ${greetings.id}").assertTextContains(greetings.description, substring = true)
        screenshot("path-topics")
        assertHeldWords(greetings, "topic-lesson-peek")
        search("utsukushii")
        val result = runBlocking { library("words", "utsukushii") }.results!!.first()
        val found = hasTestTag("Lesson: ${result.id}")
        waitFor(found)
        screenshot("path-topic-search")
        assertHeldWords(result, "topic-search-peek")
        tap(found)
        waitFor(hasContentDescription("Save: 美しい"))
        back()
        waitFor(found)
        clearSearch()
        waitFor(hasText("Basic greetings"))
        assertEquals(preview.lessonName, runBlocking { state.home() }.lessonName)
    }

    private fun assertHeldWords(lesson: DeckSummary, capture: String) {
        val detail = runBlocking { state.engine.send("deck", arguments("id" to lesson.id), DeckDetail.serializer()) }
        val row = compose.onNodeWithTag("Lesson: ${lesson.id}")
        row.performTouchInput { down(center); advanceEventTime(500) }
        val preview = hasTestTag("Lesson vocabulary peek")
        waitFor(preview)
        for (word in detail.words) {
            val pair = hasText(word.text) and hasText(word.meaning) and hasAnyAncestor(preview)
            compose.onNode(pair).assertIsDisplayed()
            if (word.reading != word.text) compose.onNode(pair).assertTextContains(word.reading)
        }
        screenshot(capture)
        row.performTouchInput { up() }
        compose.waitUntil(10_000) { !exists(hasTestTag("Held preview")) }
        row.assertIsDisplayed()
        assertFalse(exists(hasContentDescription("Back to the lessons")))
    }

    @Test fun pathPlusAsksForOneOfFourTypesAndSavesOnlyOnTheSelectedShelf() {
        launch()
        waitFor(current)
        tap(hasContentDescription("New lesson"))
        for (category in state.libraryScripts) waitFor(hasTestTag("New lesson: ${category.valueText}"))
        assertEquals(4, state.libraryScripts.size)
        tap(hasTestTag("New lesson: hiragana"))
        waitFor(hasText("Only hiragana are kept", substring = true))
        val fields = compose.onAllNodes(hasSetTextAction())
        fields[0].performTextReplacement("Sounds for later")
        fields[2].performTextReplacement("きゃ きゅ")
        tap(hasText("Save") and hasClickAction())
        waitFor(hasContentDescription("Back to the lessons"))
        back()
        waitFor(current)
        assertFalse(exists(hasText("Sounds for later")))
        choose("Hiragana")
        waitFor(hasText("Sounds for later"))
        assertFalse(exists(level))
        screenshot("path-personal")
        choose("Katakana")
        waitFor(hasText("アイウ"))
        assertFalse(exists(level))
        assertFalse(exists(hasText("Sounds for later")))
        screenshot("path-katakana")
        choose("Kanji")
        waitFor(hasText("JLPT N5"))
        assertFalse(exists(level))
        screenshot("path-kanji")
        choose("Words")
        choose("My Path")
        choose("Katakana")
        choose("Words")
        waitFor(hasText("Basic greetings"))
        assertFalse(exists(level))
        assertFalse(exists(hasText("アイウ")))
        tap(hasText("Cards") and hasClickAction())
        waitFor(hasContentDescription("あ, ", substring = true))
        assertFalse(exists(hasText("My Path")))
        back()
        waitFor(hasText("Basic greetings"))
    }

    private fun launch() {
        state.launchPage = "Decks"
        compose.setContent { AkaruiApp(state) }
        waitFor(hasTestTag("My Path list"))
    }

    private suspend fun library(script: String, search: String = "") =
        state.engine.send("decks", arguments("script" to script, "search" to search), DeckLibrary.serializer())

    private fun section(id: Int) = hasTestTag("Path section: $id")

    private fun hasStateDescription(description: String) =
        SemanticsMatcher.expectValue(SemanticsProperties.StateDescription, description)

    private fun offset() = pathList.fetchSemanticsNode().config[SemanticsProperties.VerticalScrollAxisRange].value()

    private fun search(query: String) {
        tap(hasContentDescription("Search"))
        waitFor(hasSetTextAction() and isFocused())
        val field = compose.onNode(hasSetTextAction())
        field.performTextReplacement(query)
        field.performImeAction()
        compose.waitUntil(10_000) { !exists(hasSetTextAction()) }
    }

    private fun clearSearch() {
        if (!exists(hasSetTextAction())) tap(hasContentDescription("Search"))
        tap(hasContentDescription("Clear the search"))
        compose.waitUntil(10_000) { !exists(hasSetTextAction()) }
    }

    private fun assertCentred() {
        val toolbar = compose.onNodeWithTag("Lesson pickers").getBoundsInRoot()
        val picker = compose.onNodeWithTag("Lesson script").getBoundsInRoot()
        assertEquals((toolbar.left + toolbar.right).value, (picker.left + picker.right).value, 2f)
    }

    private fun assertCourseHeader(overall: OverallCourseProgress) {
        val ring = compose.onNode(overallButton).assertIsDisplayed()
            .assert(hasStateDescription("${overall.label}, ${overall.detail}")).getBoundsInRoot()
        val header = compose.onNodeWithTag("Lessons header").getBoundsInRoot()
        val title = compose.onNode(hasText("Lessons") and hasAnyAncestor(hasTestTag("Lessons header"))).getBoundsInRoot()
        assertEquals((header.left + header.right).value, (title.left + title.right).value, 2f)
        assertTrue(ring.right <= title.left || ring.top >= title.bottom)
        assertTrue((ring.bottom - ring.top).value >= 47f)
        val bar = compose.onNodeWithTag("Lesson progress bar", useUnmergedTree = true).getBoundsInRoot()
        assertTrue((bar.bottom - bar.top).value in 1.9f..3.1f)
    }

    private fun choose(title: String) {
        val menu = hasContentDescription("Script")
        if (exists(menu)) {
            tap(menu)
            tap(hasText(title) and hasClickAction())
        } else {
            tap(hasText(title) and hasClickAction() and SemanticsMatcher.keyIsDefined(SemanticsProperties.Selected))
        }
    }

    private fun tap(matcher: SemanticsMatcher) {
        waitFor(matcher)
        compose.onAllNodes(matcher).onLast().performClick()
    }

    private fun back() {
        compose.waitForIdle()
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(KeyEvent.KEYCODE_BACK)
        compose.waitForIdle()
    }

    private fun screenshot(name: String) {
        compose.waitForIdle()
        compose.onRoot().saveLearningScreenshot(name)
    }

    private fun exists(matcher: SemanticsMatcher) = compose.onAllNodes(matcher).fetchSemanticsNodes().isNotEmpty()

    private fun waitFor(matcher: SemanticsMatcher) {
        try {
            compose.waitUntil(20_000) { exists(matcher) }
        } catch (timeout: ComposeTimeoutException) {
            throw AssertionError("Missing $matcher: ${compose.onAllNodes(isRoot()).onLast().printToString().take(4500)}", timeout)
        }
    }
}
