package app.akarui.android.ui.decks

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckEditorLabels
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.rememberEditorSheetState
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/** The lesson keeps its original script even if the learner studies a different one on Learn. */
internal data class DeckFields(
    val script: String,
    val name: String = "",
    val description: String = "",
    val symbols: String = "",
    val words: List<LessonWord> = emptyList(),
) {
    /** The fields as the engine's deck.create and deck.save requests take them. */
    fun engineArguments(): Array<Pair<String, Any?>> = arrayOf(
        "script" to script, "name" to name, "description" to description,
        if (script == "words") "wordIds" to words.map { it.id } else "symbols" to symbols,
    )

    companion object {
        /** Separate sounds for editing without ever breaking a combined sound like きゃ. */
        fun from(deck: DeckDetail) = DeckFields(
            deck.script, deck.name, deck.description, deck.kanji.joinToString(if (deck.isKana) " " else "") { it.symbol },
            deck.wordIds.mapIndexed { index, id -> LessonWord(id, deck.words.getOrNull(index)?.text ?: id) },
        )
    }
}

/**
 * The learner types or pastes the symbols in a bottom sheet. The engine explains how input is
 * handled for the selected script and does the filtering when the lesson is saved.
 *
 * - Parameter save: saves the fields, name and description trimmed; returns whether the engine
 *   accepted them, and only then does the sheet close.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun DeckEditor(
    state: AppState,
    title: String,
    fields: DeckFields,
    labels: DeckEditorLabels,
    dismiss: () -> Unit,
    save: suspend (DeckFields) -> Boolean,
) {
    if (fields.script == "words") {
        WordLessonEditor(state, title, fields, dismiss, save)
        return
    }
    var name by rememberSaveable(fields) { mutableStateOf(fields.name) }
    var description by rememberSaveable(fields) { mutableStateOf(fields.description) }
    var symbols by rememberSaveable(fields) { mutableStateOf(fields.symbols) }
    var isSaving by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val colors = Akarui.colors

    fun saveAndClose() {
        isSaving = true

        scope.launch {
            val isSaved = save(fields.copy(name = name.trim(), description = description.trim(), symbols = symbols))

            if (isSaved) {
                dismiss()
            }

            isSaving = false
        }
    }

    ModalBottomSheet(
        onDismissRequest = { if (!isSaving) dismiss() },
        sheetState = rememberEditorSheetState(
            name != fields.name || description != fields.description || symbols != fields.symbols, isSaving, dismiss,
        ),
        containerColor = colors.page,
    ) {
        Column(
            Modifier.widthIn(max = 560.dp).fillMaxWidth().verticalScroll(rememberScrollState()).padding(horizontal = 24.dp).padding(bottom = 24.dp),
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
                label = { Text(labels.label) },
                placeholder = { Text(labels.placeholder) },
                minLines = 3,
                maxLines = 8,
                textStyle = TextStyle(fontSize = 20.sp, fontFamily = Akarui.appearance.characterFont),
            )
            MutedText(labels.hint, fontSize = 13.sp)
        }
    }
}
