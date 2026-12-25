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
import app.akarui.android.protocol.CardPresentation
import app.akarui.android.protocol.ReadingPresentation
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.ui.theme.Akarui

/** Fits beside the largest character on a narrow phone. */
private val PICTURE_SIZE = 120.dp

/**
 * The card of one character: the character large, its meaning, one on'yomi and one kun'yomi (or
 * the kana's sound), each with a speaker, and real words that use it.
 */
@Composable
fun CharacterCard(card: CardPresentation, speak: ((String) -> Unit)?, modifier: Modifier = Modifier) {
    Column(modifier = modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        SymbolWithPicture(card)

        if (card.showsMeaning && card.meaning.isNotEmpty()) {
            Text(card.meaning, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
        }

        card.picture?.let { picture -> MutedText(picture.hint, textAlign = TextAlign.Center) }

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

/** The character large, and beside it the picture that helps to remember it, if it has one. */
@Composable
private fun SymbolWithPicture(card: CardPresentation) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(16.dp)) {
        JapaneseText(card.symbol, fontSize = Akarui.appearance.characterSize.sp)
        card.picture?.let { picture -> KanjiPicture(picture, size = PICTURE_SIZE) }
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
        SpeakerButton(word.reading, speak)
    }
}

/** A speaker for one reading; hidden when the phone has no Japanese voice. */
@Composable
fun SpeakerButton(text: String, speak: ((String) -> Unit)?) {
    if (speak == null) {
        return
    }

    IconButton(onClick = { speak(text) }) {
        Icon(Icons.AutoMirrored.Outlined.VolumeUp, contentDescription = "Listen to $text", tint = Akarui.colors.accent)
    }
}
