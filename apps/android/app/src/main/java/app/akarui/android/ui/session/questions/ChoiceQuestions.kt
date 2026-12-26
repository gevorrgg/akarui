package app.akarui.android.ui.session.questions

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.AnswerOption
import app.akarui.android.protocol.Answers
import app.akarui.android.protocol.Question
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** How an option looks: as it is, chosen, right, wrong, or of no further interest. */
enum class OptionLook { Plain, Chosen, Right, Wrong, Dimmed }

/**
 * One answer to tap. Japanese options are shown in the character typeface, larger. What each option
 * stands for appears only after a miss, to compare them.
 */
@Composable
fun OptionButton(
    option: AnswerOption,
    look: OptionLook,
    enabled: Boolean,
    modifier: Modifier = Modifier,
    showsExplanation: Boolean = false,
    onClick: () -> Unit,
) {
    val colors = Akarui.colors
    val (background, edge) = when (look) {
        OptionLook.Plain, OptionLook.Dimmed -> colors.surface to colors.ghost
        OptionLook.Chosen -> colors.accentSoft to colors.accent
        OptionLook.Right -> colors.goodSoft to colors.good
        OptionLook.Wrong -> colors.missedSoft to colors.missed
    }

    val isJapanese = option.style != "text"
    val shape = RoundedCornerShape(Radius.option)

    Column(
        modifier = modifier
            .heightIn(min = Akarui.appearance.rowHeight + 6.dp)
            .alpha(if (look == OptionLook.Dimmed) 0.55f else 1f)
            .background(background, shape)
            .border(BorderStroke(1.5.dp, edge), shape)
            .clickable(enabled = enabled, onClick = onClick)
            .padding(horizontal = 18.dp, vertical = 12.dp),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        val textStyle = if (isJapanese) {
            TextStyle(fontFamily = Akarui.appearance.characterFont, fontSize = 26.sp, color = colors.ink)
        } else {
            TextStyle(fontSize = 16.sp, color = colors.ink)
        }

        Text(option.label, style = textStyle, textAlign = TextAlign.Center)

        val explanation = option.explanation

        if (explanation != null && showsExplanation) {
            MutedText(explanation, fontSize = 13.sp, textAlign = TextAlign.Center)
        }
    }
}

/** How an option looks once the answer is judged: the solution green, a wrong choice red. */
fun lookAfterAnswer(isAnswered: Boolean, value: String, chosen: Set<String>, solutions: Set<String>): OptionLook {
    val isChosen = value in chosen
    val isSolution = value in solutions

    return when {
        !isAnswered && isChosen -> OptionLook.Chosen
        !isAnswered -> OptionLook.Plain
        isSolution -> OptionLook.Right
        isChosen -> OptionLook.Wrong
        else -> OptionLook.Dimmed
    }
}

/** Options in a list, or in a grid when they are short (single characters, kana). */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun OptionLayout(isGrid: Boolean, content: @Composable (Modifier) -> Unit) {
    if (isGrid) {
        BoxWithConstraints(Modifier.fillMaxWidth()) {
            val tile = if (maxWidth < 255.dp) maxWidth else (maxWidth - 10.dp) / 2
            FlowRow(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp, Alignment.CenterHorizontally), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                content(Modifier.width(tile))
            }
        }
    } else {
        Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            content(Modifier.fillMaxWidth())
        }
    }
}

@Composable
fun ChoiceQuestionView(context: QuestionContext, question: Question.Choice) {
    var chosen by remember(question) { mutableStateOf<String?>(null) }
    val prompt = if (context.isAnswered && question.revealedPrompt != null) question.revealedPrompt else question.prompt

    PromptView(context, prompt)

    question.timeLimitSeconds?.takeIf { it > 0 }?.let { seconds ->
        TimeBar(seconds, isRunning = !context.isAnswered) { context.answer(Answers.choice(null)) }
    }

    OptionLayout(isGrid = question.layout == "grid") { optionModifier ->
        for (option in question.options) {
            val look = lookAfterAnswer(context.isAnswered, option.value, setOfNotNull(chosen), setOf(question.solution))

            OptionButton(option, look, enabled = !context.isAnswered, modifier = optionModifier, showsExplanation = context.isMissed) {
                chosen = option.value
                context.answer(Answers.choice(option.value))
            }
        }
    }
}

/** A thin line that empties over the time allowed; when it is empty, the question counts as unanswered. */
@Composable
fun TimeBar(seconds: Int, isRunning: Boolean, onTimeUp: () -> Unit) {
    val remaining = remember { Animatable(1f) }

    LaunchedEffect(isRunning) {
        if (!isRunning) {
            remaining.stop()
            return@LaunchedEffect
        }

        remaining.animateTo(0f, tween(seconds * 1000, easing = LinearEasing))
        onTimeUp()
    }

    Box(Modifier.fillMaxWidth().height(3.dp).background(Akarui.colors.ghost, RoundedCornerShape(2.dp))) {
        Box(Modifier.fillMaxWidth(remaining.value).height(3.dp).background(Akarui.colors.accent, RoundedCornerShape(2.dp)))
    }
}

/** Choose every answer that fits, then check. */
@Composable
fun SelectionQuestionView(context: QuestionContext, question: Question.Selection) {
    val selected = remember(question) { mutableStateListOf<String>() }

    PromptView(context, question.prompt)

    OptionLayout(isGrid = true) { optionModifier ->
        for (option in question.options) {
            val look = lookAfterAnswer(context.isAnswered, option.value, selected.toSet(), question.solutions.toSet())

            OptionButton(option, look, enabled = !context.isAnswered, modifier = optionModifier, showsExplanation = context.isMissed) {
                if (option.value in selected) selected.remove(option.value) else selected.add(option.value)
            }
        }
    }

    if (!context.isAnswered) {
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            PrimaryButton("Check", onClick = { context.answer(Answers.selection(selected.toList())) }, enabled = selected.isNotEmpty())
        }
    }
}

