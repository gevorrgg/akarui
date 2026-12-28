package app.akarui.android.ui.character

import app.akarui.android.ui.AwaitFirstContent
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.SheetValue
import androidx.compose.material3.rememberBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.lifecycleScope
import app.akarui.android.AppState
import app.akarui.android.protocol.CharacterDetail
import app.akarui.android.protocol.DrawingState
import app.akarui.android.protocol.ReadingChoice
import app.akarui.android.protocol.StrokePresentation
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CharacterCard
import app.akarui.android.ui.components.DrawingPad
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MarkButtons
import app.akarui.android.ui.components.MasteryStarsWithDescription
import app.akarui.android.ui.components.ModelStroke
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.StrokeCanvas
import app.akarui.android.ui.components.StrokeScene
import app.akarui.android.ui.components.Furigana
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.SpeakerButton
import app.akarui.android.ui.components.rememberStrokeOrderAnimation
import app.akarui.android.ui.components.rememberStrokePaths
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** Everything about one character, from the cards, the progress page or a summary. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun CharacterSheet(state: AppState, navigator: Navigator, symbol: String, onDismiss: () -> Unit) {
    var detail by remember(symbol) { mutableStateOf<CharacterDetail?>(null) }

    val progress by state.progressVersion.collectAsStateWithLifecycle()
    LaunchedEffect(symbol, progress) {
        detail = state.attempt("Opening $symbol") { state.engine.send("character", arguments("symbol" to symbol), CharacterDetail.serializer()) }
    }

    if (detail == null) AwaitFirstContent()
    ModalBottomSheet(
        onDismissRequest = onDismiss,
        sheetState = rememberBottomSheetState(
            initialValue = SheetValue.Hidden,
            enabledValues = setOf(SheetValue.Hidden, SheetValue.Expanded),
        ),
        containerColor = Akarui.colors.page,
    ) {
        val shown = detail

        if (shown == null) {
            MutedText("Getting ready…", Modifier.padding(32.dp))
        } else {
            CharacterDetailContent(state, navigator, shown, onChanged = { detail = it })
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun CharacterDetailContent(state: AppState, navigator: Navigator, detail: CharacterDetail, onChanged: (CharacterDetail) -> Unit) {
    val speak: ((String) -> Unit)? = if (state.speech.isAvailable) state::speak else null

    Column(
        modifier = Modifier.verticalScroll(rememberScrollState()).padding(horizontal = 20.dp).padding(bottom = 32.dp),
        verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap),
    ) {
        FlowRow(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            detail.mark?.let { MarkButtons(state, it) }
            PrimaryButton("Study it now", onClick = { navigator.startSession(listOf(detail.card.symbol)) })
        }

        CharacterCard(detail.card.copy(words = emptyList()), speak)
        detail.mastery?.let { MasteryStarsWithDescription(it) }

        if (detail.strokes.paths.isNotEmpty()) {
            Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
                StrokeOrder(detail.strokes)
            }
        }

        ReadingChoices(state, "On'yomi to show", "on", detail, detail.onReadingChoices, onChanged)
        ReadingChoices(state, "Kun'yomi to show", "kun", detail, detail.kunReadingChoices, onChanged)

        if (detail.words.isNotEmpty()) {
            Heading("Words")
            detail.words.forEach { WordWithMarks(state, it, speak, navigator::openWord) }
        }

        Heading("Practise writing")
        PracticePad(state, detail.card.symbol)

        if (detail.skills.isNotEmpty()) {
            Heading("Memory")
            for (skill in detail.skills) {
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                    Text(skill.name, Modifier.weight(1f), color = Akarui.colors.ink)
                    MutedText("${(skill.strength * 100).toInt()}% · ${skill.nextReview}", fontSize = 13.sp)
                }
            }
        }

        NoteField(state, detail)
    }
}

/** A word in the kanji sheet is a target of its own, not an alias for the heading character. */
@Composable
private fun WordWithMarks(state: AppState, word: WordPresentation, speak: ((String) -> Unit)?, open: (String) -> Unit) {
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        val action = word.mark?.let { mark -> Modifier.clickable(onClickLabel = "Open word") { open(mark.id) } } ?: Modifier
        Column(Modifier.weight(1f).then(action)) {
            if (word.segments.isEmpty()) JapaneseText(word.text, fontSize = 22.sp)
            else Furigana(word.segments, fontSize = 22.sp, wraps = true)
            MutedText(word.meaning)
        }
        SpeakerButton(word.reading, speak)
        word.mark?.let { MarkButtons(state, it, visibleName = word.text) }
    }
}

@Composable
internal fun StrokeOrder(strokes: StrokePresentation) {
    val paths = rememberStrokePaths(strokes.paths)
    var playCount by remember { mutableIntStateOf(0) }
    val progress = rememberStrokeOrderAnimation(paths, playCount, Akarui.appearance.usesAnimations)
    val colors = Akarui.colors

    val scene = StrokeScene(
        strokes = progress.mapIndexed { index, share -> ModelStroke(index, colors.ink, progress = share) },
        numbers = strokes.numberPositions.mapIndexed { index, position -> position to "${index + 1}" },
        numberColor = colors.accent,
    )

    Column(horizontalAlignment = Alignment.CenterHorizontally) {
        StrokeCanvas(paths, scene, 180.dp)
        LinkButton("Stroke order", onClick = { playCount += 1 })
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ReadingChoices(state: AppState, title: String, kind: String, detail: CharacterDetail, choices: List<ReadingChoice>, onChanged: (CharacterDetail) -> Unit) {
    if (choices.size < 2) {
        return
    }

    val scope = rememberCoroutineScope()

    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        MutedText(title)
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            for (choice in choices) {
                FilterChip(
                    selected = choice.isChosen,
                    onClick = {
                        scope.launch {
                            val request = arguments("symbol" to detail.card.symbol, "kind" to kind, "reading" to choice.storedForm)
                            state.attempt("Choosing the reading") {
                                state.engine.send("character.prefer-reading", request, CharacterDetail.serializer())
                            }?.let(onChanged)
                        }
                    },
                    label = { Text(choice.reading.stem + choice.reading.okurigana, fontFamily = Akarui.appearance.characterFont) },
                )
            }
        }
    }
}

/** A pad for practice: the engine guides it, and nothing here changes the learner's progress. */
@Composable
private fun PracticePad(state: AppState, symbol: String) {
    var drawing by remember(symbol) { mutableStateOf<DrawingState?>(null) }

    LaunchedEffect(symbol) {
        drawing = state.attempt("Opening the writing pad") { state.engine.send("drawing.start", arguments("symbol" to symbol), DrawingState.serializer()) }
    }

    drawing?.let { shown ->
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            DrawingPad(state, shown)
        }
    }
}

/** Commit the final draft even when Back or a word link closes the sheet during the debounce. */
@Composable
private fun NoteField(state: AppState, detail: CharacterDetail) {
    val symbol = detail.card.symbol
    var note by rememberSaveable(symbol) { mutableStateOf(detail.note) }
    var submitted by remember(symbol) { mutableStateOf(detail.note) }
    val writer = LocalLifecycleOwner.current.lifecycleScope

    fun saveDraft() {
        val text = note
        val previous = submitted
        if (text == previous) return
        submitted = text
        writer.launch {
            val saved = state.attempt("Saving your note") {
                state.engine.send("character.note", arguments("symbol" to symbol, "text" to text))
            }
            if (saved == null && submitted == text) submitted = previous
        }
    }

    DisposableEffect(symbol) { onDispose { saveDraft() } }
    LaunchedEffect(note) {
        delay(600)
        saveDraft()
    }

    OutlinedTextField(
        value = note,
        onValueChange = { note = it },
        modifier = Modifier.fillMaxWidth(),
        label = { Text("Your note") },
        minLines = 2,
    )
}
