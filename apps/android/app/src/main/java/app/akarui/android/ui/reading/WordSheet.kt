package app.akarui.android.ui.reading

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowForward
import androidx.compose.material.icons.automirrored.outlined.VolumeUp
import androidx.compose.material.icons.outlined.AddCircleOutline
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.School
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.Text
import androidx.compose.material3.SheetValue
import androidx.compose.material3.rememberBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.CharacterDetail
import app.akarui.android.protocol.MarkLookup
import app.akarui.android.protocol.MarkState
import app.akarui.android.protocol.arguments
import app.akarui.android.reading.ReaderProfile
import app.akarui.android.reading.ReadingPiece
import app.akarui.android.reading.ReadingState
import app.akarui.android.reading.ReadingVocabulary
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MarkButtons
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/**
 * What a tapped word is: its surface, reading, part of speech and meaning, and each of its kanji
 * with its meaning, how well the learner knows it, and Add to My list. Half the screen, pulled up for more.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun WordSheet(state: AppState, reading: ReadingState, piece: ReadingPiece, dismiss: () -> Unit, practise: (List<String>) -> Unit, openCharacter: (String) -> Unit, openWord: (String) -> Unit) {
    var word by remember(piece) { mutableStateOf<ReadingVocabulary?>(null) }
    /** The kanji of the word that AKARUI teaches, as the engine describes them. */
    val taughtKanji = remember(piece) { mutableStateMapOf<String, CharacterDetail>() }
    val notTaughtKanji = remember(piece) { mutableStateMapOf<String, Boolean>() }
    val scope = rememberCoroutineScope()

    var available by remember(piece) { mutableStateOf<List<String>>(emptyList()) }
    var wordMark by remember(piece) { mutableStateOf<MarkState?>(null) }
    val progress by state.progressVersion.collectAsStateWithLifecycle()
    LaunchedEffect(piece, progress) {
        piece.vocabularyId?.let { id -> word = reading.library?.vocabulary(id) }
        // A conjugated surface or one of its kanji is not the dictionary headword.
        wordMark = word?.let { entry ->
            state.attempt("Looking up the word's marks") {
                val lookup = arguments("kind" to "word", "text" to entry.lemma, "reading" to entry.reading)
                state.engine.send("marks.get", lookup, MarkLookup.serializer()).mark
            }
        }
        val forms = listOfNotNull(word?.lemma, piece.originalText).distinct()
        available = state.attempt("Looking up this word") { state.practiceWords(forms) }.orEmpty()

        for (symbol in piece.kanji) {
            val detail = loadTaughtKanji(state, reading, symbol)

            if (detail != null) {
                taughtKanji[symbol] = detail
            } else {
                notTaughtKanji[symbol] = true
            }
        }
    }

    suspend fun toggleInMyList(symbol: String) {
        toggleKanjiInMyList(state, symbol)?.let { taughtKanji[symbol] = it }
    }

    ModalBottomSheet(onDismissRequest = dismiss, sheetState = rememberBottomSheetState(initialValue = SheetValue.Hidden, enabledValues = setOf(SheetValue.Hidden, SheetValue.PartiallyExpanded, SheetValue.Expanded)), containerColor = Akarui.colors.surface) {
        Column(
            Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).padding(horizontal = 24.dp).padding(bottom = 32.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp),
        ) {
            WordHeading(state, piece, word)

            WordMeaning(word, piece)
            if (available.isNotEmpty() || wordMark != null) {
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                    if (available.isNotEmpty()) {
                        LinkButton("Practise this word", onClick = { practise(available.take(1)) }, modifier = Modifier.weight(1f))
                    }
                    wordMark?.let { MarkButtons(state, it) }
                }
                wordMark?.let { mark ->
                    LinkButton("Open word card", onClick = { openWord(mark.id) })
                }
            }

            for (symbol in piece.kanji) {
                KanjiOfWordRow(
                    symbol = symbol,
                    detail = taughtKanji[symbol],
                    isNotTaught = notTaughtKanji[symbol] == true,
                    profile = reading.profile,
                    toggleInMyList = { scope.launch { toggleInMyList(symbol) } },
                    open = { openCharacter(symbol) },
                )
                taughtKanji[symbol]?.mark?.let { mark ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.End) {
                        MarkButtons(state, mark, visibleName = symbol)
                    }
                }
            }

            val taughtSymbols = piece.kanji.filter { taughtKanji[it] != null }

            if (taughtSymbols.size > 1) {
                AddAllToMyListButton(
                    enabled = !taughtSymbols.all { taughtKanji[it]?.isListed == true },
                    addAll = {
                        scope.launch {
                            for (symbol in taughtSymbols) {
                                if (taughtKanji[symbol]?.isListed == false) {
                                    toggleInMyList(symbol)
                                }
                            }
                        }
                    },
                )
            }
        }
    }
}

/** The word exactly as tapped with its reading, and a speaker button when the device can speak Japanese. */
@Composable
private fun WordHeading(state: AppState, piece: ReadingPiece, word: ReadingVocabulary?) {
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont
    val headword = piece.text
    val pronunciation = piece.form?.pronunciation ?: word?.reading?.takeIf { word.lemma == headword }
    val reading = pronunciation?.takeIf { it != headword }

    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        SelectionContainer(Modifier.weight(1f)) {
            Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text(headword, fontFamily = font, fontSize = 30.sp, color = colors.ink)

                piece.form?.romaji?.let { Text(it, color = colors.muted, fontSize = 16.sp) }
                if (reading != null) {
                    Text(reading, fontFamily = font, fontSize = 17.sp, color = colors.muted, modifier = Modifier.padding(bottom = 4.dp))
                }
            }
        }

        if (state.speech.isAvailable) {
            IconButton(onClick = { state.speak(pronunciation ?: piece.text) }) {
                Icon(Icons.AutoMirrored.Outlined.VolumeUp, contentDescription = "Say ${piece.text}", tint = colors.accent)
            }
        }
    }
}

/** The part of speech (and how the word is written here, when that differs), its meaning, and whether AKARUI teaches it. */
@Composable
private fun WordMeaning(word: ReadingVocabulary?, piece: ReadingPiece) {
    val colors = Akarui.colors
    val lemma = word?.lemma?.takeIf { it != piece.text }
    val meaning = piece.form?.meaning ?: word?.gloss?.takeIf { it.isNotBlank() }

    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        if (meaning != null) Text(meaning, color = colors.ink, fontSize = 16.sp)
        else if (word != null || piece.vocabularyId == null) MutedText("No reliable offline translation for this word.")
        if (word != null) MutedText(listOfNotNull(partOfSpeechName(word.partOfSpeech), lemma?.let { "Dictionary form: $it" }).joinToString(" · "))

        if (word?.isAkaruiWord == true) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                Icon(Icons.Outlined.School, contentDescription = null, tint = colors.muted, modifier = Modifier.size(16.dp))
                MutedText("One of AKARUI's study words", fontSize = 13.sp)
            }
        }
    }
}

/**
 * One kanji of the word: its meaning, readings and how well the learner knows it, with buttons to add
 * it to My list and to open it. A kanji AKARUI does not teach says so; one still loading shows a spinner.
 */
@Composable
private fun KanjiOfWordRow(
    symbol: String,
    detail: CharacterDetail?,
    isNotTaught: Boolean,
    profile: ReaderProfile,
    toggleInMyList: () -> Unit,
    open: () -> Unit,
) {
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont

    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(symbol, fontFamily = font, fontSize = 32.sp, color = colors.ink, modifier = Modifier.width(44.dp), textAlign = TextAlign.Center)

        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            when {
                detail != null -> {
                    Text(detail.card.meaning, color = colors.ink, maxLines = 2, overflow = TextOverflow.Ellipsis)
                    Text(detail.card.readings.joinToString("、") { it.stem + it.okurigana }, fontFamily = font, fontSize = 13.sp, color = colors.muted, maxLines = 1, overflow = TextOverflow.Ellipsis)
                    MutedText(knowledgeDescription(profile, symbol), fontSize = 12.sp)
                }
                isNotTaught -> MutedText("Not among AKARUI's kanji")
                else -> CircularProgressIndicator(Modifier.size(16.dp), strokeWidth = 2.dp, color = colors.accent)
            }
        }

        if (detail != null) {
            IconButton(onClick = toggleInMyList) {
                if (detail.isListed) {
                    Icon(Icons.Outlined.CheckCircle, contentDescription = "Remove $symbol from My list", tint = colors.good)
                } else {
                    Icon(Icons.Outlined.AddCircleOutline, contentDescription = "Add $symbol to My list", tint = colors.accent)
                }
            }

            IconButton(onClick = open) {
                Icon(Icons.AutoMirrored.Outlined.ArrowForward, contentDescription = "Open $symbol", tint = colors.ink)
            }
        }
    }
}

@Composable
private fun AddAllToMyListButton(enabled: Boolean, addAll: () -> Unit) {
    val colors = Akarui.colors

    FilledTonalButton(
        onClick = addAll,
        enabled = enabled,
        colors = ButtonDefaults.filledTonalButtonColors(containerColor = colors.accentSoft, contentColor = colors.accent),
    ) {
        Icon(Icons.Outlined.AddCircleOutline, contentDescription = null, modifier = Modifier.size(18.dp))
        Spacer(Modifier.width(8.dp))
        Text("Add All to My List")
    }
}

// Engine requests

/** The engine's description of a kanji AKARUI teaches; null for any other kanji, or when the engine fails. */
private suspend fun loadTaughtKanji(state: AppState, reading: ReadingState, symbol: String): CharacterDetail? {
    if (reading.library?.isAkaruiKanji(symbol) != true) {
        return null
    }

    return runCatching { state.engine.send("character", arguments("symbol" to symbol), CharacterDetail.serializer()) }.getOrNull()
}

/**
 * Adds a kanji to My list, or takes it out. My list is the existing study list: the same engine
 * command as the character page uses. Returns the kanji as it now is, or null when the engine refused.
 */
private suspend fun toggleKanjiInMyList(state: AppState, symbol: String): CharacterDetail? {
    val updated = state.attempt("Changing My list") {
        state.engine.send("character.toggle-list", arguments("symbol" to symbol), CharacterDetail.serializer())
    } ?: return null

    state.sessionTypesChanged()
    return updated
}

// Descriptions

/** "New to you", "Learned", or "Learning · 40%". */
private fun knowledgeDescription(profile: ReaderProfile, symbol: String): String {
    val strength = profile.strengths[symbol] ?: return "New to you"

    if (profile.isStrong(symbol)) {
        return "Learned"
    }

    return "Learning · ${(strength * 100).toInt()}%"
}

/** The English name of a Japanese part of speech, as the dictionary names it. */
private fun partOfSpeechName(japaneseName: String): String = when (japaneseName) {
    "名詞" -> "Noun"
    "数詞" -> "Number and counter"
    "動詞" -> "Verb"
    "形容詞" -> "Adjective"
    "副詞" -> "Adverb"
    "助詞" -> "Particle"
    "助動詞" -> "Auxiliary"
    "連体詞" -> "Pre-noun adjectival"
    "接続詞" -> "Conjunction"
    "感動詞" -> "Interjection"
    "接頭詞" -> "Prefix"
    "フィラー" -> "Filler"
    else -> japaneseName
}
