package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.ExampleSentence
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.ui.theme.Akarui

/** The card of a new word: the word with its reading above it, its sound, its meaning and an example. */
@Composable
fun WordCard(word: WordPresentation, speak: ((String) -> Unit)?, modifier: Modifier = Modifier) {
    Column(modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Furigana(word.segments, fontSize = 48.sp)
        SpeakerButton(word.reading, speak)
        Text(word.meaning, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink, textAlign = TextAlign.Center)

        word.example?.let { example ->
            Divider()
            WordExample(example)
        }
    }
}

@Composable
private fun WordExample(example: ExampleSentence) {
    Furigana(example.segments, fontSize = 22.sp, wraps = true)
    MutedText(example.translation, textAlign = TextAlign.Center)
}
