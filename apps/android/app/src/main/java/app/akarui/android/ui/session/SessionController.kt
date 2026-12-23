package app.akarui.android.ui.session

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import app.akarui.android.AppState
import app.akarui.android.protocol.Feedback
import app.akarui.android.protocol.SessionStep
import app.akarui.android.protocol.arguments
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

    private var questionShownAt = 0L

    suspend fun start(onlySymbols: List<String>?) = show { state.engine.send("session.start", arguments("symbols" to onlySymbols), SessionStep.serializer()) }

    suspend fun goOn() = show { state.engine.send("session.continue", arguments(), SessionStep.serializer()) }

    suspend fun markAsKnown() = show { state.engine.send("session.mark-known", arguments(), SessionStep.serializer()) }

    suspend fun rate(rating: String) = show { state.engine.send("session.rate", arguments("rating" to rating), SessionStep.serializer()) }

    suspend fun answer(answer: JsonElement) = judge(answer, hasGivenUp = false)

    suspend fun giveUp() = judge(JsonNull, hasGivenUp = true)

    /** Ends the session early; the engine answers with a summary when there is something to sum up. */
    suspend fun close(): SessionStep? {
        state.speech.stop()
        val closingStep = state.engine.send("session.close", arguments(), SessionStep.serializer())

        return if (closingStep.isSummary) closingStep else null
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
            state.playEffect(judged.soundEffect)
            judged.speakNow?.let(::speakIfAutomatic)
        } finally {
            isBusy = false
        }
    }

    private suspend fun show(next: suspend () -> SessionStep) {
        isBusy = true

        try {
            val nextStep = next()
            state.speech.stop()
            feedback = null
            step = nextStep
            questionShownAt = System.currentTimeMillis()
            nextStep.speakNow?.let(::speakIfAutomatic)
        } finally {
            isBusy = false
        }
    }

    private fun speakIfAutomatic(text: String) {
        val playsAutomatically = state.settings.value?.sound?.playsAutomatically ?: false

        if (playsAutomatically) {
            state.speak(text)
        }
    }
}
