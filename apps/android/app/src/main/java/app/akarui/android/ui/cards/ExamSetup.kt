package app.akarui.android.ui.cards

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.Assignment
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.CardShelf
import app.akarui.android.protocol.ExamOptions
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui

/** The displayed shelf, not the study plan, determines both the exam and its previous score. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun ExamLauncher(state: AppState, navigator: Navigator, shelf: CardShelf, hasCards: Boolean, compact: Boolean) {
    val membership = if (shelf.savedOnly) state.marks.savedVersion else 0
    var isOpen by rememberSaveable(shelf, hasCards, membership) { mutableStateOf(false) }
    var options by remember(shelf, hasCards, membership) { mutableStateOf<ExamOptions?>(null) }

    // Search is global, but exams are restricted to the current script and level. A nonempty
    // result grid need not have even one eligible card. Ask the engine before enabling the action.
    LaunchedEffect(shelf, hasCards, membership, isOpen) {
        if (!hasCards || options != null || (!isOpen && shelf.search.isEmpty())) return@LaunchedEffect
        options = state.attempt("Loading exam options") {
            state.engine.send("exam.options", shelf.request(), ExamOptions.serializer())
        }
        if ((options?.count ?: 0) == 0) isOpen = false
    }
    val enabled = hasCards && (options?.let { it.count > 0 } ?: shelf.search.isEmpty())
    if (compact) {
        TooltipBox(
            positionProvider = TooltipDefaults.rememberTooltipPositionProvider(TooltipAnchorPosition.Above),
            tooltip = { PlainTooltip { Text("Start Exam") } },
            state = rememberTooltipState(),
        ) {
            FilledTonalIconButton(onClick = { isOpen = true }, enabled = enabled) {
                Icon(Icons.AutoMirrored.Outlined.Assignment, contentDescription = "Start Exam")
            }
        }
    } else {
        FilledTonalButton(
            onClick = { isOpen = true },
            enabled = enabled,
            contentPadding = PaddingValues(horizontal = 16.dp, vertical = 8.dp),
        ) {
            Icon(Icons.AutoMirrored.Outlined.Assignment, contentDescription = null, modifier = Modifier.size(18.dp))
            Spacer(Modifier.width(8.dp))
            Text("Start Exam", maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }

    val loaded = options ?: return
    if (!isOpen || !enabled) return
    ModalBottomSheet(
        onDismissRequest = { isOpen = false },
        sheetState = rememberBottomSheetState(initialValue = SheetValue.Hidden, enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded)),
        containerColor = Akarui.colors.page,
    ) {
        ExamForm(loaded) { mode, count ->
            isOpen = false
            navigator.startSession(focus = SessionFocus(exam = shelf.exam(mode, count)))
        }
    }
}

private val sizes = listOf(10, 20, 50, 0)

@Composable
private fun ExamForm(options: ExamOptions, start: (String, Int) -> Unit) {
    var mode by rememberSaveable { mutableStateOf(options.mode) }
    var size by rememberSaveable { mutableIntStateOf(options.questionCount.takeIf { it in sizes } ?: -1) }
    var custom by rememberSaveable { mutableStateOf(if (size == -1) options.questionCount.toString() else "") }
    val available = options.modes.firstOrNull { it.value == mode }?.count ?: 0
    val count = if (size == -1) custom.toIntOrNull() else size
    val valid = available > 0 && count != null && (count in 1..10_000 || size == 0)

    Column(
        Modifier.fillMaxWidth().imePadding().verticalScroll(rememberScrollState()).padding(horizontal = 20.dp, vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        Title(options.category)
        MutedText("No hints or new cards. Exam answers don’t affect your study plan.")
        Heading("Mode")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            for (choice in options.modes) {
                FilterChip(selected = mode == choice.value, enabled = choice.count > 0, onClick = { mode = choice.value }, label = { Text(choice.label) })
            }
        }
        Heading(if (available == 1) "Questions · 1 card" else "Questions · $available cards")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            for (preset in sizes + (-1)) {
                val name = when (preset) { 0 -> "All"; -1 -> "Custom"; else -> preset.toString() }
                FilterChip(selected = size == preset, onClick = { size = preset }, label = { Text(name) })
            }
        }
        if (size == -1) {
            OutlinedTextField(
                value = custom,
                onValueChange = { if (it.all(Char::isDigit) && it.length < 9) custom = it },
                label = { Text("Number of questions (1–10,000)") },
                singleLine = true,
                isError = custom.isNotEmpty() && !valid,
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number, imeAction = ImeAction.Done),
                modifier = Modifier.fillMaxWidth(),
            )
        }
        PrimaryButton("Begin Exam", onClick = { if (valid) start(mode, count) }, enabled = valid, modifier = Modifier.fillMaxWidth())
    }
}
