package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.unit.TextUnit
import app.akarui.android.protocol.ExampleSentence
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.ui.theme.Akarui

/** The engine separates dictionary entries with spaces. Move whole words to the next line. */
@Composable
internal fun WordPreview(preview: String, fontSize: TextUnit, alignment: Alignment.Horizontal = Alignment.Start) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp, alignment)) {
        for (word in preview.split(' ')) JapaneseText(word, fontSize)
    }
}

/** The card of a new word: the word with its reading above it, its sound, its meaning and an example. */
@Composable
fun WordCard(word: WordPresentation, speak: ((String) -> Unit)?, modifier: Modifier = Modifier, openCharacter: ((String) -> Unit)? = null) {
    Column(modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        if (word.segments.isEmpty() || word.reading == word.text) {
            JapaneseText(word.text, fontSize = 44.sp)
            if (word.reading != word.text) JapaneseText(word.reading, fontSize = 22.sp)
        } else {
            Furigana(word.segments, fontSize = 44.sp, wraps = true)
        }
        SpeakerButton(word.reading, speak)
        Text(word.meaning, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink, textAlign = TextAlign.Center)

        val extraMeanings = word.meanings.drop(2)
        if (extraMeanings.isNotEmpty()) MutedText(extraMeanings.joinToString(" · "), textAlign = TextAlign.Center)
        if (word.kanji.isNotEmpty()) {
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally)) {
                for (character in word.kanji) {
                    val label = "${character.symbol} · ${character.meaning}"
                    if (openCharacter == null) MutedText(label)
                    else LinkButton(label, onClick = { openCharacter(character.symbol) })
                }
            }
        }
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
