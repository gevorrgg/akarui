package app.akarui.android.ui.reading

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.reading.PassageSelection
import app.akarui.android.reading.ReadingPassages
import app.akarui.android.ui.theme.Akarui

/** Long press selects a sentence; the next tap extends either way from the held word.
 * Keeping the toolbar outside the list lets the reader scroll normally between endpoints. */
@Composable
internal fun ReaderSelectionBar(passages: ReadingPassages, selected: PassageSelection, clear: () -> Unit) {
    var showingTranslation by remember(selected) { mutableStateOf(false) }
    BackHandler(enabled = !showingTranslation, onBack = clear)
    Row(
        modifier = Modifier.fillMaxWidth().navigationBarsPadding().padding(horizontal = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        IconButton(onClick = clear) {
            Icon(Icons.Outlined.Close, "Clear selection", tint = Akarui.colors.ink)
        }
        Text("Tap another word to set the range", modifier = Modifier.weight(1f), color = Akarui.colors.muted, fontSize = 13.sp)
        TextButton(onClick = { showingTranslation = true }) { Text("Translate") }
    }
    if (showingTranslation) {
        AlertDialog(
            onDismissRequest = { showingTranslation = false },
            title = { Text("Selected passage") },
            text = {
                SelectionContainer {
                    Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        Text(passages.excerpt(selected), fontSize = 19.sp, fontFamily = Akarui.appearance.characterFont)
                        Text(
                            passages.translation(selected) ?: "No offline translation for this selection. Try a complete sentence.",
                            modifier = Modifier.testTag("Selection translation"),
                        )
                    }
                }
            },
            confirmButton = { TextButton(onClick = { showingTranslation = false }) { Text("Close") } },
        )
    }
}
