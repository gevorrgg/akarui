package app.akarui.android.ui.reading

import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.offset
import androidx.compose.ui.draw.clip
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.wrapContentWidth
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.automirrored.outlined.ArrowForward
import androidx.compose.material.icons.automirrored.outlined.VolumeUp
import androidx.compose.material.icons.outlined.AddCircleOutline
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.ExpandLess
import androidx.compose.material.icons.outlined.ExpandMore
import androidx.compose.material.icons.outlined.FormatSize
import androidx.compose.material.icons.outlined.School
import androidx.compose.material.icons.outlined.TextDecrease
import androidx.compose.material.icons.outlined.TextIncrease
import androidx.compose.material.icons.outlined.TaskAlt
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.foundation.layout.navigationBars
import androidx.compose.foundation.layout.asPaddingValues
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.CharacterDetail
import app.akarui.android.protocol.arguments
import app.akarui.android.reading.ReaderProfile
import app.akarui.android.reading.ReadingDocument
import app.akarui.android.reading.ReadingParagraph
import app.akarui.android.reading.ReadingPiece
import app.akarui.android.reading.ReadingState
import app.akarui.android.reading.ReadingVocabulary
import app.akarui.android.reading.Ruby
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.FlowPreview
import kotlinx.coroutines.flow.debounce
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.launch

/** Which furigana the reader shows. */
enum class FuriganaMode(val raw: String, val label: String) {
    All("all", "All"),
    /** Only over kanji the learner has not made strong yet. */
    NewKanji("newKanji", "New Kanji"),
    None("none", "None");

    companion object {
        fun fromRaw(raw: String?): FuriganaMode = entries.firstOrNull { it.raw == raw } ?: NewKanji
    }
}

/**
 * The reading experience: one text, paragraph by paragraph, with furigana over its words. Tapping a word
 * shows what it is and its kanji, each of which can be added to My list or opened. The reader remembers
 * where the learner was, and Mark as Read records the text as finished.
 */
@OptIn(ExperimentalMaterial3Api::class, FlowPreview::class)
@Composable
fun Reader(state: AppState, reading: ReadingState, uid: String, back: () -> Unit, openCharacter: (String) -> Unit) {
    val preferences = readingPreferences(LocalContext.current)
    var furiganaMode by remember { mutableStateOf(FuriganaMode.fromRaw(preferences.getString("furigana", null))) }
    var textSize by remember { mutableFloatStateOf(preferences.getFloat("textSize", 20f)) }
    var document by remember(uid) { mutableStateOf<ReadingDocument?>(null) }
    var problem by remember(uid) { mutableStateOf<String?>(null) }
    var isShowingOptions by remember { mutableStateOf(false) }
    /** The word whose sheet is open, kept outside the list so that scrolling does not close it. */
    var openedPiece by remember(uid) { mutableStateOf<ReadingPiece?>(null) }
    val scope = rememberCoroutineScope()
    val colors = Akarui.colors
    val isFinished = reading.entry(uid)?.finishedAt != null

    DisposableEffect(Unit) {
        state.hidesNavigation = true
        onDispose { state.hidesNavigation = false }
    }

    LaunchedEffect(uid) {
        reading.open()
        val library = reading.library
        if (library == null) {
            problem = reading.problem
            return@LaunchedEffect
        }
        try {
            val opened = library.document(uid)
            document = opened
            reading.recordOpening(opened.summary)
        } catch (error: Exception) {
            problem = error.message ?: "This text cannot be opened."
        }
    }

    fun changeSize(change: Float) {
        textSize = (textSize + change).coerceIn(14f, 36f)
        preferences.edit().putFloat("textSize", textSize).apply()
    }

    fun toggleFinished() {
        scope.launch { reading.setFinished(uid, !isFinished) }
    }

    Column(Modifier.fillMaxSize().background(colors.page)) {
        TopAppBar(
            title = { Text(document?.summary?.title ?: "", fontFamily = Akarui.appearance.characterFont, maxLines = 1, overflow = TextOverflow.Ellipsis) },
            navigationIcon = {
                IconButton(onClick = back) { Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back to Reading") }
            },
            actions = {
                // As in a reading app: the look of the text in one menu.
                Box {
                    IconButton(onClick = { isShowingOptions = true }) { Icon(Icons.Outlined.FormatSize, contentDescription = "Text options") }
                    DropdownMenu(expanded = isShowingOptions, onDismissRequest = { isShowingOptions = false }) {
                        Row(Modifier.padding(horizontal = 12.dp), verticalAlignment = Alignment.CenterVertically) {
                            IconButton(onClick = { changeSize(-2f) }, enabled = textSize > 14f) { Icon(Icons.Outlined.TextDecrease, contentDescription = "Smaller text") }
                            Text("${textSize.toInt()}", modifier = Modifier.width(40.dp), textAlign = androidx.compose.ui.text.style.TextAlign.Center, color = colors.ink)
                            IconButton(onClick = { changeSize(2f) }, enabled = textSize < 36f) { Icon(Icons.Outlined.TextIncrease, contentDescription = "Larger text") }
                        }
                        HorizontalDivider()
                        Text("Furigana", fontSize = 13.sp, color = colors.muted, modifier = Modifier.padding(start = 16.dp, top = 8.dp, bottom = 4.dp))
                        for (mode in FuriganaMode.entries) {
                            DropdownMenuItem(
                                text = { Text(mode.label) },
                                leadingIcon = { RadioButton(selected = mode == furiganaMode, onClick = null) },
                                onClick = {
                                    furiganaMode = mode
                                    preferences.edit().putString("furigana", mode.raw).apply()
                                },
                            )
                        }
                    }
                }
                IconButton(onClick = ::toggleFinished, enabled = document != null) {
                    if (isFinished) {
                        Icon(Icons.Outlined.CheckCircle, contentDescription = "Read. Tap to mark it unread.", tint = colors.good)
                    } else {
                        Icon(Icons.Outlined.TaskAlt, contentDescription = "Mark as read")
                    }
                }
            },
            colors = TopAppBarDefaults.topAppBarColors(
                containerColor = colors.page,
                titleContentColor = colors.ink,
                navigationIconContentColor = colors.ink,
                actionIconContentColor = colors.ink,
            ),
            windowInsets = WindowInsets(0),
        )

        val opened = document
        when {
            opened != null -> {
                val startParagraph = remember(uid) { reading.entry(uid)?.paragraph ?: 0 }
                // The header is the first item; paragraph n is item n + 1.
                val listState = rememberLazyListState(initialFirstVisibleItemIndex = if (startParagraph > 0) startParagraph + 1 else 0)

                LaunchedEffect(listState, uid) {
                    snapshotFlow { listState.firstVisibleItemIndex }
                        .distinctUntilChanged()
                        .debounce(600)
                        .collect { index -> reading.recordPosition(uid, maxOf(0, index - 1).coerceAtMost(opened.paragraphs.size - 1)) }
                }

                val textUnit = textSize.sp
                LazyColumn(
                    state = listState,
                    modifier = Modifier.fillMaxSize(),
                    contentPadding = PaddingValues(start = 20.dp, end = 20.dp, top = 16.dp, bottom = 16.dp + WindowInsets.navigationBars.asPaddingValues().calculateBottomPadding()),
                    verticalArrangement = Arrangement.spacedBy((textSize * 0.7f).dp),
                    horizontalAlignment = Alignment.CenterHorizontally,
                ) {
                    item(key = "header") { ReaderHeader(opened, reading, textSize, Modifier.widthIn(max = 720.dp).fillMaxWidth()) }
                    items(opened.paragraphs, key = { it.id }) { paragraph ->
                        ReaderParagraph(
                            paragraph = paragraph,
                            size = textUnit,
                            mode = furiganaMode,
                            profile = reading.profile,
                            openPiece = { piece -> openedPiece = piece },
                            modifier = Modifier.widthIn(max = 720.dp).fillMaxWidth(),
                        )
                    }
                    item(key = "footer") { ReaderFooter(opened, isFinished, ::toggleFinished, Modifier.widthIn(max = 720.dp).fillMaxWidth().padding(top = 24.dp)) }
                }

                openedPiece?.let { piece ->
                    WordSheet(state, reading, piece, dismiss = { openedPiece = null }, openCharacter = { symbol ->
                        openedPiece = null
                        openCharacter(symbol)
                    })
                }
            }
            problem != null -> CenteredMessage("This text cannot be opened. $problem")
            else -> Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) { CircularProgressIndicator(color = colors.accent) }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ReaderHeader(document: ReadingDocument, reading: ReadingState, textSize: Float, modifier: Modifier) {
    val summary = document.summary
    val colors = Akarui.colors

    SelectionContainer(modifier) {
        Column(verticalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.padding(bottom = 8.dp)) {
            Text(summary.title, fontFamily = Akarui.appearance.characterFont, fontSize = (textSize * 1.6f).sp, lineHeight = (textSize * 2f).sp, color = colors.ink)
            summary.subtitle?.let { Text(it, fontFamily = Akarui.appearance.characterFont, fontSize = textSize.sp, color = colors.muted) }
            FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp), itemVerticalAlignment = Alignment.CenterVertically) {
                LevelBadge(summary.level)
                MutedText(listOfNotNull(summary.author, summary.titleEnglish, "${summary.readingMinutes} min", "%,d characters".format(summary.characters)).joinToString(" · "))
            }
            if (document.categories.isNotEmpty()) {
                MutedText(document.categories.mapNotNull { reading.categoryName(it) }.joinToString(" · "), fontSize = 13.sp)
            }
        }
    }
}

@Composable
private fun ReaderFooter(document: ReadingDocument, isFinished: Boolean, toggleFinished: () -> Unit, modifier: Modifier) {
    val provenance = document.provenance
    val colors = Akarui.colors
    val context = LocalContext.current
    var isShowingSource by remember { mutableStateOf(false) }

    Column(modifier, verticalArrangement = Arrangement.spacedBy(12.dp)) {
        HorizontalDivider(color = colors.ghost)

        Button(onClick = toggleFinished, colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent)) {
            Icon(if (isFinished) Icons.Outlined.CheckCircle else Icons.Outlined.TaskAlt, contentDescription = null, modifier = Modifier.size(18.dp))
            Spacer(Modifier.width(8.dp))
            Text(if (isFinished) "Read" else "Mark as Read")
        }

        document.translation?.let { translation ->
            Text("Translation", fontWeight = FontWeight.SemiBold, color = colors.ink)
            SelectionContainer { Text(translation, color = colors.ink) }
        }

        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text("Source", fontWeight = FontWeight.SemiBold, color = colors.ink)
            SelectionContainer {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text(provenance.attribution, fontSize = 14.sp, color = colors.ink)
                    MutedText(provenance.licence)
                }
            }
            if (provenance.textUrl.startsWith("http")) {
                TextButton(onClick = { context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(provenance.textUrl))) }, contentPadding = PaddingValues(0.dp)) {
                    Text(provenance.sourceName, color = colors.accent)
                }
            }
            MutedText(provenance.difficultyNote)
        }

        Row(
            Modifier.fillMaxWidth().clickable(role = Role.Button) { isShowingSource = !isShowingSource }.padding(vertical = 6.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Text("Edition and Processing", color = colors.ink, fontSize = 14.sp, modifier = Modifier.weight(1f))
            Icon(if (isShowingSource) Icons.Outlined.ExpandLess else Icons.Outlined.ExpandMore, contentDescription = null, tint = colors.muted)
        }

        if (isShowingSource) {
            SelectionContainer {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    for ((key, value) in provenance.publication.toSortedMap()) {
                        if (key != "colophon") MutedText("$key: $value", fontSize = 12.sp)
                    }
                    provenance.publication["colophon"]?.let { MutedText(it, fontSize = 12.sp) }
                    for (note in provenance.processingNotes) MutedText(note, fontSize = 12.sp)
                    MutedText(
                        "Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.",
                        fontSize = 12.sp,
                    )
                }
            }
        }
    }
}

// Paragraphs and words

private val notAtLineStart = "、。，．,.・：；？！?!ー〜」』）］｝〕〉》】ゝゞヽヾぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮ…‥".toSet()
private val notAtLineEnd = "「『（［｛〔〈《【".toSet()

/**
 * Japanese line breaking (kinsoku): closing punctuation and brackets never begin a line, and opening
 * brackets never end one, so each is kept with the piece it belongs to. The groups hold the indexes of
 * their pieces.
 */
internal fun unbreakableGroups(pieces: List<ReadingPiece>): List<List<Int>> {
    val groups = mutableListOf<MutableList<Int>>()
    var joinsNext = false
    for ((index, piece) in pieces.withIndex()) {
        val first = piece.text.firstOrNull()
        if (groups.isNotEmpty() && (joinsNext || (first != null && first in notAtLineStart))) {
            groups.last() += index
        } else {
            groups += mutableListOf(index)
        }
        joinsNext = piece.text.lastOrNull()?.let { it in notAtLineEnd } ?: false
    }
    return groups
}

private fun shownReadings(piece: ReadingPiece, mode: FuriganaMode, profile: ReaderProfile): List<Ruby> = when (mode) {
    FuriganaMode.None -> emptyList()
    FuriganaMode.All -> piece.ruby
    FuriganaMode.NewKanji -> piece.ruby.filter { ruby ->
        val end = minOf(piece.text.length, ruby.offset + ruby.length)
        if (ruby.offset >= end) return@filter false
        ReaderProfile.kanjiIn(piece.text.substring(ruby.offset, end)).any { !profile.isStrong(it) }
    }
}

/** One paragraph: its words side by side, wrapping like text, each with the furigana the mode allows. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ReaderParagraph(
    paragraph: ReadingParagraph,
    size: TextUnit,
    mode: FuriganaMode,
    profile: ReaderProfile,
    openPiece: (ReadingPiece) -> Unit,
    modifier: Modifier,
) {
    if (paragraph.isBlank) {
        Spacer(modifier.height((size.value * 0.4f).dp))
        return
    }

    val pieceSize = if (paragraph.isHeading) (size.value * 1.25f).sp else size
    val readings = remember(paragraph, mode, profile) { paragraph.pieces.map { shownReadings(it, mode, profile) } }
    val groups = remember(paragraph) { unbreakableGroups(paragraph.pieces) }

    FlowRow(
        modifier = modifier.padding(top = if (paragraph.isHeading) (size.value * 0.8f).dp else 0.dp),
        verticalArrangement = Arrangement.spacedBy((size.value * 0.25f).dp),
        itemVerticalAlignment = Alignment.Bottom,
    ) {
        for (group in groups) {
            // Pieces that may not be parted at a line end stay on one line together.
            Row(verticalAlignment = Alignment.Bottom) {
                for (index in group) {
                    val piece = paragraph.pieces[index]
                    ReaderPiece(
                        piece = piece,
                        size = pieceSize,
                        readings = readings[index],
                        hasRubyBefore = index > 0 && endsWithRuby(paragraph.pieces[index - 1], readings[index - 1]),
                        hasRubyAfter = index + 1 < paragraph.pieces.size && readings[index + 1].any { it.offset == 0 },
                        open = { openPiece(piece) },
                    )
                }
            }
        }
    }
}

private fun endsWithRuby(piece: ReadingPiece, readings: List<Ruby>): Boolean = readings.any { it.offset + it.length == piece.text.length }

/** A word with its furigana. Words with kanji, or known to the dictionary, open their sheet when tapped. */
@Composable
private fun ReaderPiece(piece: ReadingPiece, size: TextUnit, readings: List<Ruby>, hasRubyBefore: Boolean, hasRubyAfter: Boolean, open: () -> Unit) {
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont
    val density = LocalDensity.current
    val isInteractive = piece.vocabularyId != null || piece.kanji.isNotEmpty()
    val rubySize = (size.value * 0.48f).sp
    val unit = with(density) { size.toDp() }
    val rubyUnit = with(density) { rubySize.toDp() }

    // The word cut where its furigana start and end, each part with its reading above it.
    val parts = remember(piece, readings) {
        val found = mutableListOf<Pair<String, String?>>()
        var position = 0
        for (ruby in readings.sortedBy { it.offset }) {
            if (ruby.offset < position || ruby.offset + ruby.length > piece.text.length) continue
            if (ruby.offset > position) found += piece.text.substring(position, ruby.offset) to null
            found += piece.text.substring(ruby.offset, ruby.offset + ruby.length) to ruby.reading
            position = ruby.offset + ruby.length
        }
        if (position < piece.text.length) found += piece.text.substring(position) to null
        found
    }

    val label = if (readings.isEmpty()) piece.text else "${piece.text}, ${readings.joinToString("") { it.reading }}"

    Row(
        modifier = if (isInteractive) {
            Modifier
                .clickable(role = Role.Button, onClickLabel = "Show the word and its kanji", onClick = open)
                .semantics(mergeDescendants = true) { contentDescription = label }
        } else {
            Modifier
        },
        verticalAlignment = Alignment.Bottom,
    ) {
        parts.forEachIndexed { index, (text, reading) ->
            // Furigana may run a quarter of a character over text beside them that has none of its own.
            val roomBefore = if (if (index == 0) !hasRubyBefore else parts[index - 1].second == null) unit * 0.25f else 0.dp
            val roomAfter = if (if (index == parts.lastIndex) !hasRubyAfter else parts[index + 1].second == null) unit * 0.25f else 0.dp
            val layout = rubyLayout(text, reading, unit, rubyUnit, roomBefore, roomAfter)

            Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = if (layout != null) Modifier.width(layout.first) else Modifier) {
                Text(
                    reading ?: " ",
                    fontFamily = font,
                    fontSize = rubySize,
                    lineHeight = rubySize * 1.15f,
                    color = colors.muted,
                    maxLines = 1,
                    softWrap = false,
                    modifier = Modifier.wrapContentWidth(unbounded = true).then(if (layout != null) Modifier.offset(x = layout.second) else Modifier),
                )
                Text(text, fontFamily = font, fontSize = size, lineHeight = size * 1.2f, color = colors.ink, maxLines = 1, softWrap = false)
            }
        }
    }
}

/**
 * The width a part takes, and how far its furigana move sideways: the part keeps its own width, widened
 * for a long reading only beyond the room the furigana may run over, so that furigana do not open gaps
 * between words nor cover each other. Null leaves the width to the text. Japanese characters are
 * full-width, so widths are counted in characters.
 */
private fun rubyLayout(base: String, reading: String?, unit: Dp, rubyUnit: Dp, roomBefore: Dp, roomAfter: Dp): Pair<Dp, Dp>? {
    if (reading == null) return null
    val baseWidth = unit * base.codePointCount(0, base.length).toFloat()
    val readingWidth = rubyUnit * reading.codePointCount(0, reading.length).toFloat()
    val width = maxOf(baseWidth, readingWidth - roomBefore - roomAfter)
    val overflow = maxOf(0.dp, readingWidth - width)
    if (overflow <= 0.dp || roomBefore + roomAfter <= 0.dp) return width to 0.dp
    // Centred, the furigana would stick out by half the overflow on each side; give each side its share of the room instead.
    val overBefore = overflow * (roomBefore / (roomBefore + roomAfter))
    return width to (overflow / 2 - overBefore)
}

// The word sheet

/**
 * What a tapped word is: its dictionary form, reading, part of speech and meaning, and each of its kanji
 * with its meaning, how well the learner knows it, and Add to My list. Half the screen, pulled up for more.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun WordSheet(state: AppState, reading: ReadingState, piece: ReadingPiece, dismiss: () -> Unit, openCharacter: (String) -> Unit) {
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont
    var word by remember(piece) { mutableStateOf<ReadingVocabulary?>(null) }
    val kanji = remember(piece) { mutableStateMapOf<String, CharacterDetail>() }
    val notTaught = remember(piece) { mutableStateMapOf<String, Boolean>() }
    val scope = rememberCoroutineScope()

    LaunchedEffect(piece) {
        piece.vocabularyId?.let { id -> word = reading.library?.vocabulary(id) }
        for (symbol in piece.kanji) {
            if (reading.library?.isAkaruiKanji(symbol) != true) {
                notTaught[symbol] = true
                continue
            }
            val detail = runCatching { state.engine.send("character", arguments("symbol" to symbol), CharacterDetail.serializer()) }.getOrNull()
            if (detail != null) kanji[symbol] = detail else notTaught[symbol] = true
        }
    }

    suspend fun toggleList(symbol: String) {
        // My list is the existing study list: the same engine command as the character page uses.
        state.attempt("Changing My list") {
            state.engine.send("character.toggle-list", arguments("symbol" to symbol), CharacterDetail.serializer())
        }?.let {
            kanji[symbol] = it
            state.sessionTypesChanged()
        }
    }

    ModalBottomSheet(onDismissRequest = dismiss, sheetState = rememberModalBottomSheetState(), containerColor = colors.surface) {
        Column(
            Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).padding(horizontal = 24.dp).padding(bottom = 32.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp),
        ) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                SelectionContainer(Modifier.weight(1f)) {
                    Row(verticalAlignment = Alignment.Bottom, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        Text(word?.lemma ?: piece.text, fontFamily = font, fontSize = 30.sp, color = colors.ink)
                        val shownReading = word?.reading
                        if (shownReading != null && shownReading != word?.lemma) {
                            Text(shownReading, fontFamily = font, fontSize = 17.sp, color = colors.muted, modifier = Modifier.padding(bottom = 4.dp))
                        }
                    }
                }
                if (state.speech.isAvailable) {
                    IconButton(onClick = { state.speak(piece.text) }) { Icon(Icons.AutoMirrored.Outlined.VolumeUp, contentDescription = "Say ${piece.text}", tint = colors.accent) }
                }
            }

            word?.let { shown ->
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    MutedText(partOfSpeechName(shown.partOfSpeech) + if (shown.lemma != piece.text) " · written here as ${piece.text}" else "")
                    shown.gloss?.let { Text(it, color = colors.ink, fontSize = 16.sp) }
                    if (shown.isAkaruiWord) {
                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                            Icon(Icons.Outlined.School, contentDescription = null, tint = colors.muted, modifier = Modifier.size(16.dp))
                            MutedText("One of AKARUI's study words", fontSize = 13.sp)
                        }
                    }
                }
            }

            for (symbol in piece.kanji) {
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text(symbol, fontFamily = font, fontSize = 32.sp, color = colors.ink, modifier = Modifier.width(44.dp), textAlign = androidx.compose.ui.text.style.TextAlign.Center)
                    Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                        val detail = kanji[symbol]
                        when {
                            detail != null -> {
                                Text(detail.card.meaning, color = colors.ink, maxLines = 2, overflow = TextOverflow.Ellipsis)
                                Text(detail.card.readings.joinToString("、") { it.stem + it.okurigana }, fontFamily = font, fontSize = 13.sp, color = colors.muted, maxLines = 1, overflow = TextOverflow.Ellipsis)
                                MutedText(knowledge(reading.profile, symbol), fontSize = 12.sp)
                            }
                            notTaught[symbol] == true -> MutedText("Not among AKARUI's kanji")
                            else -> CircularProgressIndicator(Modifier.size(16.dp), strokeWidth = 2.dp, color = colors.accent)
                        }
                    }
                    kanji[symbol]?.let { detail ->
                        IconButton(onClick = { scope.launch { toggleList(symbol) } }) {
                            if (detail.isListed) {
                                Icon(Icons.Outlined.CheckCircle, contentDescription = "Remove $symbol from My list", tint = colors.good)
                            } else {
                                Icon(Icons.Outlined.AddCircleOutline, contentDescription = "Add $symbol to My list", tint = colors.accent)
                            }
                        }
                        IconButton(onClick = { openCharacter(symbol) }) {
                            Icon(Icons.AutoMirrored.Outlined.ArrowForward, contentDescription = "Open $symbol", tint = colors.ink)
                        }
                    }
                }
            }

            val studyable = piece.kanji.filter { kanji[it] != null }
            if (studyable.size > 1) {
                FilledTonalButton(
                    onClick = { scope.launch { for (symbol in studyable) if (kanji[symbol]?.isListed == false) toggleList(symbol) } },
                    enabled = !studyable.all { kanji[it]?.isListed == true },
                    colors = ButtonDefaults.filledTonalButtonColors(containerColor = colors.accentSoft, contentColor = colors.accent),
                ) {
                    Icon(Icons.Outlined.AddCircleOutline, contentDescription = null, modifier = Modifier.size(18.dp))
                    Spacer(Modifier.width(8.dp))
                    Text("Add All to My List")
                }
            }
        }
    }
}

private fun knowledge(profile: ReaderProfile, symbol: String): String {
    val strength = profile.strengths[symbol] ?: return "New to you"
    return if (profile.isStrong(symbol)) "Learned" else "Learning · ${(strength * 100).toInt()}%"
}

private fun partOfSpeechName(name: String): String = when (name) {
    "名詞" -> "Noun"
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
    else -> name
}
