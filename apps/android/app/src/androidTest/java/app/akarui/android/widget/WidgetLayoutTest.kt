package app.akarui.android.widget

import android.view.View
import android.widget.FrameLayout
import android.widget.TextView
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.R
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import kotlin.math.roundToInt

/** Exercise the app's actual RemoteViews, not a Compose preview. This does not allocate a launcher id. */
@RunWith(AndroidJUnit4::class)
class WidgetLayoutTest {
    private val instrumentation = InstrumentationRegistry.getInstrumentation()
    private val context = instrumentation.targetContext
    private fun pixels(dp: Int) = (context.resources.displayMetrics.density * dp).roundToInt()

    @Test fun disclosureNeverMovesTheArrowsOrLeaksTheAnswerBeforeATap() {
        val source = WidgetSource("test", "My Kanji", listOf("山", "日"))
        val cards = WidgetStore(context).catalog.cards
        instrumentation.runOnMainSync {
            for (width in listOf(136, 278)) {
                for (revealed in listOf(false, true)) {
                    val page = page(source, cards, width, revealed)
                    val back = page.findViewById<View>(R.id.deck_back)
                    val next = page.findViewById<View>(R.id.deck_next)
                    val face = page.findViewById<View>(R.id.deck_face)
                    assertEquals(page.height.toFloat(), (back.top + back.bottom).toFloat(), 1f)
                    assertEquals(back.top, next.top)
                    assertEquals(back.left, page.width - next.right)
                    assertTrue(back.width >= pixels(44))
                    assertTrue(next.left >= face.right && back.right <= face.left)
                    val readings = page.findViewById<TextView>(R.id.deck_readings)
                    val answer = page.findViewById<TextView>(R.id.deck_answer)
                    if (revealed) {
                        assertTrue(readings.text.contains("サン") && readings.text.contains("やま"))
                        assertTrue(answer.text.isNotEmpty())
                        assertTrue(face.contentDescription.contains("On’yomi"))
                        assertTrue(face.contentDescription.contains("Kun’yomi"))
                    } else {
                        assertEquals("", answer.text)
                        assertEquals("", readings.text)
                        assertFalse(face.contentDescription.contains("やま"))
                    }
                }
            }
        }
    }

    @Test fun oneLongWordGetsTheFullFaceWithoutNavigationTargets() {
        val spelling = "美術館"
        val source = WidgetSource("words", "Art", listOf(spelling), words = true)
        val words = mapOf(spelling to WidgetAnswer("びじゅつかん", "art museum"))
        instrumentation.runOnMainSync {
            val page = page(source, words, 136, true)
            assertEquals(View.GONE, page.findViewById<View>(R.id.deck_back).visibility)
            assertEquals(View.GONE, page.findViewById<View>(R.id.deck_next).visibility)
            assertEquals(page.width, page.findViewById<View>(R.id.deck_face).width)
            assertEquals(spelling, page.findViewById<TextView>(R.id.deck_character).text)
            assertEquals("びじゅつかん", page.findViewById<TextView>(R.id.deck_readings).text)
        }
    }

    private fun page(source: WidgetSource, cards: Map<String, WidgetAnswer>, width: Int, revealed: Boolean): View {
        val cursor = DeckCursor(source.id, answerByDefault = revealed).reconcile(source)
        val page = DeckViews(context, -1, cursor, cards).page(source, 0).apply(context, FrameLayout(context))
        page.measure(View.MeasureSpec.makeMeasureSpec(pixels(width), View.MeasureSpec.EXACTLY),
            View.MeasureSpec.makeMeasureSpec(pixels(145), View.MeasureSpec.EXACTLY))
        page.layout(0, 0, page.measuredWidth, page.measuredHeight)
        return page
    }
}
