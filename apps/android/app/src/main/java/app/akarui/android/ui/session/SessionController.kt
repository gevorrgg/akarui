package app.akarui.android.ui.session

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.akarui.android.AppState
import app.akarui.android.protocol.Feedback
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.SessionStep
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.CancellationException
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonNull

/**
 * One study session, step by step, as on the desktop (StudySession.cs): the engine decides what
 * comes next; this keeps the step on screen, times the answer and plays what should be heard.
 */
class SessionController(private val state: AppState) {
    var step by mutableStateOf<SessionStep?>(null)
        private set

    var feedback by mutableStateOf<Feedback?>(null)
        private set

    var isBusy by mutableStateOf(false)
        private set

    /** Why the last step could not be shown or judged; the session stays where it was. */
    var failure by mutableStateOf<String?>(null)
        private set

    private var questionShownAt = 0L

    suspend fun start(onlySymbols: List<String>?, focus: SessionFocus? = null) = show {
        state.engine.send("session.start", (focus ?: SessionFocus()).request(onlySymbols), SessionStep.serializer())
    }

    /** Goes on after a new card or an answer. [wasRight] counts a typed answer the engine missed as right. */
    suspend fun goOn(wasRight: Boolean = false) = show {
        val request = if (wasRight) arguments("wasRight" to true) else arguments()
        state.engine.send("session.continue", request, SessionStep.serializer())
    }

    suspend fun markAsKnown() = show { state.engine.send("session.mark-known", arguments(), SessionStep.serializer()) }

    suspend fun answer(answer: JsonElement) = judge(answer, hasGivenUp = false)

    suspend fun giveUp() = judge(JsonNull, hasGivenUp = true)

    /**
     * Ends the session early. When there is something to sum up the engine answers with a summary,
     * which is shown; otherwise null, and the session screen closes. Closing always works, even if
     * the engine cannot sum up.
     */
    suspend fun close(): SessionStep? {
        state.speech.stop()

        val closingStep = try {
            state.engine.send("session.close", arguments(), SessionStep.serializer())
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            null
        }

        refreshCourse()

        if (closingStep == null || !closingStep.isSummary) {
            return null
        }

        step = closingStep
        feedback = null

        return closingStep
    }

    fun stop() {
        state.speech.stop()
    }

    private suspend fun judge(answer: JsonElement, hasGivenUp: Boolean) {
        if (isBusy || feedback != null) {
            return
        }

        isBusy = true

        try {
            val milliseconds = System.currentTimeMillis() - questionShownAt
            val request = arguments("answer" to answer, "hasGivenUp" to hasGivenUp, "milliseconds" to milliseconds)
            val judged = state.engine.send("session.answer", request, Feedback.serializer())

            feedback = judged
            failure = null
            state.playEffect(judged.soundEffect)
            judged.speakNow?.let(::speakIfAutomatic)
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            failure = error.message ?: error.toString()
        } finally {
            isBusy = false
        }
    }

    private suspend fun show(next: suspend () -> SessionStep) {
        // A second tap while the next step is on its way would skip a step.
        if (isBusy) {
            return
        }

        isBusy = true

        try {
            val nextStep = next()
            if (nextStep.isSummary) {
                refreshCourse()
            }
            state.speech.stop()
            feedback = null
            failure = null
            step = nextStep
            questionShownAt = System.currentTimeMillis()
            nextStep.speakNow?.let(::speakIfAutomatic)
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            failure = error.message ?: error.toString()
        } finally {
            isBusy = false
        }
    }

    /** Closing may change a course or an exam record, even without a regular graded answer. */
    private suspend fun refreshCourse() {
        state.attempt("Refreshing progress") { state.reloadAfterProgressChange() }
    }

    private fun speakIfAutomatic(text: String) {
        val playsAutomatically = state.settings.value?.sound?.playsAutomatically ?: false

        if (playsAutomatically) {
            state.speak(text)
        }
    }
}
