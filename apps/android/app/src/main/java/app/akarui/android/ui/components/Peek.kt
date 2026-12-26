package app.akarui.android.ui.components

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.scaleIn
import androidx.compose.animation.scaleOut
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

/**
 * The short look at a character or a deck while its tile is held down, as on the Mac: after a moment
 * the card grows over the dimmed page, and letting go folds it away. Nothing on it can be pressed, so
 * a hold never opens anything; a tap opens the item as before.
 */
@Stable
class PeekState {
    internal var card by mutableStateOf<(@Composable () -> Unit)?>(null)
    internal var isShown by mutableStateOf(false)

    fun show(card: @Composable () -> Unit) {
        this.card = card
        isShown = true
    }

    fun hide() {
        isShown = false
    }
}

val LocalPeek = staticCompositionLocalOf { PeekState() }

/** How long a press lasts before it becomes a peek: as on the Mac, shorter than Android's long press. */
private const val HOLD_MILLISECONDS = 200L

/**
 * A tap calls [onTap]; a press held still for a moment shows [card] until the finger lifts. A press
 * that moves first is left to the list, which scrolls. TalkBack users get the tap as the click.
 */
fun Modifier.tapOrPeek(label: String, onTap: () -> Unit, card: @Composable () -> Unit): Modifier = composed {
    val peek = LocalPeek.current
    val haptics = LocalHapticFeedback.current
    val interactions = remember { MutableInteractionSource() }
    val currentTap by rememberUpdatedState(onTap)
    val currentCard by rememberUpdatedState(card)

    this
        // One node with the row's words and its click, as clickable makes, for TalkBack and tests.
        .semantics(mergeDescendants = true) {
            role = Role.Button
            onClick(label) {
                currentTap()
                true
            }
        }
        .indication(interactions, ripple())
        .pointerInput(Unit) {
            awaitEachGesture {
                val down = awaitFirstDown(requireUnconsumed = false)
                val press = PressInteraction.Press(down.position)
                interactions.tryEmit(press)

                // "up", "moved", or null when the press lasted long enough.
                val ending = withTimeoutOrNull(HOLD_MILLISECONDS) {
                    var result: String? = null

                    while (result == null) {
                        val change = awaitPointerEvent().changes.firstOrNull { it.id == down.id }

                        result = when {
                            change == null || change.isConsumed -> "moved"
                            !change.pressed -> "up"
                            (change.position - down.position).getDistance() > viewConfiguration.touchSlop -> "moved"
                            else -> null
                        }
                    }

                    result
                }

                when (ending) {
                    "up" -> {
                        interactions.tryEmit(PressInteraction.Release(press))
                        currentTap()
                    }

                    "moved" -> interactions.tryEmit(PressInteraction.Cancel(press))

                    else -> {
                        interactions.tryEmit(PressInteraction.Cancel(press))
                        haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                        peek.show(currentCard)

                        // Held: the list must not scroll under the card, and lifting must not open anything.
                        do {
                            val event = awaitPointerEvent()
                            event.changes.forEach { it.consume() }
                        } while (event.changes.any { it.pressed })

                        peek.hide()
                    }
                }
            }
        }
}

/** The dimmed page and the card over it; drawn above everything by the app shell. */
@Composable
fun PeekOverlay(peek: PeekState) {
    val usesAnimations = Akarui.appearance.usesAnimations
    val enterTime = if (usesAnimations) 220 else 0
    val exitTime = if (usesAnimations) 180 else 0

    AnimatedVisibility(peek.isShown, enter = fadeIn(tween(enterTime)), exit = fadeOut(tween(exitTime))) {
        Box(Modifier.fillMaxSize().background(Color.Black.copy(alpha = 0.32f)))
    }

    AnimatedVisibility(
        peek.isShown,
        modifier = Modifier.fillMaxSize(),
        enter = fadeIn(tween(enterTime)) + scaleIn(tween(enterTime), initialScale = 0.82f),
        exit = fadeOut(tween(exitTime)) + scaleOut(tween(exitTime), targetScale = 0.9f),
    ) {
        Box(Modifier.fillMaxSize().padding(24.dp), contentAlignment = Alignment.Center) {
            Box(
                Modifier
                    .widthIn(max = 400.dp)
                    .shadow(24.dp, RoundedCornerShape(28.dp))
                    .background(Akarui.colors.surface, RoundedCornerShape(28.dp))
                    .padding(24.dp),
            ) {
                peek.card?.invoke()
            }
        }
    }
}

// The two cards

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

    if (detail.count > PEEK_SHOWN_KANJI) count += " (${detail.count - PEEK_SHOWN_KANJI} more)"

    add(count)
    add("${detail.learnedCount} learned")
    if (detail.learningCount > 0) add("${detail.learningCount} learning")
    if (detail.isInStudy) add("in My list")
}.joinToString(" · ")
