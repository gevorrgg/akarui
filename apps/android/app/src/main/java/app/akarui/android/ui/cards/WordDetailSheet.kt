package app.akarui.android.ui.cards

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui

/** Word and character sheets use separate identities even for a one-kanji dictionary entry. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun WordDetailSheet(state: AppState, navigator: Navigator, id: String, dismiss: () -> Unit) {
    val progress by state.progressVersion.collectAsStateWithLifecycle()
    val loaded by rememberLoaded(id, progress) {
        state.engine.send("word.detail", arguments("id" to id), WordPresentation.serializer())
    }
    ModalBottomSheet(
        onDismissRequest = dismiss,
        sheetState = rememberBottomSheetState(
            initialValue = SheetValue.Hidden,
            enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded),
        ),
        containerColor = Akarui.colors.page,
    ) {
        ShowLoaded(loaded) { word ->
            Column(
                Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).padding(horizontal = 20.dp).padding(bottom = 32.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap),
            ) {
                word.mark?.let { MarkButtons(state, it) }
                WordCard(word, if (state.speech.isAvailable) state::speak else null, openCharacter = {
                    dismiss()
                    navigator.openCharacter(it)
                })
            }
        }
    }
}
