package app.akarui.android.ui.exercises

import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.RepeatsState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.cards.*
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.ShowLoaded

/** Avoid a character-only badge here: difficult words have their own collection. */
@Composable
internal fun DifficultCardsRow(open: () -> Unit) {
    SettingsGroup("") {
        LinkRow("Difficult cards", "Characters and words · Marked, missed or confused", icon = difficultCardsIcon(), open = open)
    }
}

/** Marks and automatic suggestions are distinct collections, both backed by the same filters
 * as Cards. A comparison still uses the original pair, not the whole list of difficult cards. */
@Composable
internal fun DifficultCardsPage(state: AppState, repeats: RepeatsState, navigator: Navigator, pins: PinActions) {
    var kind by rememberSaveable { mutableStateOf("character") }
    Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
        CollectionKind(kind) { kind = it }
    }
    key(kind) {
        val results = collectionPage(state, kind, "difficult", "", 0) {}
        ShowLoaded(results) { collection ->
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Box(Modifier.weight(1f)) {
                    val practice = collection.quickId
                    if (collection.total == 0) MutedText(if (kind == "word") "Difficult Words" else "Difficult Characters")
                    else if (practice != null) LinkButton("Practise all (${collection.total})", onClick = {
                        navigator.startSession(focus = SessionFocus(quickId = practice))
                    })
                }
                if (kind == "word") PinButton("difficult-words", "Difficult Words", pins)
                else PinButton("difficult-characters", "Difficult Characters", pins)
            }
        }
        if (kind == "character") ConfusedCards(state, repeats.confused, navigator)
        DifficultSection(state, navigator, kind, "marked", "Marked by you")
        DifficultSection(state, navigator, kind, "missed", "Frequently missed")
    }
}

@Composable
private fun DifficultSection(state: AppState, navigator: Navigator, kind: String, filter: String, title: String) {
    var page by rememberSaveable { mutableIntStateOf(0) }
    var wordId by rememberSaveable { mutableStateOf<String?>(null) }
    val results = collectionPage(state, kind, filter, "", page) { page = it }
    SettingsGroup(title) {
        ShowLoaded(results) { collection ->
            if (collection.total == 0) {
                MutedText(collection.emptyText)
                return@ShowLoaded
            }
            FlowRow(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                Box(Modifier.align(Alignment.CenterVertically)) {
                    CollectionPaging(page, collection) { page = it }
                }
                PractiseCollection(collection, navigator)
            }
            for (entry in collection.entries) {
                key(entry.mark.id) {
                    CollectionRow(state, entry) {
                        if (kind == "word") wordId = entry.mark.id else navigator.openCharacter(entry.text)
                    }
                }
            }
        }
    }
    wordId?.let { WordDetailSheet(state, navigator, it) { wordId = null } }
}
