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
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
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
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.runtime.withFrameNanos
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.Feedback
import app.akarui.android.protocol.MarkState
import app.akarui.android.protocol.SessionStep
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.StepProgress
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.CharacterCard
import app.akarui.android.ui.components.FoldSplit
import app.akarui.android.ui.components.currentFold
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MarkButtons
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.components.Title
import app.akarui.android.ui.components.WordCard
import app.akarui.android.ui.session.questions.QuestionHost
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.flow.first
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
    var closing by remember { mutableStateOf(false) }

    LaunchedEffect(Unit) { session.start(onlySymbols, focus) }
    DisposableEffect(Unit) { onDispose { session.stop() } }
    LifecycleEventEffect(Lifecycle.Event.ON_STOP) { session.stop() }

    fun close(returnToSource: Boolean = false) {
        if (closing) return
        closing = true
        session.stop()
        scope.launch {
            // Let any in-flight answer finish saving; a quick Back during loading must not be lost.
            snapshotFlow { session.isBusy }.first { busy -> !busy }
            if (session.step?.isSummary == true || session.close(showSummary = !returnToSource) == null) {
                navigator.finishSession()
            } else {
                closing = false
            }
        }
    }

    // System Back returns to the launching page, but still lets the engine save the session.
    // The explicit close button can show the usual early-finish summary instead.
    BackHandler { close(returnToSource = true) }

    val fold = currentFold()
    val step = session.step
    val progress = session.feedback?.progress ?: step?.progress
    val target = session.feedback?.mark ?: step?.mark

    BoxWithConstraints(Modifier.fillMaxSize().safeDrawingPadding().imePadding()) {
        val answerMaxHeight = maxHeight * 0.55f
        when {
            step == null -> Column(Modifier.fillMaxSize()) {
                TopBar(state, null, null, onClose = { close() })
                CenteredMessage(session.failure ?: "Getting ready…")
            }

            // On a half-opened foldable the step takes one half and the answers the other, so
            // nothing lies across the hinge.
            fold != null -> FoldSplit(
                fold = fold,
                modifier = Modifier.fillMaxSize(),
                first = {
                    Column(Modifier.fillMaxSize()) {
                        TopBar(state, progress, target, onClose = { close() })
                        StepArea(state, navigator, session, step, Modifier.weight(1f))
                    }
                },
                second = {
                    Box(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), contentAlignment = Alignment.Center) {
                        Column(Modifier.widthIn(max = ContentWidth)) {
                            AnswerBar(state, navigator, session, step)
                        }
                    }
                },
            )

            else -> Column(Modifier.fillMaxSize()) {
                TopBar(state, progress, target, onClose = { close() })
                StepArea(state, navigator, session, step, Modifier.weight(1f))

                Box(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp), contentAlignment = Alignment.Center) {
                    Column(Modifier.widthIn(max = ContentWidth).heightIn(max = answerMaxHeight).verticalScroll(rememberScrollState())) {
                        AnswerBar(state, navigator, session, step)
                    }
                }
            }
        }
    }
}

/**
 * The outgoing question remains composed during a slide. Keep its own feedback until it leaves:
 * clearing it early would reopen a skipped writing pad against the next question or a closed exam.
 */
private data class StepFrame(val step: SessionStep, val feedback: Feedback?)

/** The card or question, scrolling, with a short slide between steps. */
@Composable
private fun StepArea(state: AppState, navigator: Navigator, session: SessionController, step: SessionStep, modifier: Modifier) {
    val usesAnimations = Akarui.appearance.usesAnimations

    AnimatedContent(
        targetState = StepFrame(step, session.feedback),
        contentKey = { it.step },
        transitionSpec = {
            if (usesAnimations) {
                (slideInHorizontally(tween(220)) { it / 8 } + fadeIn(tween(220))) togetherWith fadeOut(tween(120))
            } else {
                EnterTransition.None togetherWith ExitTransition.None
            }
        },
        modifier = modifier,
        label = "step",
    ) { frame ->
        Box(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), contentAlignment = Alignment.TopCenter) {
            Column(
                Modifier.widthIn(max = ContentWidth).fillMaxWidth().padding(horizontal = 20.dp, vertical = 12.dp),
                verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap),
            ) {
                StepContent(state, navigator, session, frame)
            }
        }
    }
}

@Composable
private fun TopBar(state: AppState, progress: StepProgress?, mark: MarkState?, onClose: () -> Unit) {
    Row(Modifier.fillMaxWidth().padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        IconButton(onClick = onClose) {
            Icon(Icons.Outlined.Close, contentDescription = "End the session", tint = Akarui.colors.ink)
        }

        // Keep both touch targets intact even on a narrow fold or at large text sizes.
        Row(Modifier.weight(1f), verticalAlignment = Alignment.CenterVertically) {
            LinearProgressIndicator(
                progress = { (progress?.share ?: 0.0).toFloat() },
                modifier = Modifier.weight(1f).height(3.dp),
                color = Akarui.colors.accent,
                trackColor = Akarui.colors.ghost,
                drawStopIndicator = {},
            )
            MutedText(progress?.label.orEmpty(), Modifier.testTag("Session count").padding(horizontal = 8.dp), fontSize = 13.sp)
        }
        if (mark != null) MarkButtons(state, mark)
    }
}

@Composable
private fun StepContent(state: AppState, navigator: Navigator, session: SessionController, frame: StepFrame) {
    val step = frame.step
    val label = step.label.orEmpty()
    val title = step.title.orEmpty()
    val speak: ((String) -> Unit)? = if (state.speech.isAvailable) {
        { text -> session.replayIntroduction(step, text) }
    } else null

    if (step.speakAfterMs != null) {
        LaunchedEffect(step) {
            withFrameNanos { }
            session.introductionAppeared(step)
        }
    }

    if (label.isNotEmpty()) {
        MutedText(label, Modifier.fillMaxWidth(), fontSize = 13.sp, textAlign = TextAlign.Center)
    }

    if (title.isNotEmpty()) {
        val instruction = when {
            step.introductionCheck != null -> Modifier.testTag("Introduction check")
            step.isQuestion -> Modifier.testTag("Practice question")
            else -> Modifier
        }
        Title(title, instruction.fillMaxWidth(), textAlign = TextAlign.Center)
    }

    when {
        step.isIntroduction && step.card != null -> CharacterCard(step.card, speak)

        step.isWordIntroduction && step.word != null -> WordCard(step.word, speak)

        step.isQuestion -> QuestionHost(state, step, frame.feedback, session)

        step.isSummary && step.summary != null -> SessionResults(state, step.summary, navigator)

        else -> LaunchedEffect(step) { navigator.finishSession() }
    }
}

/** The buttons under the step: they change with it, and give way to the feedback after an answer. */
@Composable
private fun AnswerBar(state: AppState, navigator: Navigator, session: SessionController, step: SessionStep) {
    val scope = rememberCoroutineScope()
    val feedback = session.feedback

    when {
        feedback != null -> {
            if (!feedback.hidesMarkedTargets) {
                for (target in feedback.markedTargets) {
                    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                        JapaneseText(target.text, fontSize = 22.sp, modifier = Modifier.weight(1f))
                        MarkButtons(state, target.mark, visibleName = target.text)
                    }
                }
            }
            FeedbackPanel(
                feedback = feedback,
                speak = if (state.speech.isAvailable) state::speak else null,
                onContinue = { wasRight -> scope.launch { session.goOn(wasRight) } },
            )
        }

        // Wraps instead of squeezing when the system font is large.
        step.isIntroduction || step.isWordIntroduction -> FlowRow(
            horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.CenterHorizontally),
            verticalArrangement = Arrangement.spacedBy(8.dp),
            modifier = Modifier.fillMaxWidth(),
        ) {
            QuietButton("I know this already", onClick = { scope.launch { session.markAsKnown(step) } }, enabled = !session.isBusy)
            PrimaryButton("Got it", onClick = { scope.launch { session.goOn() } }, enabled = !session.isBusy)
        }

        step.isQuestion -> FlowRow(
            horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.CenterHorizontally),
            modifier = Modifier.fillMaxWidth(),
        ) {
            if (step.canMarkKnown) {
                LinkButton("I know this already", onClick = { scope.launch { session.markAsKnown(step) } })
            }
            LinkButton("I don't know", onClick = { scope.launch { session.giveUp(step) } })
        }

        step.isSummary -> Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            PrimaryButton("Done", onClick = navigator::finishSession)
        }
    }

    session.failure?.let { failure ->
        MutedText(failure, Modifier.fillMaxWidth().padding(top = 6.dp), fontSize = 13.sp, textAlign = TextAlign.Center)
    }
}
