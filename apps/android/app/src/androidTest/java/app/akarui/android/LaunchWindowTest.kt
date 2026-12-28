package app.akarui.android

import android.content.res.Configuration
import android.graphics.Bitmap
import android.graphics.Canvas
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.ui.AkaruiApp
import app.akarui.android.ui.FirstFrame
import app.akarui.android.ui.LocalFirstFrame
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test

/** Exercise real launch resources and the failing-engine branch without opening a learner database. */
class LaunchWindowTest {
    @get:Rule val compose = createComposeRule()
    private val context = InstrumentationRegistry.getInstrumentation().targetContext

    @Test fun openingHasNoStatusCopyAndFailureImmediatelyReleasesTheFirstFrame() {
        val state = AppState(context, openDatabase = { error("Test storage unavailable") })
        val first = FirstFrame()
        try {
            compose.setContent { CompositionLocalProvider(LocalFirstFrame provides first) { AkaruiApp(state) } }
            compose.onNodeWithText("Getting ready…").assertDoesNotExist()
            compose.runOnIdle { assertFalse(first.shouldDraw(hasProblem = false)) }
            runBlocking { state.start(false) }
            compose.onNodeWithText("Akarui could not start: Test storage unavailable").assertIsDisplayed()
            compose.runOnIdle { assertTrue(first.shouldDraw(hasProblem = false)) }
        } finally {
            state.speech.close()
        }
    }

    @Test fun theSameCentredGlyphHasDifferentDayAndNightInk() {
        val strokes = listOf(Configuration.UI_MODE_NIGHT_NO, Configuration.UI_MODE_NIGHT_YES).map { mode ->
            val configuration = Configuration(context.resources.configuration)
            configuration.uiMode = (configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK.inv()) or mode
            val themed = context.createConfigurationContext(configuration)
            val brush = requireNotNull(themed.getDrawable(R.drawable.launch_brush))
            val bitmap = Bitmap.createBitmap(288, 288, Bitmap.Config.ARGB_8888)
            brush.setBounds(0, 0, bitmap.width, bitmap.height)
            brush.draw(Canvas(bitmap))
            val ink = themed.getColor(R.color.launch_ink)
            assertNotEquals(themed.getColor(R.color.page), ink)
            val pixels = (0 until bitmap.width * bitmap.height).filter {
                bitmap.getPixel(it % bitmap.width, it / bitmap.width) == ink
            }
            assertTrue(pixels.isNotEmpty())
            assertTrue(pixels.all { it % bitmap.width in 82..206 && it / bitmap.width in 82..206 })
            ink to pixels
        }
        assertNotEquals(strokes.first().first, strokes.last().first)
        assertEquals(strokes.first().second, strokes.last().second)
    }
}
