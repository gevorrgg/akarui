package app.akarui.android

import android.os.SystemClock
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.test.ext.junit.runners.AndroidJUnit4
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.AkaruiApp
import app.akarui.android.ui.session.SessionController
import kotlinx.coroutines.*
import org.junit.After
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import java.util.concurrent.CopyOnWriteArrayList

/** Real QuickJS, card controls and speech service. No learner database is shared with the app. */
@RunWith(AndroidJUnit4::class)
class IntroductionAudioTest {
    @get:Rule val compose = createComposeRule()
    private val learner = TestLearner()
    private val state get() = learner.state
    private val requests = CopyOnWriteArrayList<String>()

    @After fun close() = learner.close()

    @Test fun firstCardPlaysOnceAcrossBookmarkChanges() {
        state.speech.onRequest = { requests.add(it) }
        compose.setContent { AkaruiApp(state) }
        compose.waitUntil(20_000) { compose.onAllNodesWithText("Start Learning").fetchSemanticsNodes().isNotEmpty() }
        compose.onNodeWithText("Start Learning").performClick()
        compose.waitUntil(15_000) { compose.onAllNodesWithText("Got it").fetchSemanticsNodes().isNotEmpty() }
        compose.onNodeWithContentDescription("Save").performClick()
        compose.waitUntil(5_000) { requests.isNotEmpty() }
        compose.onNodeWithContentDescription("Mark as difficult").performClick()
        compose.waitForIdle()
        SystemClock.sleep(650)
        // Kana pronunciation keys are shared between scripts.
        assertEquals(listOf("ア"), requests.toList())
    }

    @Test fun markingKnownCancelsSpeechAndRejectsLateAnswersFromThePreviousQuestion() = runBlocking {
        state.speech.onRequest = { requests.add(it) }
        withContext(Dispatchers.Main) {
            val controller = SessionController(state)
            controller.start(listOf("日", "月"))
            controller.goOn()
            val drawing = checkNotNull(controller.step)
            assertTrue(drawing.isQuestion && drawing.canMarkKnown)
            controller.markAsKnown(drawing)
            val next = checkNotNull(controller.step)
            assertEquals("月", next.card?.symbol)
            val pending = launch(start = CoroutineStart.UNDISPATCHED) { controller.introductionAppeared(next) }
            controller.giveUp(drawing)
            controller.markAsKnown(drawing)
            assertSame(next, controller.step)
            assertNull(controller.feedback)
            controller.markAsKnown(next)
            assertEquals(false, controller.step?.summary?.isEmpty)
            pending.join()
            assertTrue(requests.isEmpty())
        }
    }

    @Test fun theVisibleWordWaitsAndManualPlayOrLeavingWins() = runBlocking {
        state.speech.onRequest = { requests.add(it) }
        withContext(Dispatchers.Main) {
            for (action in listOf("manual", "close", "visible", "continue")) {
                requests.clear()
                val controller = SessionController(state)
                controller.start(null, SessionFocus(wordId = "word:ありがとう"))
                val card = checkNotNull(controller.step)
                assertTrue("$action: ${card.kind}", card.isWordIntroduction)
                val shownAt = SystemClock.elapsedRealtime()
                val pending = launch(start = CoroutineStart.UNDISPATCHED) { controller.introductionAppeared(card) }
                assertTrue(requests.isEmpty())
                when (action) {
                    "manual" -> controller.replayIntroduction(card, "ありがとう")
                    "continue" -> controller.goOn()
                    "close" -> controller.close()
                    else -> {
                        delay(200)
                        assertTrue(requests.isEmpty())
                    }
                }
                pending.join()
                if (action == "visible") assertTrue(SystemClock.elapsedRealtime() - shownAt >= 480)
                controller.introductionAppeared(card)
                val expected = if (action == "visible" || action == "manual") listOf("ありがとう") else emptyList()
                assertEquals(action, expected, requests.toList())
                if (action != "close") controller.close()
            }
        }
    }
}
