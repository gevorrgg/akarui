package app.akarui.android.ui.components

import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable

/**
 * A drag or a tap outside must not silently discard edits. Explicit Cancel still does what
 * its label promises. Read the latest state even when the sheet remembers its initial callback.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun rememberEditorSheetState(changed: Boolean, saving: Boolean, dismiss: () -> Unit): SheetState {
    val dirty by rememberUpdatedState(changed)
    val busy by rememberUpdatedState(saving)
    var confirmDiscard by rememberSaveable { mutableStateOf(false) }
    val sheet = rememberBottomSheetState(
        initialValue = SheetValue.Hidden,
        enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded),
        confirmValueChange = { destination ->
            when {
                destination != SheetValue.Hidden -> true
                busy -> false
                !dirty -> true
                else -> {
                    confirmDiscard = true
                    false
                }
            }
        },
    )
    if (confirmDiscard) DiscardChanges(dismiss) { confirmDiscard = false }
    return sheet
}

/** The draft remains composed until the learner explicitly agrees to discard it. */
@Composable
internal fun DiscardChanges(discard: () -> Unit, resume: () -> Unit) {
    AlertDialog(
        onDismissRequest = resume,
        title = { Text("Discard changes?") },
        confirmButton = { TextButton(onClick = discard) { Text("Discard") } },
        dismissButton = { TextButton(onClick = resume) { Text("Keep editing") } },
    )
}
