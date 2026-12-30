package app.akarui.android

import android.content.res.Configuration
import android.graphics.Bitmap
import android.graphics.Canvas
import android.os.Build
import android.util.TypedValue
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.ui.AkaruiApp
import app.akarui.android.ui.FirstFrame
import app.akarui.android.ui.LocalFirstFrame
import app.akarui.android.ui.legacyLaunchDrawable
import app.akarui.android.ui.theme.DesignTokens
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

    private fun launchContexts() = listOf(Configuration.UI_MODE_NIGHT_NO, Configuration.UI_MODE_NIGHT_YES).map { mode ->
        val configuration = Configuration(context.resources.configuration)
        configuration.uiMode = (configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK.inv()) or mode
        context.createConfigurationContext(configuration)
    }

    @Test fun launchFollowsTheAppEvenWhenTheDeviceUsesTheOppositeTheme() {
        val (light, dark) = launchContexts()
        val tokens = DesignTokens.load(context.assets)
        for (isDark in listOf(false, true)) {
            val device = if (isDark) light else dark
            val app = if (isDark) dark else light
            val page = app.getColor(R.color.page)
            assertNotEquals(device.getColor(R.color.page), page)
            assertEquals(tokens.colors("blue", isDark).page, androidx.compose.ui.graphics.Color(page))

            val bitmap = Bitmap.createBitmap(400, 800, Bitmap.Config.ARGB_8888)
            val launch = device.legacyLaunchDrawable(isDark)
            launch.setBounds(0, 0, bitmap.width, bitmap.height)
            launch.draw(Canvas(bitmap))
            assertEquals(page, bitmap.getPixel(0, 0))

            val theme = app.resources.newTheme().apply { applyStyle(R.style.Theme_Akarui_Launch, true) }
            val attribute = TypedValue()
            assertTrue(theme.resolveAttribute(android.R.attr.windowDisablePreview, attribute, true))
            assertEquals(Build.VERSION.SDK_INT < 31, attribute.data != 0)
            if (Build.VERSION.SDK_INT >= 31) {
                assertTrue(theme.resolveAttribute(android.R.attr.windowSplashScreenBackground, attribute, true))
                assertEquals(page, attribute.data)
            }
        }
    }

    @Test fun launchBrandingIsCentredAndVisibleInBothThemes() {
        for (themed in launchContexts()) {
            val launchTheme = themed.resources.newTheme().apply { applyStyle(R.style.Theme_Akarui_Launch, true) }
            val attribute = TypedValue()
            if (Build.VERSION.SDK_INT >= 31) {
                assertTrue(launchTheme.resolveAttribute(android.R.attr.windowSplashScreenBrandingImage, attribute, true))
                assertEquals(R.drawable.launch_wordmark, attribute.resourceId)
            } else {
                assertTrue(launchTheme.resolveAttribute(android.R.attr.windowBackground, attribute, true))
                assertEquals(R.drawable.launch_window, attribute.resourceId)
            }
            val wordmark = requireNotNull(themed.getDrawable(R.drawable.launch_wordmark))
            val bitmap = Bitmap.createBitmap(200, 80, Bitmap.Config.ARGB_8888)
            wordmark.setBounds(0, 0, bitmap.width, bitmap.height)
            wordmark.draw(Canvas(bitmap))
            val ink = themed.getColor(R.color.launch_wordmark)
            assertNotEquals(themed.getColor(R.color.page), ink)
            val columns = (0 until bitmap.width).filter { column ->
                (0 until bitmap.height).any { row -> bitmap.getPixel(column, row) == ink }
            }
            assertTrue(columns.isNotEmpty())
            assertEquals(bitmap.width / 2f, (columns.first() + columns.last() + 1) / 2f, 2f)
        }
    }

    @Test fun theSameCentredGlyphHasDifferentDayAndNightInk() {
        val strokes = launchContexts().map { themed ->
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
