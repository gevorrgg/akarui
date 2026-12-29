package app.akarui.android

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.test.*
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.sp
import app.akarui.android.reading.PassageSelection
import app.akarui.android.ui.reading.FuriganaMode
import app.akarui.android.ui.reading.ReaderParagraph
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.reading.ReadingDocument
import app.akarui.android.ui.reading.Reader
import app.akarui.android.ui.theme.AkaruiTheme
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** Exercise the actual tokenizer output, lazy line layout, taps and long presses on the shipped pack. */
@RunWith(AndroidJUnit4::class)
class ReaderPassageTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private val uid = "akarui:hiragana-011"

    @After fun close() = learner.close()

    private fun shopping(): ReadingDocument {
        val state = learner.state
        val document = runBlocking {
            state.reading.open()
            checkNotNull(state.reading.library).document(uid)
        }
        compose.setContent {
            AkaruiTheme(checkNotNull(state.appearance.value)) {
                Reader(state, state.reading, uid, {}, {}, {}, {})
            }
        }
        compose.waitUntil(12_000) { compose.onAllNodesWithTag("Reading body").fetchSemanticsNodes().isNotEmpty() }
        return document
    }

    private fun word(offset: Int): SemanticsNodeInteraction {
        val tag = "Reading word: $offset"
        compose.onNodeWithTag("Reading body").performScrollToNode(hasTestTag(tag))
        return compose.onNodeWithTag(tag).assertIsDisplayed()
    }

    @Test fun transcribedPriceKeepsItsOriginalSelectionAndTranslation() {
        val state = learner.state
        val bakery = "akarui:n5-003"
        val (original, displayed) = runBlocking {
            state.reading.open()
            val library = checkNotNull(state.reading.library)
            library.document(bakery) to library.document(bakery, hiraganaOnly = true)
        }
        val price = original.paragraphs.flatMap { it.pieces }.single { it.text == "百五十円" }
        val converted = displayed.paragraphs.flatMap { it.pieces }.single { it.start == price.start }
        assertEquals(price.end, converted.end)
        assertEquals(price.vocabularyId, converted.vocabularyId)
        assertEquals(price.kanji, converted.kanji)
        assertEquals("ひゃくごじゅうえん", converted.text)
        assertEquals(converted.text, converted.form?.pronunciation)
        assertEquals("150 yen", converted.form?.meaning)
        assertEquals(displayed.originalSummary.uid, original.summary.uid)
        assertTrue(displayed.paragraphs.flatMap { it.pieces }.all { it.ruby.isEmpty() && it.text.none { letter -> letter in 'ァ'..'ヺ' || letter in '一'..'鿿' } })
        val sentence = displayed.passages.select(converted)
        assertEquals("ひとつひゃくごじゅうえんです。", displayed.passages.excerpt(sentence).trim())
        assertEquals("It's 150 yen each.", displayed.passages.translation(sentence))

        compose.setContent {
            AkaruiTheme(checkNotNull(state.appearance.value)) {
                Reader(state, state.reading, bakery, {}, {}, {}, {}, hiraganaOnly = true)
            }
        }
        compose.waitUntil(12_000) { compose.onAllNodesWithTag("Reading body").fetchSemanticsNodes().isNotEmpty() }
        word(price.start).performTouchInput { longClick() }
        compose.onNodeWithText("Translate").performClick()
        compose.onNodeWithTag("Selection translation").assertTextEquals("It's 150 yen each.")
        compose.onNodeWithTag("Selection translation").saveLearningScreenshot("hiragana-amount", isModal = true)
    }

    @Test fun rubyAndLargeTypeStayInsideTheSamePriceTarget() {
        val state = learner.state
        val document = runBlocking {
            state.reading.open()
            checkNotNull(state.reading.library).document("akarui:n5-003")
        }
        val paragraph = document.paragraphs.single { row -> row.pieces.any { it.text == "百五十円" } }
        val price = paragraph.pieces.single { it.text == "百五十円" }
        assertEquals("150 yen", price.form?.meaning)
        assertTrue(price.ruby.isNotEmpty())
        compose.setContent {
            AkaruiTheme(checkNotNull(state.appearance.value)) {
                CompositionLocalProvider(LocalDensity provides Density(LocalDensity.current.density, 1.5f)) {
                    var selected by remember { mutableStateOf<PassageSelection?>(null) }
                    Column(Modifier.verticalScroll(rememberScrollState())) {
                        ReaderParagraph(
                            paragraph, 32.sp, FuriganaMode.All, state.reading.profile,
                            openWord = { selected = selected?.through(it) },
                            modifier = Modifier.fillMaxWidth(), selection = selected,
                            select = { selected = document.passages.select(it) },
                        )
                        selected?.let { androidx.compose.material3.Text(document.passages.translation(it) ?: "Unavailable") }
                    }
                }
            }
        }
        val amount = compose.onNodeWithTag("Reading word: ${price.start}")
        amount.performTouchInput { longClick(percentOffset(.12f, .12f)) }
        compose.onNodeWithText("It's 150 yen each.").assertExists()
        amount.performTouchInput { click(percentOffset(.9f, .75f)) }
        compose.onNodeWithText("150 yen").assertExists()
        compose.onRoot().saveLearningScreenshot("large-ruby-selection")
    }

    @Test fun tappedRequestKeepsItsLemma() {
        val document = shopping()
        val requests = document.paragraphs.flatMap { it.pieces }.filter { it.text == "ください" }
        assertEquals(2, requests.size)
        assertEquals(requests.first().vocabularyId, requests.last().vocabularyId)
        word(requests.last().start).performTouchInput { click() }
        compose.waitUntil(10_000) { compose.onAllNodesWithText("kudasai").fetchSemanticsNodes().isNotEmpty() }
        compose.onNodeWithText("please give me …").assertIsDisplayed()
        compose.onNodeWithText("Dictionary form: くださる", substring = true).assertExists()
        compose.onRoot().saveLearningScreenshot("shopping-request")
    }

    @Test fun priceIsOneTargetFromFirstToLastKana() {
        val document = shopping()
        val price = document.paragraphs.flatMap { it.pieces }.single { it.text == "さんびゃくえん" }
        assertEquals("さんびゃくえん", price.form?.pronunciation)
        val amount = word(price.start)
        amount.performTouchInput { click(percentOffset(.88f, .5f)) }
        compose.waitUntil(10_000) { compose.onAllNodesWithText("sanbyaku en").fetchSemanticsNodes().isNotEmpty() }
        compose.onNodeWithText("300 yen").assertIsDisplayed()
        compose.onRoot().saveLearningScreenshot("shopping-price")
    }

    @Test fun holdSelectsOnlyTheSecondSentenceAndTapAdjustsTheBoundary() {
        val document = shopping()
        val pieces = document.paragraphs.flatMap { it.pieces }
        val milk = pieces.single { it.text == "ぎゅうにゅう" }
        val request = pieces.last { it.text == "ください" }
        word(milk.start).performTouchInput { longClick() }
        compose.onNodeWithText("Translate").assertIsDisplayed()
        compose.onRoot().saveLearningScreenshot("shopping-selection")
        compose.onNodeWithText("Translate").performClick()
        compose.onNodeWithTag("Selection translation").assertTextEquals("And some milk too, please.”")
        compose.onNodeWithText("Close").performClick()
        word(request.start).performClick()
        compose.onNodeWithText("Translate").performClick()
        compose.onNodeWithText("Some milk too, please.").assertExists()
        compose.onNodeWithTag("Selection translation").saveLearningScreenshot("shopping-passage", isModal = true)
    }
}
