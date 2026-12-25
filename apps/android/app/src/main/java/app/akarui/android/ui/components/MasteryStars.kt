package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Mastery
import app.akarui.android.ui.theme.Akarui

/** The stars of a character: one for each thing the learner can do with it, the others faint. */
@Composable
fun MasteryStars(starCount: Int, mostStars: Int, fontSize: TextUnit, modifier: Modifier = Modifier) {
    val colors = Akarui.colors
    val stars = buildAnnotatedString {
        withStyle(SpanStyle(color = colors.accent)) { append("★".repeat(starCount)) }
        withStyle(SpanStyle(color = colors.ghost)) { append("★".repeat(mostStars - starCount)) }
    }

    Text(stars, modifier.clearAndSetSemantics { contentDescription = spokenStars(starCount, mostStars) }, fontSize = fontSize)
}

/** The stars, and what is known and comes next. */
@Composable
fun MasteryStarsWithDescription(mastery: Mastery) {
    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(2.dp)) {
        MasteryStars(mastery.starCount, mastery.mostStars, fontSize = 22.sp)
        MutedText(mastery.description, fontSize = 13.sp, textAlign = TextAlign.Center)
    }
}

/** How a screen reader says the stars. */
fun spokenStars(starCount: Int, mostStars: Int): String = "$starCount of $mostStars stars"
