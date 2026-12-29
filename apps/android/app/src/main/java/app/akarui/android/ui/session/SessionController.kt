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
import kotlinx.coroutines.delay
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
    private var pendingIntroduction: SessionStep? = null

    /** Called from the card's first composed frame, never from a loading screen.
     * The outgoing frame can stay composed during a slide, so also check ownership. */
    suspend fun introductionAppeared(card: SessionStep) {
        if (pendingIntroduction !== card) return
        delay(card.speakAfterMs ?: return)
        if (pendingIntroduction !== card) return
        pendingIntroduction = null
        val sound = state.settings.value?.sound ?: return
        state.speech.speak(card.speakNow ?: return, sound.speed, 1, sound.voiceName)
    }

    fun replayIntroduction(card: SessionStep, text: String) {
        if (step !== card || isBusy) return
        pendingIntroduction = null
        state.speak(text)
    }

    suspend fun start(onlySymbols: List<String>?, focus: SessionFocus? = null) = show {
        state.marks.awaitWrites()
        state.engine.send("session.start", (focus ?: SessionFocus()).request(onlySymbols), SessionStep.serializer())
    }

    /** Goes on after a new card or an answer. [wasRight] counts a typed answer the engine missed as right. */
    suspend fun goOn(wasRight: Boolean = false) = show {
        val request = if (wasRight) arguments("wasRight" to true) else arguments()
        state.engine.send("session.continue", request, SessionStep.serializer())
    }

    suspend fun markAsKnown(visibleStep: SessionStep) {
        if (step !== visibleStep || feedback != null) return
        show { state.engine.send("session.mark-known", arguments(), SessionStep.serializer()) }
    }

    /** A departing timer or pad must never answer the question after a skip. */
    suspend fun answer(visibleStep: SessionStep, answer: JsonElement) {
        if (step === visibleStep) judge(answer, hasGivenUp = false)
    }

    suspend fun giveUp(visibleStep: SessionStep) {
        if (step === visibleStep) judge(JsonNull, hasGivenUp = true)
    }

    /**
     * End and refresh exactly once. System Back saves the same work without briefly showing
     * the early-finish summary during the slide back to the launching page.
     */
    suspend fun close(showSummary: Boolean = true): SessionStep? {
        isBusy = true
        stop()

        val closingStep = try {
            state.engine.send("session.close", arguments(), SessionStep.serializer())
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            null
        }

        refreshCourse()
        isBusy = false

        if (!showSummary || closingStep == null || !closingStep.isSummary) {
            return null
        }

        step = closingStep
        feedback = null
        return closingStep
    }

    fun stop() {
        pendingIntroduction = null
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
            val marksVersion = state.marks.version
            val judged = state.engine.send("session.answer", request, Feedback.serializer())

            state.marks.acceptReview(judged.mark, marksVersion)
            for (target in judged.markedTargets) state.marks.acceptReview(target.mark, marksVersion)
            feedback = judged
            failure = null
            state.playEffect(judged.soundEffect)
            judged.speakNow?.let(state::speak)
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
        stop()

        try {
            val marksVersion = state.marks.version
            val nextStep = next()
            state.marks.acceptReview(nextStep.mark, marksVersion)
            if (nextStep.isSummary) {
                refreshCourse()
            }
            pendingIntroduction = nextStep.takeIf { it.speakAfterMs != null }
            feedback = null
            failure = null
            step = nextStep
            questionShownAt = System.currentTimeMillis()
            // The engine already applies autoplay preferences, except when audio is the question.
            if (nextStep.speakAfterMs == null) nextStep.speakNow?.let(state::speak)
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
}
