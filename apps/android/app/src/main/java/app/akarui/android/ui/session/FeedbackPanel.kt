package app.akarui.android.ui.session

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Feedback
import app.akarui.android.protocol.RatingChoice
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/**
 * What the engine made of the answer: right or not, why, the character to remember, and when it
 * comes back. Continue accepts the suggested rating; the others are there for those who want them.
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun FeedbackPanel(feedback: Feedback, onRate: (String) -> Unit, onOpenCharacter: (String) -> Unit) {
    val colors = Akarui.colors
    var showsRatings by remember(feedback) { mutableStateOf(false) }
    val suggested = feedback.ratings.firstOrNull { it.rating == feedback.suggestedRating }

    Column(
        modifier = Modifier
            .fillMaxWidth()
            .background(colors.toneSoft(feedback.tone), RoundedCornerShape(Radius.card))
            .padding(horizontal = 22.dp, vertical = 18.dp),
        verticalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        Text(feedback.headline, fontSize = 20.sp, fontWeight = FontWeight.SemiBold, color = colors.tone(feedback.tone))

        val line = feedback.characterLine
        val readings = line.readings.joinToString(" · ") { it.stem + it.okurigana }
        Text(
            "${line.symbol}  ${line.meaning}  $readings",
            color = colors.ink,
            fontFamily = Akarui.appearance.characterFont,
            modifier = Modifier.padding(vertical = 2.dp),
        )

        listOf(feedback.note, feedback.confusionText, feedback.trapAdvice)
            .filter { it.isNotEmpty() }
            .forEach { MutedText(it) }

        if (feedback.reason.isNotEmpty()) {
            MutedText(feedback.reason, fontSize = 13.sp)
        }

        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.padding(top = 6.dp)) {
            PrimaryButton(continueLabel(suggested), onClick = { onRate(feedback.suggestedRating) })

            if (showsRatings) {
                for (rating in feedback.ratings.filter { it.rating != feedback.suggestedRating }) {
                    QuietButton("${rating.label} · ${rating.intervalText}", onClick = { onRate(rating.rating) })
                }
            } else if (feedback.ratings.size > 1) {
                LinkButton("Rate it myself", onClick = { showsRatings = true })
            }

            LinkButton("About ${line.symbol}", onClick = { onOpenCharacter(line.symbol) })
        }
    }
}

private fun continueLabel(suggested: RatingChoice?): String {
    if (suggested == null) {
        return "Continue"
    }

    return "Continue · ${suggested.intervalText}"
}
