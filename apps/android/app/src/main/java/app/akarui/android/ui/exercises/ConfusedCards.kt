package app.akarui.android.ui.exercises

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.SheetValue
import androidx.compose.material3.rememberBottomSheetState
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.CharacterDetail
import app.akarui.android.protocol.ConfusedPair
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.character.StrokeOrder
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui

@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun ConfusedCards(state: AppState, pairs: List<ConfusedPair>, navigator: Navigator) {
    if (pairs.isEmpty()) return
    var selected by remember { mutableStateOf<ConfusedPair?>(null) }
    SettingsGroup("Often confused") {
        for (pair in pairs) {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    JapaneseText(pair.symbols.joinToString("  /  "), 24.sp)
                    MutedText("${pair.count} mix-ups")
                }
                LinkButton("Compare", onClick = { selected = pair })
            }
        }
    }

    val pair = selected ?: return
    ModalBottomSheet(
        onDismissRequest = { selected = null },
        sheetState = rememberBottomSheetState(initialValue = SheetValue.Hidden, enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded)),
        containerColor = Akarui.colors.page,
    ) {
        Column(
            Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).padding(horizontal = 16.dp, vertical = 12.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Heading("Compare")
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                pair.symbols.forEachIndexed { index, symbol ->
                    Column(Modifier.weight(1f), horizontalAlignment = Alignment.CenterHorizontally) {
                        val card = rememberLoaded(symbol) {
                            state.engine.send("character", arguments("symbol" to symbol), CharacterDetail.serializer())
                        }
                        JapaneseText(symbol, 48.sp)
                        MutedText(pair.labels[index], textAlign = TextAlign.Center)
                        val sound = pair.sounds[index]
                        if (sound.isNotEmpty()) {
                            if (sound != symbol && sound != pair.labels[index]) JapaneseText(sound, 18.sp)
                            SpeakerButton(sound, if (state.speech.isAvailable) state::speak else null)
                        }
                        ShowLoaded(card.value) { detail ->
                            if (detail.strokes.paths.isNotEmpty()) StrokeOrder(detail.strokes)
                        }
                        LinkButton("Open $symbol", onClick = { selected = null; navigator.openCharacter(symbol) })
                    }
                }
            }
            PrimaryButton("Practise this pair", onClick = {
                selected = null
                navigator.startSession(focus = SessionFocus(compare = pair.symbols))
            })
        }
    }
}
