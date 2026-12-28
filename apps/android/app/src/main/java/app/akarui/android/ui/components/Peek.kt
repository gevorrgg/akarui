package app.akarui.android.ui.components

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.scaleIn
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.focusable
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.ui.input.key.*
import androidx.compose.ui.platform.LocalWindowInfo
import androidx.compose.ui.platform.testTag
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.indication
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.PressInteraction
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.Stable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.composed
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.onClick
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.CardPresentation
import app.akarui.android.protocol.CharacterDetail
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.theme.Akarui
import kotlin.math.roundToInt

/** One held preview for the entire window. Removing a recycled row must also release its preview. */
@Stable
class PeekState {
    internal var card by mutableStateOf<(@Composable () -> Unit)?>(null)
        private set
    private var owner: Any? = null

    internal fun show(press: Any, card: @Composable () -> Unit) {
        owner = press
        this.card = card
    }

    internal fun hide(press: Any? = owner) {
        if (owner !== press) return
        owner = null
        card = null
    }
}

val LocalPeek = staticCompositionLocalOf { PeekState() }

/** Match the existing short hold on character cards. A scroll before this point wins. */
private const val HOLD_MILLISECONDS = 200L

/** The normal click opens details. A stationary hold is a temporary, noninteractive preview. */
fun Modifier.tapOrPeek(label: String, onTap: () -> Unit, card: @Composable () -> Unit): Modifier = composed {
    val peek = LocalPeek.current
    val haptics = LocalHapticFeedback.current
    val interactions = remember { MutableInteractionSource() }
    val currentTap by rememberUpdatedState(onTap)
    val currentCard by rememberUpdatedState(card)

    this
        .semantics(mergeDescendants = true) {
            role = Role.Button
            onClick(label) {
                currentTap()
                true
            }
        }
        .onKeyEvent { event ->
            if (event.key == Key.Escape && peek.card != null) {
                peek.hide()
                return@onKeyEvent true
            }
            if (event.key != Key.Enter && event.key != Key.DirectionCenter && event.key != Key.Spacebar) return@onKeyEvent false
            if (event.type == KeyEventType.KeyUp && peek.card == null) currentTap()
            true
        }
        .focusable(interactionSource = interactions)
        .indication(interactions, ripple())
        .pointerInput(label, LocalWindowInfo.current.isWindowFocused) {
            awaitEachGesture {
                val down = awaitFirstDown()
                val press = PressInteraction.Press(down.position)
                interactions.tryEmit(press)
                var tapped = false
                try {
                    val completed = withTimeoutOrNull(HOLD_MILLISECONDS) {
                        do {
                            val event = awaitPointerEvent()
                            val change = event.changes.singleOrNull { it.id == down.id }
                            if (change == null || change.isConsumed || event.changes.size > 1 ||
                                (change.position - down.position).getDistance() > viewConfiguration.touchSlop
                            ) return@withTimeoutOrNull false
                            if (!change.pressed) change.consume()
                        } while (change.pressed)
                        true
                    }
                    if (completed == true) {
                        tapped = true
                        currentTap()
                    } else if (completed == null) {
                        haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                        peek.show(press, currentCard)
                        // Keep the original pointer's capture outside the tile. Neither a second
                        // finger nor the source leaving composition may leave a preview behind.
                        do {
                            val change = awaitPointerEvent().changes.firstOrNull { it.id == down.id } ?: break
                            if (change.isConsumed) break
                            change.consume()
                        } while (change.pressed)
                    }
                } finally {
                    peek.hide(press)
                    interactions.tryEmit(if (tapped) PressInteraction.Release(press) else PressInteraction.Cancel(press))
                }
            }
        }
}

/**
 * All previews share the same window-sized animation layer. The shadow is outside the rounded
 * surface, never clipped to a list cell, dialog, or a tight alpha/scale layer around the card.
 */
@Composable
fun PeekOverlay(peek: PeekState) {
    val animate = Akarui.appearance.usesAnimations
    val heldCard = peek.card
    val shape = RoundedCornerShape(28.dp)
    BackHandler(enabled = heldCard != null) { peek.hide() }
    AnimatedVisibility(
        visible = heldCard != null,
        modifier = Modifier.fillMaxSize(),
        enter = if (animate) fadeIn(tween(140)) else EnterTransition.None,
        exit = if (animate) fadeOut(tween(150, easing = LinearEasing)) else ExitTransition.None,
    ) {
        // Release ends the gesture immediately. Keep its actual content in the outgoing
        // layer until Compose disposes it. A new press can reverse that fade at any point;
        // there is no delayed close callback that might dismiss the new card.
        var lastCard by remember { mutableStateOf(heldCard) }
        if (heldCard != null) SideEffect { lastCard = heldCard }
        Box(Modifier.fillMaxSize().background(Color.Black.copy(alpha = 0.32f))) {
            Box(
                Modifier.fillMaxSize().animateEnterExit(
                    enter = if (animate) scaleIn(tween(140), initialScale = 0.94f) else EnterTransition.None,
                    exit = ExitTransition.None,
                ).safeDrawingPadding().padding(horizontal = 28.dp, vertical = 32.dp),
                contentAlignment = Alignment.Center,
            ) {
                Box(
                    Modifier.widthIn(max = 400.dp).testTag("Held preview")
                        .shadow(14.dp, shape, clip = false)
                        .background(Akarui.colors.surface, shape)
                        .padding(20.dp),
                ) { (heldCard ?: lastCard)?.invoke() }
            }
        }
    }
}

/** A character at a glance: large, its meaning, a line for each kind of reading, how well it is known. */
@Composable
fun CharacterPeekCard(state: AppState, symbol: String) {
    var detail by remember(symbol) { mutableStateOf<CharacterDetail?>(null) }

    LaunchedEffect(symbol) {
        detail = runCatching { state.engine.send("character", arguments("symbol" to symbol), CharacterDetail.serializer()) }.getOrNull()
    }

    Column(Modifier.widthIn(min = 220.dp, max = 300.dp), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(8.dp)) {
        JapaneseText(symbol, fontSize = 96.sp)

        val shown = detail

        if (shown == null) {
            MutedText("Getting ready…")
        } else {
            val card = shown.card

            if (card.meaning.isNotEmpty()) {
                Text(card.meaning, fontSize = 20.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
            }

            for ((label, text) in peekReadings(card)) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                    MutedText(label, fontSize = 13.sp)
                    JapaneseText(text, fontSize = 17.sp)
                }
            }

            card.kana?.let { kana -> MutedText(kana.romaji) }

            MutedText(characterSummary(shown), fontSize = 13.sp)
        }
    }
}

/** A deck at a glance: its name, its first kanji outlined by how well each is known, and its counts. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun DeckPeekCard(state: AppState, id: String, name: String) {
    var detail by remember(id) { mutableStateOf<DeckDetail?>(null) }
    val colors = Akarui.colors

    LaunchedEffect(id) {
        detail = runCatching { state.engine.send("deck", arguments("id" to id), DeckDetail.serializer()) }.getOrNull()
    }

    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(detail?.name ?: name, fontSize = 20.sp, fontWeight = FontWeight.SemiBold, color = colors.ink)

        val shown = detail

        if (shown == null) {
            MutedText("Getting ready…")
        } else if (shown.script == "words") {
            LessonVocabularyPeek(shown.words, Modifier.weight(1f, fill = false))
            MutedText(deckSummary(shown), fontSize = 13.sp)
        } else {
            if (shown.description.isNotEmpty()) MutedText(shown.description)

            FlowRow(horizontalArrangement = Arrangement.spacedBy(6.dp, Alignment.CenterHorizontally), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                for (kanji in shown.kanji.take(PEEK_SHOWN_KANJI)) {
                    val outline = when (kanji.state) {
                        "learned" -> colors.good
                        "learning" -> colors.accent.copy(alpha = 0.45f)
                        else -> null
                    }

                    Box(
                        Modifier
                            .size(40.dp)
                            .background(colors.page.copy(alpha = 0.6f), RoundedCornerShape(10.dp))
                            .then(if (outline != null) Modifier.border(1.5.dp, outline, RoundedCornerShape(10.dp)) else Modifier),
                        contentAlignment = Alignment.Center,
                    ) {
                        JapaneseText(kanji.symbol, fontSize = if (kanji.symbol.length > 1) 18.sp else 22.sp)
                    }
                }
            }

            MutedText(deckSummary(shown), fontSize = 13.sp)
        }
    }
}

/** A long deck shows its first kanji and how many more there are. */
private const val PEEK_SHOWN_KANJI = 24

/** One line for each kind of reading, the common readings first, at most three; as PeekText on the desktops. */
private fun peekReadings(card: CardPresentation): List<Pair<String, String>> =
    card.readings.groupBy { it.label }.map { (label, sameKind) ->
        val common = sameKind.filter { !it.isRare }
        val shown = (common.ifEmpty { sameKind }).take(3)
        label to shown.joinToString("、") { if (it.okurigana.isEmpty()) it.stem else "${it.stem}(${it.okurigana})" }
    }

/** "8 strokes · 64% known", or "Not studied yet". */
private fun characterSummary(detail: CharacterDetail): String = buildList {
    val strokes = detail.card.strokeCount

    if (strokes > 0) add(if (strokes == 1) "1 stroke" else "$strokes strokes")

    if (detail.isIntroduced && detail.skills.isNotEmpty()) {
        add("${(detail.skills.map { it.strength }.average() * 100).roundToInt()}% known")
    } else {
        add("Not studied yet")
    }
}.joinToString(" · ")

/** "40 kanji (16 more) · 12 learned · 3 learning · in My list" */
private fun deckSummary(detail: DeckDetail): String = buildList {
    var count = detail.countText ?: "${detail.count} kanji"

    if (detail.script != "words" && detail.count > PEEK_SHOWN_KANJI) count += " (${detail.count - PEEK_SHOWN_KANJI} more)"

    add(count)
    add("${detail.learnedCount} learned")
    if (detail.learningCount > 0) add("${detail.learningCount} learning")
    if (detail.isInStudy) add("in My list")
}.joinToString(" · ")
