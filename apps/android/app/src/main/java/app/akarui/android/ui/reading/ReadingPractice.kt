package app.akarui.android.ui.reading

import androidx.compose.foundation.layout.Column
import androidx.compose.runtime.*
import app.akarui.android.AppState
import app.akarui.android.protocol.PracticeWords
import app.akarui.android.protocol.arguments
import app.akarui.android.reading.ReadingTextSummary
import app.akarui.android.reading.ReadingLibrary
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText

/** The local library knows the text. Only the engine knows which words this session can ask. */
internal suspend fun AppState.practiceWords(words: List<String>): List<String> {
    if (words.isEmpty()) return emptyList()
    return engine.send("reading.practice", arguments("words" to words), PracticeWords.serializer()).words
}

@Composable
internal fun ReadingPractice(state: AppState, text: ReadingTextSummary, practise: (List<String>) -> Unit) {
    var vocabulary by remember(text.id) { mutableStateOf<ReadingLibrary.StudyVocabulary?>(null) }
    var supported by remember(text.id) { mutableStateOf(listOf<String>()) }
    LaunchedEffect(text.id) {
        val contents = state.attempt("Finding words in this text") { state.reading.library?.studyVocabulary(text.id) } ?: return@LaunchedEffect
        vocabulary = contents
        supported = state.attempt("Looking up words to practise") { state.practiceWords(contents.words) }.orEmpty()
    }
    val contents = vocabulary ?: return
    val profile = state.reading.profile
    val recalled = remember(contents, profile) { contents.words.count { it in profile.knownWords } }
    val strong = remember(contents, profile) { contents.kanji.count(profile::isStrong) }
    Column {
        if (contents.kanji.isNotEmpty()) MutedText("$strong / ${contents.kanji.size} strong kanji")
        if (contents.words.isNotEmpty()) MutedText("$recalled / ${contents.words.size} words recalled")
        if (supported.isNotEmpty()) LinkButton("Practise words from this text (${supported.size})", onClick = { practise(supported) })
    }
}
