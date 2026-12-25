package app.akarui.android.ui.session.questions

import androidx.compose.runtime.Composable
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.rememberCoroutineScope
import app.akarui.android.AppState
import app.akarui.android.protocol.CardPresentation
import app.akarui.android.protocol.Feedback
import app.akarui.android.protocol.Question
import app.akarui.android.protocol.SessionStep
import app.akarui.android.protocol.StrokePresentation
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.ui.session.SessionController
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonElement

/**
 * What a question view needs: the app, the step with the cards, words and strokes it refers to,
 * the feedback once judged, and a way to answer once.
 */
@Immutable
class QuestionContext(
    val state: AppState,
    val step: SessionStep,
    val feedback: Feedback?,
    private val submit: (JsonElement) -> Unit,
) {
    val isAnswered: Boolean get() = feedback != null

    /** Whether the answer was judged right: the question then shows it in green. */
    val isRight: Boolean get() = feedback?.isPassed == true

    val isMissed: Boolean get() = feedback?.isPassed == false

    fun answer(answer: JsonElement) {
        if (!isAnswered) {
            submit(answer)
        }
    }

    fun findCard(symbol: String): CardPresentation? = step.resources?.cards?.get(symbol)

    fun findWord(text: String): WordPresentation? = step.resources?.words?.get(text)

    fun findStrokes(symbol: String): StrokePresentation? = step.resources?.strokes?.get(symbol)

    fun findComponentName(component: String): String = step.resources?.componentNames?.get(component).orEmpty()

    val speak: ((String) -> Unit)? get() = if (state.speech.isAvailable) state::speak else null
}

/** Shows the question in the view for its kind. */
@Composable
fun QuestionHost(state: AppState, step: SessionStep, session: SessionController) {
    val scope = rememberCoroutineScope()
    val question = step.question ?: return
    val context = QuestionContext(state, step, session.feedback) { answer -> scope.launch { session.answer(answer) } }

    LaunchedEffect(step) {
        val opensWithSpeech = question.opensWithSpeech == true

        if (opensWithSpeech) {
            question.speech?.let(state::speak)
        }
    }

    when (question) {
        is Question.Choice -> ChoiceQuestionView(context, question)
        is Question.Selection -> SelectionQuestionView(context, question)
        is Question.Typing -> TypingQuestionView(context, question)
        is Question.WordSprint -> WordSprintView(context, question)
        is Question.Drawing -> DrawingQuestionView(context, question)
        is Question.WordDrawing -> WordDrawingView(context, question)
        is Question.StrokeOrder -> StrokeOrderQuestionView(context, question)
        is Question.CardRecall -> CardRecallView(context, question)
        is Question.Proofreading -> ProofreadingView(context, question)
        is Question.Pairing -> PairingView(context, question)
        is Question.Tiles -> TilesView(context, question)
        is Question.Passage -> PassageView(context, question)
    }
}
