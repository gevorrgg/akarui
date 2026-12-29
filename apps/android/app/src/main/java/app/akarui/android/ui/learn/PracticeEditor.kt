package app.akarui.android.ui.learn

import androidx.compose.animation.ExperimentalSharedTransitionApi
import androidx.compose.animation.animateBounds
import androidx.compose.animation.core.tween
import androidx.compose.foundation.gestures.detectDragGesturesAfterLongPress
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.key.*
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.LookaheadScope
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.Practice
import app.akarui.android.protocol.PracticeLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.exercises.exerciseGlyph
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.rememberEditorSheetState
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/**
 * Learn opens this sheet directly; Exercises can request a particular incoming shortcut.
 * Slot identity survives a replacement. Only Done publishes the visual order to the engine.
 */
@OptIn(ExperimentalMaterial3Api::class, ExperimentalSharedTransitionApi::class)
@Composable
internal fun PracticeEditorSheet(
    state: AppState,
    library: PracticeLibrary,
    requested: String? = null,
    onSaved: (PracticeLibrary) -> Unit = {},
    dismiss: () -> Unit,
) {
    val scope = rememberCoroutineScope()
    val choices = remember(library) { library.choices.associateBy { it.id } }
    val defaults = remember(library) { library.defaults.map { it.id } }
    var slots by rememberSaveable { mutableStateOf(library.pinned.map { it.id }) }
    var order by rememberSaveable { mutableStateOf(slots.indices.toList()) }
    var replacing by rememberSaveable { mutableStateOf(requested?.let(slots::indexOf)?.takeIf { it >= 0 }) }
    var incoming by rememberSaveable { mutableStateOf(requested?.takeUnless { it in slots }) }
    var saving by remember { mutableStateOf(false) }
    val ids = order.map(slots::get)
    val dashboardDensity = LocalDensity.current
    val columns = if (dashboardDensity.fontScale >= 1.8f) 1 else 2
    var dragging by remember { mutableStateOf<Int?>(null) }
    val direction = if (LocalLayoutDirection.current == LayoutDirection.Rtl) -1 else 1
    val usesMotion = Akarui.appearance.usesAnimations

    fun replace(slot: Int, selected: String) {
        if (!saving && selected !in slots) slots = slots.toMutableList().also { it[slot] = selected }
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
                onSaved(result)
                dismiss()
                state.sessionTypesChanged()
            }
        }
    }

    ModalBottomSheet(
        onDismissRequest = { if (!saving) dismiss() },
        sheetState = rememberEditorSheetState(false, saving, dismiss),
        sheetGesturesEnabled = dragging == null,
        containerColor = Akarui.colors.page,
    ) {
        // ModalBottomSheet owns a separate Android window. Use the dashboard density for both
        // layout and pointer hit testing even when the parent provides an accessibility scale.
        CompositionLocalProvider(LocalDensity provides dashboardDensity) {
            Column(
                Modifier.padding(horizontal = 20.dp).navigationBarsPadding().verticalScroll(rememberScrollState())
                    .onPreviewKeyEvent { event ->
                        if (event.key != Key.Escape || event.type != KeyEventType.KeyUp || saving) return@onPreviewKeyEvent false
                        if (replacing != null) replacing = null else dismiss()
                        true
                    },
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                Heading("Edit Quick Practice")
                val proposed = incoming
                MutedText(if (proposed != null) "Choose a slot for " + choices.getValue(proposed).name + "."
                    else "Choose an exercise or hold and drag to reorder.", textAlign = TextAlign.Center)
                LookaheadScope {
                    val gestures = if (saving) Modifier else reorderGrid(columns, order, { dragging = it }) { order = it }
                    PracticeGrid(compact = false, modifier = gestures.testTag("Practice editor grid"), editing = true) {
                        for ((position, slot) in order.withIndex()) key(slot) {
                            val choice = choices.getValue(slots[slot])
                            val movement = if (usesMotion) Modifier.animateBounds(this, boundsTransform = { _, _ -> tween(155) }) else Modifier
                            Box(movement) {
                                val reorder = if (saving) Modifier else Modifier.moveActions(position, order.size, columns, direction) { target ->
                                    order = order.moving(slot, target)
                                }
                                PracticeButton(
                                    choice, reorder.fillMaxSize().testTag("Replace ${choice.id}"),
                                    editing = true, enabled = !saving,
                                    highlighted = slot == dragging || slot == replacing,
                                ) {
                                    if (proposed != null) replace(slot, proposed) else replacing = slot
                                }
                                ReplacementMenu(
                                    expanded = replacing == slot, selected = choice, choices = library.choices,
                                    pinned = slots, dismiss = { replacing = null },
                                ) {
                                    replace(slot, it)
                                }
                            }
                        }
                    }
                }
                FlowRow(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                    TextButton(enabled = !saving && (ids != defaults || proposed != null), onClick = {
                        slots = defaults
                        order = defaults.indices.toList()
                        incoming = null
                    }) { Text("Restore Defaults") }
                    Row {
                        TextButton(onClick = dismiss, enabled = !saving) { Text("Cancel") }
                        TextButton(onClick = ::save, enabled = !saving && proposed == null) { Text("Done") }
                    }
                }
            }
        }
    }
}

/** No secondary route: Back and Escape dismiss the anchored popup before the editor. */
@Composable
private fun ReplacementMenu(
    expanded: Boolean,
    selected: Practice,
    choices: List<Practice>,
    pinned: List<String>,
    dismiss: () -> Unit,
    choose: (String) -> Unit,
) {
    // The viewport ends after eight standard Material rows, not halfway through the next
    // label. It is a ceiling, never a fixed row height: larger text still wraps and scrolls.
    val menuLimit = 48.dp * 8 + 16.dp
    DropdownMenu(
        expanded = expanded, onDismissRequest = dismiss,
        modifier = Modifier.heightIn(max = menuLimit).testTag("Replacement choices"),
    ) {
        for (choice in choices) {
            val current = selected.id == choice.id
            if (!current && (!choice.available || choice.id in pinned)) continue
            DropdownMenuItem(
                text = { Text(choice.name) },
                leadingIcon = { Icon(exerciseGlyph(choice.id), null, Modifier.size(19.dp), tint = Akarui.colors.accent) },
                trailingIcon = { if (current) Icon(Icons.Filled.Check, null) },
                modifier = Modifier.testTag("Choose ${choice.id}").semantics { this.selected = current },
                onClick = { if (current) dismiss() else choose(choice.id) },
            )
        }
    }
}

/** Insert rather than swap: every intervening tile moves exactly one place. */
internal fun List<Int>.moving(slot: Int, target: Int): List<Int> {
    if (target !in indices || slot !in this || this[target] == slot) return this
    return toMutableList().apply { remove(slot); add(target, slot) }
}

/** Keep hit testing in grid coordinates, independent of animated children or a changing slot order. */
@Composable
private fun reorderGrid(columns: Int, order: List<Int>, highlight: (Int?) -> Unit, reorder: (List<Int>) -> Unit): Modifier {
    val latest by rememberUpdatedState(order)
    val layoutDirection = LocalLayoutDirection.current
    return Modifier.pointerInput(columns, layoutDirection) {
        val rows = (order.size + columns - 1) / columns
        fun destination(point: Offset): Int {
            val column = (columns * point.x / size.width).toInt().coerceIn(0, columns - 1)
            val row = (rows * point.y / size.height).toInt().coerceIn(0, rows - 1)
            return row * columns + if (layoutDirection == LayoutDirection.Rtl) columns - column - 1 else column
        }
        var original = latest
        var slot = 0
        var active = false
        detectDragGesturesAfterLongPress(
            onDragStart = {
                active = true
                original = latest
                slot = original[destination(it)]
                highlight(slot)
            },
            onDragEnd = { active = false; highlight(null) },
            onDragCancel = {
                if (active) reorder(original)
                active = false
                highlight(null)
            },
        ) { change, _ ->
            change.consume()
            reorder(original.moving(slot, destination(change.position)))
        }
    }
}

/** TalkBack can move directly to any other position. Ctrl + an arrow moves one cell at a time. */
private fun Modifier.moveActions(position: Int, count: Int, columns: Int, direction: Int, move: (Int) -> Unit) = semantics {
    stateDescription = "Position ${position + 1} of $count"
    onClick(label = "Replace", action = null)
    customActions = (0 until count).filterNot { it == position }.map { target ->
        CustomAccessibilityAction("Move to position ${target + 1}") { move(target); true }
    }
}.onPreviewKeyEvent { event ->
    if (event.type != KeyEventType.KeyDown || !event.isCtrlPressed) return@onPreviewKeyEvent false
    val target = when (event.key) {
        Key.DirectionUp -> position - columns
        Key.DirectionDown -> position + columns
        Key.DirectionLeft -> position - direction
        Key.DirectionRight -> position + direction
        else -> return@onPreviewKeyEvent false
    }
    val horizontal = event.key == Key.DirectionLeft || event.key == Key.DirectionRight
    if (target in 0 until count && (!horizontal || target / columns == position / columns)) move(target)
    true
}
