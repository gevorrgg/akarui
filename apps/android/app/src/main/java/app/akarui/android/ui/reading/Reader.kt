package app.akarui.android.ui.reading

import app.akarui.android.ui.AwaitFirstContent
import android.content.SharedPreferences
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.asPaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBars
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.reading.PassageSelection
import app.akarui.android.reading.ReadingDocument
import app.akarui.android.reading.ReadingPiece
import app.akarui.android.reading.ReadingState
import app.akarui.android.ui.components.CenteredMessage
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

/** The text sizes the reader allows, and how much one press of A− or A+ changes it. */
internal object ReaderTextSize {
    const val SMALLEST = 14f
    const val LARGEST = 36f
    const val DEFAULT = 20f
    const val STEP = 2f
}

/** The widest the text grows on a large screen, so lines stay easy to follow. */
private val ReadableTextWidth = 720.dp

/** How long scrolling must rest before the reading position is saved. */
private const val POSITION_SAVE_PAUSE_MILLIS = 600L

/** The text size and furigana the learner chose, kept between visits in the reading preferences. */
private class ReaderLookPreferences(private val preferences: SharedPreferences) {
    var furiganaMode: FuriganaMode
        get() = FuriganaMode.fromRaw(preferences.getString("furigana", null))
        set(mode) = preferences.edit().putString("furigana", mode.raw).apply()

    var textSize: Float
        get() = preferences.getFloat("textSize", ReaderTextSize.DEFAULT)
        set(size) = preferences.edit().putFloat("textSize", size).apply()
}

/**
 * The reading experience: one text, paragraph by paragraph, with furigana over its words. Tapping a word
 * shows what it is and its kanji, each of which can be added to My list or opened. The reader remembers
 * where the learner was, and Mark as Read records the text as finished.
 */
@Composable
fun Reader(state: AppState, reading: ReadingState, uid: String, back: () -> Unit, openCharacter: (String) -> Unit, openWord: (String) -> Unit, practise: (List<String>) -> Unit, hiraganaOnly: Boolean = false) {
    val context = LocalContext.current
    val lookPreferences = remember { ReaderLookPreferences(readingPreferences(context)) }
    var furiganaMode by remember { mutableStateOf(lookPreferences.furiganaMode) }
    var textSize by remember { mutableFloatStateOf(lookPreferences.textSize) }
    var document by remember(uid, hiraganaOnly) { mutableStateOf<ReadingDocument?>(null) }
    var problem by remember(uid, hiraganaOnly) { mutableStateOf<String?>(null) }
    /** The word whose sheet is open, kept outside the list so that scrolling does not close it. */
    var openedWord by remember(uid, hiraganaOnly) { mutableStateOf<ReadingPiece?>(null) }
    val scope = rememberCoroutineScope()
    val isFinished = reading.entry(uid)?.finishedAt != null

    HidesNavigationWhileShown(state)

    LaunchedEffect(uid, hiraganaOnly) {
        when (val opening = openDocument(reading, uid, hiraganaOnly)) {
            is DocumentOpening.Opened -> document = opening.document
            is DocumentOpening.Failed -> problem = opening.problem
        }
    }

    fun changeTextSize(change: Float) {
        textSize = (textSize + change).coerceIn(ReaderTextSize.SMALLEST, ReaderTextSize.LARGEST)
        lookPreferences.textSize = textSize
    }

    fun chooseFurigana(mode: FuriganaMode) {
        furiganaMode = mode
        lookPreferences.furiganaMode = mode
    }

    fun toggleFinished() {
        scope.launch { reading.setFinished(uid, !isFinished) }
    }

    Column(Modifier.fillMaxSize().background(Akarui.colors.page)) {
        ReaderToolbar(
            title = document?.summary?.title.orEmpty(),
            textSize = textSize,
            furiganaMode = furiganaMode,
            isFinished = isFinished,
            canMarkAsRead = document != null,
            back = back,
            changeTextSize = ::changeTextSize,
            chooseFurigana = ::chooseFurigana,
            toggleFinished = ::toggleFinished,
        )

        val opened = document

        when {
            opened != null -> ReaderText(state, opened, reading, uid, textSize, furiganaMode, isFinished, ::toggleFinished, practise, openedWord?.id, openWord = { openedWord = it })
            problem != null -> CenteredMessage("This text cannot be opened. $problem")
            else -> LoadingIndicator()
        }
    }

    val word = openedWord

    if (document != null && word != null) {
        WordSheet(state, reading, word, dismiss = { openedWord = null }, practise = { words ->
            openedWord = null
            practise(words)
        }, openWord = { id ->
            openedWord = null
            openWord(id)
        }, openCharacter = { symbol ->
            openedWord = null
            openCharacter(symbol)
        })
    }
}

/** The app's navigation bar hides while the reader is open, so the text has the whole screen. */
@Composable
private fun HidesNavigationWhileShown(state: AppState) {
    DisposableEffect(Unit) {
        state.hidesNavigation = true
        onDispose { state.hidesNavigation = false }
    }
}

/** What came of opening a text: the text, or why it could not be opened. */
private sealed interface DocumentOpening {
    data class Opened(val document: ReadingDocument) : DocumentOpening
    data class Failed(val problem: String?) : DocumentOpening
}

/** Opens a text from the reading library and records it as the one the learner is reading. */
private suspend fun openDocument(reading: ReadingState, uid: String, hiraganaOnly: Boolean): DocumentOpening {
    reading.open()
    val library = reading.library ?: return DocumentOpening.Failed(reading.problem)

    return try {
        val document = library.document(uid, hiraganaOnly)
        reading.recordOpening(document.originalSummary)
        DocumentOpening.Opened(document)
    } catch (error: Exception) {
        DocumentOpening.Failed(error.message ?: "This text cannot be opened.")
    }
}

/**
 * The text as one scrolling list: the header, every paragraph, then the footer. It opens where the
 * learner left off, and saves the position whenever scrolling rests.
 */
@OptIn(FlowPreview::class)
@Composable
private fun ReaderText(
    state: AppState,
    document: ReadingDocument,
    reading: ReadingState,
    uid: String,
    textSize: Float,
    furiganaMode: FuriganaMode,
    isFinished: Boolean,
    toggleFinished: () -> Unit,
    practise: (List<String>) -> Unit,
    openedWordId: Int?,
    openWord: (ReadingPiece) -> Unit,
) {
    var selection by remember(uid, document.passages) { mutableStateOf<PassageSelection?>(null) }
    val savedParagraph = remember(uid) { reading.entry(uid)?.paragraph ?: 0 }
    // The header is the first item, so paragraph n is item n + 1.
    val listState = rememberLazyListState(initialFirstVisibleItemIndex = if (savedParagraph > 0) savedParagraph + 1 else 0)
    val lastParagraph = document.paragraphs.size - 1
    val readableWidth = Modifier.widthIn(max = ReadableTextWidth).fillMaxWidth()

    LaunchedEffect(listState, uid) {
        snapshotFlow { listState.firstVisibleItemIndex }
            .distinctUntilChanged()
            .debounce(POSITION_SAVE_PAUSE_MILLIS)
            .collect { itemIndex -> reading.recordPosition(uid, maxOf(0, itemIndex - 1).coerceAtMost(lastParagraph)) }
    }

    val bottomPadding = 16.dp + WindowInsets.navigationBars.asPaddingValues().calculateBottomPadding()

    Column(Modifier.fillMaxSize()) {
        LazyColumn(
            state = listState,
            modifier = Modifier.weight(1f).fillMaxWidth().testTag("Reading body"),
            contentPadding = PaddingValues(start = 20.dp, end = 20.dp, top = 16.dp, bottom = bottomPadding),
            verticalArrangement = Arrangement.spacedBy((textSize * 0.7f).dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            item(key = "header") {
                Column(readableWidth) {
                    ReaderTextHeader(document, reading, textSize, readableWidth)
                    ReadingPractice(state, document.summary, practise)
                }
            }

            items(document.paragraphs, key = { it.id }) { paragraph ->
                ReaderParagraph(
                    paragraph = paragraph,
                    size = textSize.sp,
                    mode = furiganaMode,
                    profile = reading.profile,
                    selection = selection,
                    openedWordId = openedWordId,
                    select = { selection = document.passages.select(it) },
                    openWord = { piece ->
                        val current = selection
                        if (current == null) openWord(piece) else selection = current.through(piece)
                    },
                    modifier = readableWidth,
                )
            }

            item(key = "footer") { ReaderTextFooter(document, isFinished, toggleFinished, readableWidth.padding(top = 24.dp)) }
        }
        selection?.let { selected ->
            ReaderSelectionBar(document.passages, selected, clear = { selection = null })
        }
    }
}

@Composable
private fun LoadingIndicator() {
    AwaitFirstContent()
    Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
        CircularProgressIndicator(color = Akarui.colors.accent)
    }
}
