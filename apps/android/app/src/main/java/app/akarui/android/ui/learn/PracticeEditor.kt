package app.akarui.android.ui.learn

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.scrollBy
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowForward
import androidx.compose.material.icons.filled.DragHandle
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.Practice
import app.akarui.android.protocol.PracticeLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/**
 * The same editor opens from Learn and from an exercise's pin. A pin outside Learn already
 * identifies the incoming exercise, so the learner need only choose which slot to replace.
 * No edit, including Restore Defaults, reaches the engine until Done.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun PracticeEditorSheet(
    state: AppState,
    library: PracticeLibrary,
    requested: String? = null,
    dismiss: () -> Unit,
) {
    val scope = rememberCoroutineScope()
    val choices = remember(library) { library.choices.associateBy { it.id } }
    var ids by rememberSaveable { mutableStateOf(library.pinned.map { it.id }) }
    var replacing by rememberSaveable { mutableStateOf(requested?.takeIf { it in ids }) }
    var incoming by rememberSaveable { mutableStateOf(requested?.takeUnless { it in ids }) }
    var saving by remember { mutableStateOf(false) }

    fun replace(previous: String, next: String) {
        if (next in ids) return
        ids = ids.map { if (it == previous) next else it }
        replacing = null
        incoming = null
    }

    fun save() {
        if (saving) return
        saving = true
        scope.launch {
            val result = state.attempt("Saving Quick Practice") {
                state.engine.send("quick.save", arguments("ids" to ids), PracticeLibrary.serializer())
            }
            saving = false
            if (result != null) {
                dismiss()
                state.sessionTypesChanged()
            }
        }
    }

    ModalBottomSheet(
        onDismissRequest = { if (!saving) dismiss() },
        sheetState = rememberBottomSheetState(initialValue = SheetValue.Hidden, enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded)),
        containerColor = Akarui.colors.page,
    ) {
        Column(Modifier.padding(horizontal = 20.dp).navigationBarsPadding()) {
            val selected = replacing
            if (selected != null) {
                BackHandler { replacing = null }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Heading("Replace " + choices.getValue(selected).name, Modifier.weight(1f))
                    TextButton(onClick = { replacing = null }) { Text("Back") }
                }
                LazyColumn(Modifier.fillMaxWidth().weight(1f, fill = false)) {
                    items(library.choices.filter { it.available && it.id !in ids }, key = { it.id }) { choice ->
                        Box(
                            Modifier.fillMaxWidth().heightIn(min = 52.dp).testTag("Choose ${choice.id}")
                                .clickable(role = Role.Button) { replace(selected, choice.id) }
                                .padding(vertical = 8.dp),
                            contentAlignment = Alignment.CenterStart,
                        ) { Text(choice.name, color = Akarui.colors.ink) }
                    }
                }
            } else {
                Heading("Edit Quick Practice")
                val proposed = incoming
                MutedText(
                    if (proposed != null) "Choose a slot for " + choices.getValue(proposed).name + "."
                    else "Tap to replace. Drag to reorder.",
                )
                val list = rememberLazyListState()
                LazyColumn(state = list, modifier = Modifier.weight(1f, fill = false)) {
                    items(ids, key = { it }) { id ->
                        val practice = choices.getValue(id)
                        Row(Modifier.fillMaxWidth().heightIn(min = 56.dp), verticalAlignment = Alignment.CenterVertically) {
                            ReorderHandle(practice, list, ids.indexOf(id)) { target ->
                                val position = ids.indexOf(id)
                                if (saving || position < 0 || target == position || target !in ids.indices) return@ReorderHandle false
                                ids = ids.toMutableList().apply { add(target, removeAt(position)) }
                                true
                            }
                            ReplaceButton(practice, enabled = !saving) {
                                if (proposed != null) replace(id, proposed) else replacing = id
                            }
                        }
                    }
                }
                FlowRow(
                    Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                ) {
                    TextButton(onClick = dismiss, enabled = !saving) { Text("Cancel") }
                    TextButton(
                        onClick = {
                            ids = library.defaults.map { it.id }
                            incoming = null
                        },
                        enabled = !saving,
                    ) { Text("Restore Defaults") }
                    TextButton(onClick = ::save, enabled = !saving && proposed == null) { Text("Done") }
                }
            }
        }
    }
}

/** Keep the drag handle outside the tap target, so a drag can never open the replacement list. */
@Composable
private fun ReplaceButton(practice: Practice, enabled: Boolean, replace: () -> Unit) {
    Row(
        Modifier.fillMaxWidth().heightIn(min = 52.dp).testTag("Replace ${practice.id}")
            .clickable(enabled = enabled, role = Role.Button, onClickLabel = "Replace", onClick = replace)
            .padding(vertical = 6.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(practice.name, color = Akarui.colors.ink)
            if (!practice.available) MutedText("Currently unavailable")
        }
        Icon(Icons.AutoMirrored.Filled.ArrowForward, contentDescription = null, tint = Akarui.colors.accent)
    }
}

/** The drag stays with the same exercise when the list reorders; TalkBack can move it one place. */
@Composable
private fun ReorderHandle(practice: Practice, list: LazyListState, index: Int, move: (Int) -> Boolean) {
    val scope = rememberCoroutineScope()
    val moveCurrent by rememberUpdatedState(move)
    Icon(
        Icons.Filled.DragHandle, contentDescription = "Reorder ${practice.name}", tint = Akarui.colors.muted,
        modifier = Modifier.size(48.dp).semantics {
            customActions = listOf(
                CustomAccessibilityAction("Move up") { move(index - 1) },
                CustomAccessibilityAction("Move down") { move(index + 1) },
            )
        }.pointerInput(practice.id, list) {
            var position = 0f
            detectDragGestures(onDragStart = { touch ->
                val start = list.layoutInfo.visibleItemsInfo.firstOrNull { it.key == practice.id }
                position = (start?.offset ?: 0) + touch.y
            }) { change, drag ->
                change.consume()
                position += drag.y
                val layout = list.layoutInfo
                val source = layout.visibleItemsInfo.firstOrNull { it.key == practice.id }
                val target = layout.visibleItemsInfo.firstOrNull { position >= it.offset && position < it.offset + it.size }
                if (source != null && target != null && source.index != target.index) {
                    // Several pointer events may arrive before the next layout pass. An
                    // absolute destination cannot move the same item twice in that frame.
                    if (!moveCurrent(target.index)) return@detectDragGestures
                }
                if (position < 40.dp.toPx() || position > layout.viewportEndOffset - 40.dp.toPx()) {
                    scope.launch { list.scrollBy(drag.y) }
                }
            }
        }.padding(10.dp),
    )
}
