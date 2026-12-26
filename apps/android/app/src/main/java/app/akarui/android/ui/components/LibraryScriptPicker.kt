package app.akarui.android.ui.components

import androidx.compose.runtime.Composable
import app.akarui.android.protocol.Choice
import kotlinx.serialization.json.JsonPrimitive

internal val LibraryScripts = listOf(
    Choice(JsonPrimitive("kanji"), "Kanji"),
    Choice(JsonPrimitive("hiragana"), "Hiragana"),
    Choice(JsonPrimitive("katakana"), "Katakana"),
)

/** The same script control on Cards and Lessons: one menu on phones, all choices side by side on tablets. */
@Composable
internal fun LibraryScriptPicker(script: String, isCompact: Boolean, choose: (String) -> Unit) {
    if (isCompact) {
        ChoiceMenu(LibraryScripts, script, "Script", choose)
    } else {
        SegmentedChoice(LibraryScripts, script, onChoose = choose)
    }
}
