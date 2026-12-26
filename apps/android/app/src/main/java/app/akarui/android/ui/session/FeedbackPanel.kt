package app.akarui.android.ui.session

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.CorrectAnswer
import app.akarui.android.protocol.Feedback
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.components.SpeakerButton
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/**
 * What stands below an answered question. A right answer needs nothing but Continue: the question
 * itself shows it in green. After a miss: the correct answer with its sound, one line of
 * explanation, and for typed answers "I was right".
 *
 * @param speak Plays Japanese text, or null when the device has no voice for it.
 * @param onContinue Goes on; true when the learner says the typed answer was right after all.
 */
@Composable
fun FeedbackPanel(feedback: Feedback, speak: ((String) -> Unit)?, onContinue: (wasRight: Boolean) -> Unit) {
    if (feedback.isPassed) {
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            ContinueButton(onContinue)
        }
    } else {
        MissPanel(feedback, speak, onContinue)
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun MissPanel(feedback: Feedback, speak: ((String) -> Unit)?, onContinue: (wasRight: Boolean) -> Unit) {
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .background(Akarui.colors.surface, RoundedCornerShape(Radius.card))
            .padding(horizontal = 20.dp, vertical = 16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        CorrectAnswerRow(feedback.correctAnswer, speak)

        if (feedback.explanation.isNotEmpty()) {
            Text(feedback.explanation, color = Akarui.colors.ink)
        }

        FlowRow(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.End),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            if (feedback.canBeOverruled) {
                QuietButton("I was right", onClick = { onContinue(true) })
            }

            ContinueButton(onContinue)
        }
    }
}

/** The word or character, its reading and meaning, and a speaker. */
@Composable
private fun CorrectAnswerRow(answer: CorrectAnswer, speak: ((String) -> Unit)?) {
    BoxWithConstraints(Modifier.fillMaxWidth()) {
        val stack = maxWidth < 300.dp || answer.text.length > 3
        Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
            if (stack) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    JapaneseText(answer.text, fontSize = 28.sp, modifier = Modifier.weight(1f))
                    SpeakerButton(answer.speech, speak)
                }
            }
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                if (!stack) JapaneseText(answer.text, fontSize = 36.sp)
                Column(Modifier.weight(1f)) {
                    if (answer.reading.isNotEmpty()) {
                        Text(answer.reading, fontSize = 17.sp, fontFamily = Akarui.appearance.characterFont, color = Akarui.colors.ink)
                    }
                    Text(answer.meaning, fontSize = 17.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
                }
                if (!stack) SpeakerButton(answer.speech, speak)
            }
        }
    }
}

/** Takes the focus, so that Enter on a connected keyboard goes on. */
@Composable
private fun ContinueButton(onContinue: (wasRight: Boolean) -> Unit) {
    val focus = remember { FocusRequester() }

    LaunchedEffect(Unit) { focus.requestFocus() }
    PrimaryButton("Continue", onClick = { onContinue(false) }, modifier = Modifier.focusRequester(focus))
}
