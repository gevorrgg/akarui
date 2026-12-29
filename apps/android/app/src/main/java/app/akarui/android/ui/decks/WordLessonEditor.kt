package app.akarui.android.ui.decks

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.listSaver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.paneTitle
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import app.akarui.android.AppState
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.DiscardChanges
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.primaryButtonColors
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** Keep the display spelling alongside the opaque dictionary identity, never in place of it. */
internal data class LessonWord(val id: String, val text: String)

private val WordsSaver = listSaver<List<LessonWord>, String>(
    save = { words -> words.flatMap { listOf(it.id, it.text) } },
    restore = { saved -> saved.chunked(2).map { LessonWord(it[0], it[1]) } },
)

/** One bounded, keyboard-aware editor; searching never replaces the ordered draft. */
@Composable
internal fun WordLessonEditor(
    state: AppState,
    title: String,
    fields: DeckFields,
    dismiss: () -> Unit,
    save: suspend (DeckFields) -> Boolean,
) {
    var name by rememberSaveable { mutableStateOf(fields.name) }
    var description by rememberSaveable { mutableStateOf(fields.description) }
    var words by rememberSaveable(stateSaver = WordsSaver) { mutableStateOf(fields.words) }
    var search by rememberSaveable { mutableStateOf("") }
    var offset by rememberSaveable { mutableIntStateOf(0) }
    var discarding by rememberSaveable { mutableStateOf(false) }
    var saving by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val draft = fields.copy(name = name, description = description, words = words)

    fun cancel() {
        if (saving) return
        if (draft == fields) dismiss() else discarding = true
    }

    fun commit() {
        if (saving) return
        saving = true
        scope.launch {
            try {
                if (save(draft.copy(name = name.trim(), description = description.trim()))) dismiss()
            } finally {
                saving = false
            }
        }
    }

    Dialog(onDismissRequest = ::cancel, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Surface(
            Modifier.imePadding().padding(16.dp).widthIn(max = 560.dp).heightIn(max = 500.dp).fillMaxWidth(),
            shape = MaterialTheme.shapes.extraLarge, color = Akarui.colors.surface,
        ) {
            Column(Modifier.padding(horizontal = 16.dp, vertical = 10.dp).semantics { paneTitle = title }) {
                val largeText = LocalDensity.current.fontScale > 1.25f
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.End, verticalAlignment = Alignment.CenterVertically) {
                    if (!largeText) Heading(title, Modifier.weight(1f))
                    TextButton(onClick = ::cancel, enabled = !saving) { Text("Cancel") }
                    Button(
                        onClick = ::commit,
                        enabled = !saving && name.isNotBlank() && words.isNotEmpty(),
                        colors = primaryButtonColors(),
                    ) { Text("Save") }
                }
                val results = rememberWordSearch(state, search.trim(), offset)
                LazyColumn(
                    Modifier.weight(1f).testTag("Word lesson draft"),
                    contentPadding = PaddingValues(vertical = 10.dp),
                    verticalArrangement = Arrangement.spacedBy(8.dp),
                ) {
                    // Keep both actions reachable even in a short landscape viewport with the IME up.
                    if (largeText) item("title") { Heading(title) }
                    item("name") {
                        OutlinedTextField(name, { name = it }, Modifier.fillMaxWidth(), label = { Text("Name") }, singleLine = true)
                    }
                    item("description") {
                        OutlinedTextField(description, { description = it }, Modifier.fillMaxWidth(),
                            label = { Text("Description (optional)") }, singleLine = true)
                    }
                    item("search") {
                        OutlinedTextField(search, { search = it; offset = 0 }, Modifier.fillMaxWidth().testTag("Find words"),
                            label = { Text("Find words") }, singleLine = true,
                            trailingIcon = {
                                if (search.isNotEmpty()) IconButton(onClick = { search = "" }) {
                                    Icon(Icons.Outlined.Close, contentDescription = "Clear word search")
                                }
                            })
                    }
                    if (results != null && results.search == search.trim()) {
                        if (results.matchedCount == 0) item { MutedText(results.emptyText.ifBlank { "No words found." }) }
                        if (results.matchedCount > SearchPageSize) item {
                            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.SpaceBetween) {
                                TextButton(enabled = offset > 0, onClick = { offset -= SearchPageSize }) { Text("Previous") }
                                MutedText("${offset + 1}–${offset + results.entries.size} / ${results.matchedCount}")
                                TextButton(enabled = offset + SearchPageSize < results.matchedCount, onClick = { offset += SearchPageSize }) {
                                    Text("Next")
                                }
                            }
                        }
                        items(results.entries, key = { "result:${it.mark.id}" }) { entry ->
                            val selected = words.any { it.id == entry.mark.id }
                            Row(
                                Modifier.fillMaxWidth().heightIn(min = 48.dp)
                                    .clickable(enabled = !selected, role = Role.Button, onClickLabel = "Add word") {
                                        if (words.none { it.id == entry.mark.id }) words = words + LessonWord(entry.mark.id, entry.text)
                                        search = ""
                                    },
                                verticalAlignment = Alignment.CenterVertically,
                            ) {
                                Column(Modifier.weight(1f)) {
                                    Text(entry.text, color = Akarui.colors.ink, fontFamily = Akarui.appearance.characterFont)
                                    val reading = entry.reading.takeUnless { it == entry.text }
                                    MutedText(listOfNotNull(reading, entry.meaning).filter { it.isNotBlank() }.joinToString(" · "))
                                }
                                Icon(if (selected) Icons.Outlined.Check else Icons.Outlined.Add,
                                    contentDescription = if (selected) "Already added" else "Add ${entry.text}", tint = Akarui.colors.accent)
                            }
                        }
                    }
                    item("selection") { Heading("Words · ${words.size}") }
                    itemsIndexed(words, key = { _, word -> word.id }) { index, word ->
                        LessonWordRow(word, index, words) { words = it }
                    }
                }
            }
        }
    }
    if (discarding) DiscardChanges(dismiss) { discarding = false }
}

private const val SearchPageSize = 20

/** Keep temporary search output bounded. A stale result can never add a different entry. */
@Composable
private fun rememberWordSearch(state: AppState, query: String, offset: Int): BrowseState? {
    var results by remember(query, offset) { mutableStateOf<BrowseState?>(null) }
    LaunchedEffect(query, offset) {
        if (query.isBlank()) return@LaunchedEffect
        if (offset == 0) delay(180)
        results = state.attempt("Searching words") {
            val request = arguments("script" to "words", "search" to query, "limit" to SearchPageSize, "offset" to offset)
            withContext(Dispatchers.Default) { state.engine.send("browse", request, BrowseState.serializer()) }
        }
    }
    return results
}

@Composable
private fun LessonWordRow(word: LessonWord, index: Int, words: List<LessonWord>, change: (List<LessonWord>) -> Unit) {
    fun move(destination: Int) {
        if (destination in words.indices) change(words.toMutableList().apply { add(destination, removeAt(index)) })
    }
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Text(word.text, Modifier.weight(1f), fontFamily = Akarui.appearance.characterFont, color = Akarui.colors.ink)
        IconButton(enabled = index > 0, onClick = { move(index - 1) }) {
            Icon(Icons.Outlined.ArrowUpward, contentDescription = "Move ${word.text} up")
        }
        IconButton(enabled = index < words.lastIndex, onClick = { move(index + 1) }) {
            Icon(Icons.Outlined.ArrowDownward, contentDescription = "Move ${word.text} down")
        }
        IconButton(onClick = { change(words - word) }) {
            Icon(Icons.Outlined.RemoveCircleOutline, contentDescription = "Remove ${word.text}")
        }
    }
}
