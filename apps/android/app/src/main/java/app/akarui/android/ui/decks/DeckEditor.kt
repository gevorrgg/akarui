package app.akarui.android.ui.decks

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/** What the learner writes about a deck of their own: its name, its description and its kanji. */
internal data class DeckFields(val name: String, val description: String, val symbols: String) {
    /** The fields as the engine's deck.create and deck.save requests take them. */
    fun engineArguments(): Array<Pair<String, Any?>> = arrayOf("name" to name, "description" to description, "symbols" to symbols)

    companion object {
        val EMPTY = DeckFields(name = "", description = "", symbols = "")
    }
}

/**
 * The name, description and kanji of a deck of the learner's own, in a bottom sheet. Kanji are typed
 * or pasted; the engine keeps each known kanji once and drops anything else.
 *
 * - Parameter save: saves the fields, name and description trimmed; returns whether the engine
 *   accepted them, and only then does the sheet close.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun DeckEditor(title: String, fields: DeckFields, dismiss: () -> Unit, save: suspend (DeckFields) -> Boolean) {
    var name by remember { mutableStateOf(fields.name) }
    var description by remember { mutableStateOf(fields.description) }
    var symbols by remember { mutableStateOf(fields.symbols) }
    var isSaving by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val colors = Akarui.colors

    fun saveAndClose() {
        isSaving = true

        scope.launch {
            val isSaved = save(DeckFields(name.trim(), description.trim(), symbols))

            if (isSaved) {
                dismiss()
            }

            isSaving = false
        }
    }

    ModalBottomSheet(
        onDismissRequest = { if (!isSaving) dismiss() },
        sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true),
        containerColor = colors.page,
    ) {
        Column(
            Modifier.fillMaxWidth().widthIn(max = 560.dp).padding(horizontal = 24.dp).padding(bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp),
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(title, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = colors.ink, modifier = Modifier.weight(1f))
                TextButton(onClick = dismiss, enabled = !isSaving) { Text("Cancel") }
                Button(
                    onClick = ::saveAndClose,
                    enabled = name.isNotBlank() && !isSaving,
                    colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent),
                ) { Text("Save") }
            }

            OutlinedTextField(name, { name = it }, Modifier.fillMaxWidth(), label = { Text("Name") }, singleLine = true)
            OutlinedTextField(description, { description = it }, Modifier.fillMaxWidth(), label = { Text("Description (optional)") }, singleLine = true)
            OutlinedTextField(
                symbols,
                { symbols = it },
                Modifier.fillMaxWidth(),
                label = { Text("Kanji") },
                placeholder = { Text("Type or paste kanji") },
                minLines = 3,
                maxLines = 8,
                textStyle = TextStyle(fontSize = 20.sp, fontFamily = Akarui.appearance.characterFont),
            )
            MutedText("Only kanji are kept, each once. Progress with them is shared with every other lesson.", fontSize = 13.sp)
        }
    }
}
