package app.akarui.android.ui.decks

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.QuietButton
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** A lesson append is an engine operation so an older detail page cannot replace other edits. */
@Composable
internal fun AddWordToLesson(state: AppState, id: String, text: String) {
    var lessons by remember(id) { mutableStateOf<DeckLibrary?>(null) }
    var creating by rememberSaveable(id) { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    var addedTo by rememberSaveable(id) { mutableStateOf<String?>(null) }
    val scope = rememberCoroutineScope()

    fun loadChoices() {
        if (busy) return
        busy = true
        scope.launch {
            lessons = state.attempt("Opening your lessons") {
                withContext(Dispatchers.Default) {
                    state.engine.send("decks", arguments("script" to "words"), DeckLibrary.serializer())
                }
            }
            busy = false
        }
    }

    suspend fun update(command: String, vararg fields: Pair<String, Any?>): Boolean {
        val saved = state.attempt("Adding this word") {
            state.engine.send(command, arguments(*fields), DeckDetail.serializer())
        } ?: return false
        addedTo = saved.name
        state.sessionTypesChanged()
        return true
    }

    Column(horizontalAlignment = Alignment.CenterHorizontally) {
        Box {
            QuietButton("Add to Lesson", onClick = ::loadChoices, enabled = !busy)
            DropdownMenu(expanded = lessons != null, onDismissRequest = { lessons = null }) {
                DropdownMenuItem(text = { Text("New lesson") }, onClick = {
                    lessons = null
                    creating = true
                })
                for (deck in lessons?.custom.orEmpty()) {
                    val present = id in deck.wordIds
                    DropdownMenuItem(enabled = !present, text = { Text(if (present) "${deck.name} · Added" else deck.name) }, onClick = {
                        lessons = null
                        busy = true
                        scope.launch {
                            update("deck.add-word", "id" to deck.id, "wordId" to id)
                            busy = false
                        }
                    })
                }
            }
        }
        addedTo?.let { MutedText("In $it") }
    }
    if (creating) {
        val fields = DeckFields(script = "words", words = listOf(LessonWord(id, text)))
        WordLessonEditor(state, "New lesson", fields, dismiss = { creating = false }) { draft ->
            update("deck.create", *draft.engineArguments())
        }
    }
}
