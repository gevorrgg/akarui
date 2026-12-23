package app.akarui.android.ui.session.questions

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.VolumeUp
import androidx.compose.material3.FilledTonalIconButton
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.FuriganaSegment
import app.akarui.android.protocol.Prompt
import app.akarui.android.ui.components.CharacterCard
import app.akarui.android.ui.components.Furigana
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.ModelStroke
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.StrokeCanvas
import app.akarui.android.ui.components.StrokeScene
import app.akarui.android.ui.components.rememberStrokePaths
import app.akarui.android.ui.theme.Drawing
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.delay

/** What a question shows above its answers, for every kind of prompt. */
@Composable
fun PromptView(context: QuestionContext, prompt: Prompt) {
    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        when (prompt) {
            is Prompt.Card -> CardPrompt(context, prompt)
            is Prompt.Text -> TextPrompt(prompt)
            is Prompt.Pair -> {
                BigCharacter(prompt.symbol)
                Text(prompt.text, fontSize = 22.sp, color = Akarui.colors.ink, textAlign = TextAlign.Center)
            }
            is Prompt.Flash -> FlashPrompt(prompt)
            is Prompt.Audio -> AudioPrompt(context, prompt)
            is Prompt.Word -> WordPrompt(context, prompt)
            is Prompt.Sentence -> SentencePrompt(prompt, context.isAnswered)
            is Prompt.PartialKanji -> PartialKanjiPrompt(context, prompt)
            is Prompt.Family -> {
                BigCharacter(prompt.symbol)
                MutedText(prompt.relatives.joinToString("  "), fontSize = 22.sp)
            }
        }
    }
}

@Composable
fun BigCharacter(symbol: String) {
    JapaneseText(symbol, fontSize = Akarui.appearance.characterSize.sp)
}

@Composable
private fun CardPrompt(context: QuestionContext, prompt: Prompt.Card) {
    val card = context.findCard(prompt.symbol)

    if (card == null || !prompt.showsRows) {
        BigCharacter(prompt.symbol)
        return
    }

    CharacterCard(card.copy(words = emptyList()), context.speak)
}

@Composable
private fun TextPrompt(prompt: Prompt.Text) {
    if (prompt.isJapanese == true) {
        JapaneseText(prompt.text, fontSize = 40.sp)
    } else {
        Text(prompt.text, fontSize = 26.sp, color = Akarui.colors.ink, textAlign = TextAlign.Center)
    }

    prompt.note?.let { MutedText(it, textAlign = TextAlign.Center) }
}

/** The character for a moment only, then gone: recall from a glimpse. */
@Composable
private fun FlashPrompt(prompt: Prompt.Flash) {
    var isVisible by remember(prompt) { mutableStateOf(true) }

    LaunchedEffect(prompt) {
        delay(prompt.visibleMilliseconds.toLong())
        isVisible = false
    }

    val color = if (isVisible) Akarui.colors.ink else Akarui.colors.ink.copy(alpha = 0f)
    JapaneseText(prompt.symbol, fontSize = Akarui.appearance.characterSize.sp, color = color)
}

@Composable
private fun AudioPrompt(context: QuestionContext, prompt: Prompt.Audio) {
    FilledTonalIconButton(onClick = { context.state.speak(prompt.speech) }, modifier = Modifier) {
        Icon(Icons.AutoMirrored.Outlined.VolumeUp, contentDescription = "Listen again")
    }

    val wordText = prompt.wordText
    val shownWord = if (wordText != null && prompt.hiddenKanji != null) wordText.replace(prompt.hiddenKanji, "＿") else wordText
    shownWord?.let { JapaneseText(it, fontSize = 36.sp) }
    prompt.note?.let { MutedText(it, textAlign = TextAlign.Center) }
}

@Composable
private fun WordPrompt(context: QuestionContext, prompt: Prompt.Word) {
    val word = context.findWord(prompt.wordText)
    val showsReading = prompt.showsReading == true || context.isAnswered

    when {
        prompt.asKana != null -> JapaneseText(prompt.asKana, fontSize = 40.sp)
        word != null -> {
            val segments = word.segments.map { segment ->
                val isBlank = prompt.blank != null && segment.text.contains(prompt.blank) && !context.isAnswered
                val isHighlighted = prompt.highlight != null && segment.text.contains(prompt.highlight)
                val text = if (isBlank) segment.text.replace(prompt.blank!!, "＿") else segment.text

                FuriganaSegment(text, segment.reading, isTarget = isHighlighted)
            }

            Furigana(segments, fontSize = 40.sp, showsReadings = showsReading)

            if (context.isAnswered) {
                MutedText(word.meaning)
            }
        }
        else -> JapaneseText(prompt.wordText, fontSize = 40.sp)
    }

    prompt.note?.let { MutedText(it, textAlign = TextAlign.Center) }
}

@Composable
private fun SentencePrompt(prompt: Prompt.Sentence, isAnswered: Boolean) {
    Furigana(prompt.segments, fontSize = 26.sp, hidesTargetReading = !isAnswered, wraps = true)

    val showsTranslation = prompt.hidesTranslation != true || isAnswered

    if (showsTranslation) {
        MutedText(prompt.translation, textAlign = TextAlign.Center)
    }

    prompt.note?.let { MutedText(it, textAlign = TextAlign.Center) }
}

/** A kanji with some strokes missing: which character is it? */
@Composable
private fun PartialKanjiPrompt(context: QuestionContext, prompt: Prompt.PartialKanji) {
    val strokes = context.findStrokes(prompt.symbol)

    if (strokes == null) {
        BigCharacter(prompt.symbol)
        return
    }

    val paths = rememberStrokePaths(strokes.paths)
    val colors = Akarui.colors
    val shownStrokes = strokes.paths.indices
        .filter { context.isAnswered || it !in prompt.hiddenStrokes }
        .map { index ->
            val wasHidden = index in prompt.hiddenStrokes
            ModelStroke(index, if (wasHidden) colors.accent else colors.ink, Drawing.INK_WIDTH)
        }

    StrokeCanvas(paths, StrokeScene(strokes = shownStrokes), 200.dp)
    MutedText(prompt.note, textAlign = TextAlign.Center)
}
