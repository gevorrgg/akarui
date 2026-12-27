package app.akarui.android.ui.session.questions

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.TextFieldColors
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Answers
import app.akarui.android.protocol.Question
import app.akarui.android.protocol.TypedText
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/**
 * Type the answer. For readings, romaji become kana as they are typed (the engine converts them,
 * the same way on every platform), so a phone without a Japanese keyboard works too.
 */
@Composable
fun TypingQuestionView(context: QuestionContext, question: Question.Typing) {
    val scope = rememberCoroutineScope()
    var typed by remember(question) { mutableStateOf("") }
    var kanaPreview by remember(question) { mutableStateOf("") }
    val focus = remember { FocusRequester() }
    val focusManager = LocalFocusManager.current
    val wantsKana = question.input == "kana" || question.input == "reading"

    LaunchedEffect(typed) {
        if (!wantsKana || typed.isEmpty()) {
            kanaPreview = ""
            return@LaunchedEffect
        }

        // Only a preview while typing: if it cannot be made, the typed text is judged as it is.
        kanaPreview = context.state.attempt("Showing the kana") {
            context.state.engine.send("text.to-kana", arguments("text" to typed, "isFinished" to false), TypedText.serializer())
        }?.kana.orEmpty()
    }

    LaunchedEffect(question) { focus.requestFocus() }

    fun submit() {
        if (typed.isBlank() || context.isAnswered) return
        focusManager.clearFocus()
        scope.launch {
            val answer = if (wantsKana) {
                context.state.attempt("Reading your answer") {
                    context.state.engine.send("text.to-kana", arguments("text" to typed.trim(), "isFinished" to true), TypedText.serializer())
                }?.kana ?: return@launch
            } else {
                typed.trim()
            }

            context.answer(Answers.typing(answer))
        }
    }

    PromptView(context, question.prompt)

    Column(
        Modifier.fillMaxWidth(),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        if (kanaPreview.isNotEmpty()) {
            JapaneseText(kanaPreview, fontSize = 28.sp)
        }

        OutlinedTextField(
            value = typed,
            onValueChange = { typed = it },
            modifier = Modifier.fillMaxWidth().focusRequester(focus),
            enabled = !context.isAnswered,
            singleLine = true,
            textStyle = TextStyle(fontSize = 22.sp, textAlign = TextAlign.Center, color = Akarui.colors.ink),
            placeholder = { Text(if (wantsKana) "Type the reading in romaji or kana" else "Type the answer") },
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Text, imeAction = ImeAction.Done, autoCorrectEnabled = false),
            keyboardActions = KeyboardActions(onDone = { submit() }),
            colors = answerFieldColors(context.isRight),
        )

        if (!context.isAnswered) {
            PrimaryButton("Check", onClick = ::submit, enabled = typed.isNotBlank())
        }
    }
}

/** The usual colours of a text field, or green once the answer in it was judged right. */
@Composable
private fun answerFieldColors(isRight: Boolean): TextFieldColors {
    val colors = Akarui.colors

    return if (isRight) {
        OutlinedTextFieldDefaults.colors(disabledContainerColor = colors.goodSoft, disabledBorderColor = colors.good, disabledTextColor = colors.ink)
    } else {
        OutlinedTextFieldDefaults.colors()
    }
}

/** Find words with the character. Only timed variants submit when the clock runs out. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun WordSprintView(context: QuestionContext, question: Question.WordSprint) {
    val scope = rememberCoroutineScope()
    var typed by remember(question) { mutableStateOf("") }
    val found = remember(question) { mutableStateListOf<String>() }
    val duration = question.timeLimitSeconds?.takeIf { it > 0 }
    var secondsLeft by remember(question) { mutableStateOf(duration ?: 0) }

    fun finish() = context.answer(Answers.wordSprint(found.toList()))

    LaunchedEffect(question, context.isAnswered) {
        if (duration == null) return@LaunchedEffect
        while (secondsLeft > 0 && !context.isAnswered) {
            delay(1000)
            secondsLeft -= 1
        }

        if (!context.isAnswered) {
            finish()
        }
    }

    fun tryWord() {
        scope.launch {
            val kana = context.state.attempt("Reading your word") {
                context.state.engine.send("text.to-kana", arguments("text" to typed.trim(), "isFinished" to true), TypedText.serializer())
            }?.kana ?: return@launch
            val match = question.acceptedWords.firstOrNull { it.text == typed.trim() || it.reading == kana }

            if (match != null && match.text !in found) {
                found.add(match.text)
            }

            typed = ""

            if (found.size >= question.goalCount) {
                finish()
            }
        }
    }

    BigCharacter(question.symbol)
    val count = "${found.size} of ${question.goalCount}"
    MutedText(if (duration == null) count else "$count · ${secondsLeft}s", Modifier.fillMaxWidth(), textAlign = TextAlign.Center)

    OutlinedTextField(
        value = typed,
        onValueChange = { typed = it },
        modifier = Modifier.fillMaxWidth(),
        enabled = !context.isAnswered,
        singleLine = true,
        placeholder = { Text("A word with ${question.symbol}, in kana or romaji") },
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Done, autoCorrectEnabled = false),
        keyboardActions = KeyboardActions(onDone = { tryWord() }),
    )

    FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        for (word in found) {
            JapaneseText(word, fontSize = 22.sp)
        }
    }

    if (!context.isAnswered) {
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            QuietButton("That is all I know", onClick = ::finish)
        }
    }
}

