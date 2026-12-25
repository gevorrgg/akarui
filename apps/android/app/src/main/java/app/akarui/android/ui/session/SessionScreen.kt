package app.akarui.android.ui.session

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.SessionStep
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.SessionSummary
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.CharacterCard
import app.akarui.android.ui.components.FoldSplit
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.currentFold
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.components.Title
import app.akarui.android.ui.components.WordCard
import app.akarui.android.ui.session.questions.QuestionHost
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

private val ContentWidth = 680.dp

/**
 * The most important screen: one step at a time, nothing else competing with it. The card or
 * question scrolls; the answer buttons and the feedback stay in reach at the bottom.
 */
@Composable
fun SessionScreen(state: AppState, navigator: Navigator, onlySymbols: List<String>?, focus: SessionFocus? = null) {
    val session = remember { SessionController(state) }
    val scope = rememberCoroutineScope()

    LaunchedEffect(Unit) { session.start(onlySymbols, focus) }
    DisposableEffect(Unit) { onDispose { session.stop() } }

    fun close() {
        scope.launch {
            val summary = session.close()

            if (summary == null) {
                navigator.showLearn()
            }
        }
    }

    // Back ends the session the same way as the close button, so the engine can still sum it up;
    // on a summary it goes back to Learn.
    BackHandler {
        if (session.step?.isSummary == true) navigator.showLearn() else close()
    }

    val fold = currentFold()
    val step = session.step

    Box(Modifier.fillMaxSize().safeDrawingPadding().imePadding()) {
        when {
            step == null -> Column(Modifier.fillMaxSize()) {
                TopBar(null, onClose = ::close)
                CenteredMessage("Getting ready…")
            }

            // On a half-opened foldable the step takes one half and the answers the other, so
            // nothing lies across the hinge.
            fold != null -> FoldSplit(
                fold = fold,
                modifier = Modifier.fillMaxSize(),
                first = {
                    Column(Modifier.fillMaxSize()) {
                        TopBar(step, onClose = ::close)
                        StepArea(state, navigator, session, step, Modifier.weight(1f))
                    }
                },
                second = {
                    Box(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), contentAlignment = Alignment.Center) {
                        Box(Modifier.widthIn(max = ContentWidth)) {
                            AnswerBar(state, navigator, session, step)
                        }
                    }
                },
            )

            else -> Column(Modifier.fillMaxSize()) {
                TopBar(step, onClose = ::close)
                StepArea(state, navigator, session, step, Modifier.weight(1f))

                Box(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp), contentAlignment = Alignment.Center) {
                    Box(Modifier.widthIn(max = ContentWidth)) {
                        AnswerBar(state, navigator, session, step)
                    }
                }
            }
        }
    }
}

/** The card or question, scrolling, with a short slide between steps. */
@Composable
private fun StepArea(state: AppState, navigator: Navigator, session: SessionController, step: SessionStep, modifier: Modifier) {
    val usesAnimations = Akarui.appearance.usesAnimations

    AnimatedContent(
        targetState = step,
        transitionSpec = {
            if (usesAnimations) {
                (slideInHorizontally(tween(220)) { it / 8 } + fadeIn(tween(220))) togetherWith fadeOut(tween(120))
            } else {
                EnterTransition.None togetherWith ExitTransition.None
            }
        },
        modifier = modifier,
        label = "step",
    ) { shownStep ->
        Box(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), contentAlignment = Alignment.TopCenter) {
            Column(
                Modifier.widthIn(max = ContentWidth).fillMaxWidth().padding(horizontal = 20.dp, vertical = 12.dp),
                verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap),
            ) {
                StepContent(state, navigator, session, shownStep)
            }
        }
    }
}

@Composable
private fun TopBar(step: SessionStep?, onClose: () -> Unit) {
    val progress = step?.progress

    Row(Modifier.fillMaxWidth().padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        IconButton(onClick = onClose) {
            Icon(Icons.Outlined.Close, contentDescription = "End the session", tint = Akarui.colors.ink)
        }

        LinearProgressIndicator(
            progress = { (progress?.share ?: 0.0).toFloat() },
            modifier = Modifier.weight(1f).height(3.dp),
            color = Akarui.colors.accent,
            trackColor = Akarui.colors.ghost,
            drawStopIndicator = {},
        )

        MutedText(progress?.label.orEmpty(), Modifier.padding(horizontal = 12.dp), fontSize = 13.sp)
    }
}

@Composable
private fun StepContent(state: AppState, navigator: Navigator, session: SessionController, step: SessionStep) {
    val label = step.label.orEmpty()
    val title = step.title.orEmpty()
    val speak: ((String) -> Unit)? = if (state.speech.isAvailable) state::speak else null

    if (label.isNotEmpty()) {
        MutedText(label, Modifier.fillMaxWidth(), fontSize = 13.sp, textAlign = TextAlign.Center)
    }

    if (title.isNotEmpty()) {
        Title(title, Modifier.fillMaxWidth(), textAlign = TextAlign.Center)
    }

    when {
        step.isIntroduction && step.card != null -> CharacterCard(step.card, speak)

        step.isWordIntroduction && step.word != null -> WordCard(step.word, speak)

        step.isQuestion -> QuestionHost(state, step, session)

        step.isSummary && step.summary != null -> Summary(step.summary, navigator)

        else -> LaunchedEffect(step) { navigator.showLearn() }
    }
}

/** The buttons under the step: they change with it, and give way to the feedback after an answer. */
@Composable
private fun AnswerBar(state: AppState, navigator: Navigator, session: SessionController, step: SessionStep) {
    val scope = rememberCoroutineScope()
    val feedback = session.feedback

    when {
        feedback != null -> FeedbackPanel(
            feedback = feedback,
            speak = if (state.speech.isAvailable) state::speak else null,
            onContinue = { wasRight -> scope.launch { session.goOn(wasRight) } },
        )

        // Wraps instead of squeezing when the system font is large.
        step.isIntroduction || step.isWordIntroduction -> FlowRow(
            horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.CenterHorizontally),
            verticalArrangement = Arrangement.spacedBy(8.dp),
            modifier = Modifier.fillMaxWidth(),
        ) {
            QuietButton("I know this already", onClick = { scope.launch { session.markAsKnown() } }, enabled = !session.isBusy)
            PrimaryButton("Got it", onClick = { scope.launch { session.goOn() } }, enabled = !session.isBusy)
        }

        step.isQuestion -> Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            LinkButton("I don't know", onClick = { scope.launch { session.giveUp() } })
        }

        step.isSummary -> Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            PrimaryButton("Done", onClick = navigator::showLearn)
        }
    }

    session.failure?.let { failure ->
        MutedText(failure, Modifier.fillMaxWidth().padding(top = 6.dp), fontSize = 13.sp, textAlign = TextAlign.Center)
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Summary(summary: SessionSummary, navigator: Navigator) {
    Column(Modifier.fillMaxWidth().padding(top = 24.dp), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Title(summary.title, textAlign = TextAlign.Center)
        MutedText(summary.text, textAlign = TextAlign.Center)

        SymbolGroup("New", summary.newSymbols, navigator)
        WordGroup(summary.newWords)
        SymbolGroup("To look at again", summary.missedSymbols, navigator)

        if (summary.categories.isNotEmpty()) {
            Heading("By kind of question")

            for (category in summary.categories) {
                MutedText("${category.name}: ${category.rightCount} of ${category.answerCount}")
            }
        }
    }
}

/** The words met for the first time. Nothing when there are none. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun WordGroup(words: List<String>) {
    if (words.isEmpty()) {
        return
    }

    Heading("New words")
    FlowRow(horizontalArrangement = Arrangement.spacedBy(18.dp, Alignment.CenterHorizontally)) {
        for (word in words) {
            JapaneseText(word, fontSize = 24.sp)
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun SymbolGroup(title: String, symbols: List<String>, navigator: Navigator) {
    if (symbols.isEmpty()) {
        return
    }

    Heading(title)
    FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        for (symbol in symbols) {
            JapaneseText(symbol, fontSize = 36.sp, modifier = Modifier.clickable { navigator.openCharacter(symbol) })
        }
    }
}
