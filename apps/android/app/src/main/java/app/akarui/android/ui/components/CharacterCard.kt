package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.VolumeUp
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.audio.readingOfSpeech
import app.akarui.android.protocol.CardPresentation
import app.akarui.android.protocol.ReadingPresentation
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.ui.theme.Akarui

/**
 * The card of one character: the character large, its meaning, one on'yomi and one kun'yomi (or
 * the kana's sound), each with a speaker, and real words that use it.
 */
@Composable
fun CharacterCard(card: CardPresentation, speak: ((String) -> Unit)?, modifier: Modifier = Modifier) {
    Column(modifier = modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        SymbolOrPicture(card)

        if (card.showsMeaning && card.meaning.isNotEmpty()) {
            Text(card.meaning, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
        }

        card.picture?.let { picture -> MutedText(picture.hint, textAlign = TextAlign.Center) }

        card.breakdown?.let { breakdown -> KanjiBreakdownView(breakdown) }

        card.kana?.let { kana ->
            MutedText("${kana.romaji} · ${kana.counterpartLabel} ${kana.counterpart}")
        }

        if (card.showsReadings) {
            Column(Modifier.fillMaxWidth().padding(top = 8.dp)) {
                for (reading in card.readings) {
                    ReadingRow(reading, card.showsRomaji, speak)
                }
            }
        }

        if (card.words.isNotEmpty()) {
            Divider()

            for (word in card.words) {
                WordRow(word, speak)
            }
        }
    }
}

/** The character large. A picture already has the character drawn on it, so it takes the place of the plain one. */
@Composable
private fun SymbolOrPicture(card: CardPresentation) {
    val characterSize = Akarui.appearance.characterSize

    if (card.picture != null) {
        KanjiPicture(card.symbol, card.picture, size = characterSize.dp)
    } else {
        JapaneseText(card.symbol, fontSize = characterSize.sp)
    }
}

@Composable
private fun ReadingRow(reading: ReadingPresentation, showsRomaji: Boolean, speak: ((String) -> Unit)?) {
    Row(Modifier.fillMaxWidth().padding(vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        MutedText(reading.label, Modifier.width(96.dp))

        Column(Modifier.weight(1f)) {
            Text(readingText(reading), fontSize = 22.sp, fontFamily = Akarui.appearance.characterFont, color = Akarui.colors.ink)

            if (showsRomaji && reading.romaji.isNotEmpty()) {
                MutedText(reading.romaji, fontSize = 13.sp)
            }
        }

        SpeakerButton(reading.spoken, speak)
    }
}

/** The stem, and the okurigana after it in a quieter colour, as dictionaries show it. */
@Composable
private fun readingText(reading: ReadingPresentation) = buildAnnotatedString {
    append(reading.stem)

    if (reading.okurigana.isNotEmpty()) {
        withStyle(SpanStyle(color = Akarui.colors.muted)) { append(reading.okurigana) }
    }
}

@Composable
fun WordRow(word: WordPresentation, speak: ((String) -> Unit)?) {
    Row(Modifier.fillMaxWidth().padding(vertical = 4.dp), verticalAlignment = Alignment.CenterVertically) {
        Furigana(word.segments, fontSize = 22.sp)
        Spacer(Modifier.width(14.dp))
        MutedText(word.meaning, Modifier.weight(1f))
        SpeakerButton(word.speech, speak)
    }
}

/** A speaker for one reading; hidden when the phone has no Japanese voice. */
@Composable
fun SpeakerButton(speech: String, speak: ((String) -> Unit)?) {
    if (speak == null) {
        return
    }

    IconButton(onClick = { speak(speech) }) {
        Icon(Icons.AutoMirrored.Outlined.VolumeUp, contentDescription = "Listen to ${readingOfSpeech(speech)}", tint = Akarui.colors.accent)
    }
}
