package app.akarui.android.ui.exercises

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.DifficultCard
import app.akarui.android.protocol.RepeatsState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/** The row of the Exercises list that opens the page, with the number of marked cards. */
@Composable
internal fun DifficultCardsRow(repeats: RepeatsState, open: () -> Unit) {
    SettingsGroup("") {
        LinkRow("Difficult cards", "Marked, often missed and confused", value = "${repeats.practiceSymbols.size}", icon = difficultCardsIcon(), open = open)
    }
}

/**
 * The difficult cards: those marked "Repeat more often", to practise now or to unmark, and those the
 * learner often misses, which the app suggests but never marks by itself.
 */
@Composable
internal fun DifficultCardsPage(state: AppState, repeats: RepeatsState, navigator: Navigator, pins: PinActions) {
    val scope = rememberCoroutineScope()

    fun repeatMoreOften(card: DifficultCard, isRepeated: Boolean) {
        scope.launch {
            state.attempt("Changing how often ${card.symbol} is repeated") {
                state.engine.send("character.repeat-often", arguments("symbol" to card.symbol, "isRepeated" to isRepeated))
                state.reloadAfterProgressChange()
            }
        }
    }

    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        androidx.compose.foundation.layout.Box(Modifier.weight(1f)) {
            if (repeats.practiceSymbols.isEmpty()) MutedText("No difficult cards yet.")
            else LinkButton("Practise all (${repeats.practiceSymbols.size})", onClick = {
                navigator.startSession(focus = SessionFocus(quickId = "difficult"))
            })
        }
        PinButton("difficult", "Difficult Cards", pins)
    }
    ConfusedCards(state, repeats.confused, navigator)
    MarkedCards(repeats.marked, navigator, unmark = { card -> repeatMoreOften(card, false) })
    OftenMissedCards(repeats.suggested, navigator, mark = { card -> repeatMoreOften(card, true) })
}

@Composable
private fun MarkedCards(cards: List<DifficultCard>, navigator: Navigator, unmark: (DifficultCard) -> Unit) {
    if (cards.isEmpty()) {
        SettingsGroup("Repeat more often") {
            MutedText("No cards yet. Open a character you have met and switch on “Repeat more often”.")
        }
        return
    }

    SettingsGroup("Repeat more often", "These cards come back about twice as often.") {
        LaunchRow(difficultCardsIcon(), "Practise these now", "A session of only these cards", badge = null) {
            navigator.startSession(cards.map { it.symbol })
        }

        for (card in cards) {
            DifficultCardRow(card, "Remove", openCard = { navigator.openCharacter(card.symbol) }, changeMark = { unmark(card) })
        }
    }
}

@Composable
private fun OftenMissedCards(cards: List<DifficultCard>, navigator: Navigator, mark: (DifficultCard) -> Unit) {
    SettingsGroup("You often miss these") {
        if (cards.isEmpty()) {
            MutedText("Nothing here right now.")
        }

        for (card in cards) {
            DifficultCardRow(card, "Repeat more often", openCard = { navigator.openCharacter(card.symbol) }, changeMark = { mark(card) })
        }
    }
}

/** One card: tapped, it opens; the button at its end marks or unmarks it. */
@Composable
private fun DifficultCardRow(card: DifficultCard, buttonLabel: String, openCard: () -> Unit, changeMark: () -> Unit) {
    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .clip(RoundedCornerShape(12.dp))
            .clickable(role = Role.Button, onClickLabel = "Open the card", onClick = openCard)
            .padding(start = 8.dp, top = 4.dp, bottom = 4.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        JapaneseText(card.symbol, fontSize = 30.sp)
        TitleAndDetail(card.meaning, card.missText, Modifier.weight(1f))
        LinkButton(buttonLabel, onClick = changeMark, modifier = Modifier.semantics { contentDescription = "$buttonLabel: ${card.symbol}" })
    }
}
