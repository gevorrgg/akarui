package app.akarui.android.ui.reading

import android.content.SharedPreferences
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.Stable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.reading.QuickReading
import app.akarui.android.reading.ReadingFilter
import app.akarui.android.reading.ReadingLevel
import app.akarui.android.reading.ReadingLibrary
import app.akarui.android.reading.ReadingScript
import app.akarui.android.reading.ReadingState
import app.akarui.android.reading.ReadingTextSummary
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PageTopBar
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.readableListPadding
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.filter

/** How many texts one page of the library holds. */
private const val TEXTS_PER_PAGE = 60

/** The next page loads when the list comes this many rows from its end. */
private const val ROWS_LEFT_BEFORE_NEXT_PAGE = 6

/** How long typing must pause before the library is searched. */
private const val SEARCH_PAUSE_MILLIS = 300L

/** The library's level, category and script filters, kept between visits. "No level" is -1. */
private class LibraryFilterPreferences(private val preferences: SharedPreferences) {
    var level: Int
        get() = preferences.getInt("level", -1)
        set(value) = preferences.edit().putInt("level", value).apply()

    var category: String
        get() = preferences.getString("category", "") ?: ""
        set(value) = preferences.edit().putString("category", value).apply()

    var script: String
        get() = preferences.getString("script", "any") ?: "any"
        set(value) = preferences.edit().putString("script", value).apply()
}

/**
 * The library's texts as far as they are loaded, a page at a time, with how much of each the learner
 * can read. Pages come from the reading library on the device, not from the engine.
 */
@Stable
private class LibraryTextPages(private val state: AppState, private val reading: ReadingState) {
    var texts by mutableStateOf<List<ReadingTextSummary>>(emptyList())
        private set
    /** How many texts match the filter, loaded or not. */
    var total by mutableIntStateOf(0)
        private set
    var isLoading by mutableStateOf(false)
        private set
    var hasLoaded by mutableStateOf(false)
        private set
    /** For each text id, the share of its kanji the learner knows; texts not measured yet are missing. */
    val knownKanjiShares = mutableStateMapOf<Int, Double>()

    val hasMore: Boolean
        get() = texts.size < total

    /** Starts again from the first page, as after a change of filter. */
    suspend fun loadFirstPage(library: ReadingLibrary, filter: ReadingFilter) {
        isLoading = true
        val page = state.attempt("Loading the reading library") { library.page(filter, 0, TEXTS_PER_PAGE) }
        texts = page?.texts ?: emptyList()
        total = page?.total ?: 0
        knownKanjiShares.clear()
        isLoading = false
        hasLoaded = true
    }

    /** Adds the next page, leaving out texts already in the list. */
    suspend fun loadNextPage(library: ReadingLibrary, filter: ReadingFilter) {
        if (isLoading || !hasMore) {
            return
        }

        isLoading = true
        val page = state.attempt("Loading more texts") { library.page(filter, texts.size, TEXTS_PER_PAGE) }
        val loadedIds = texts.map { it.id }.toSet()
        val added = page?.texts.orEmpty().filter { it.id !in loadedIds }
        texts = texts + added
        isLoading = false
        measureKnownKanji(added)
    }

    /** Measures every loaded text again, as after the learner's knowledge changed. */
    suspend fun measureAllAgain() {
        knownKanjiShares.clear()
        measureKnownKanji(texts)
    }

    suspend fun measureKnownKanji(shown: List<ReadingTextSummary>) {
        val library = reading.library ?: return

        if (shown.isEmpty()) {
            return
        }

        val profile = reading.profile

        for ((id, textProfile) in library.profiles(shown.map { it.id }, withVocabulary = false)) {
            knownKanjiShares[id] = QuickReading.kanjiShare(textProfile, profile).first
        }
    }
}

/**
 * The Reading page below the reader: the title with a search button, Quick Reading and Continue Reading
 * (hidden while searching), then the library with its filters, loading more texts as it scrolls.
 */
@Composable
internal fun ReadingLibraryPage(state: AppState, reading: ReadingState, open: (String) -> Unit) {
    val context = LocalContext.current
    val filterPreferences = remember { LibraryFilterPreferences(readingPreferences(context)) }
    var isSearchFieldShown by rememberSaveable { mutableStateOf(false) }
    var typedSearch by rememberSaveable { mutableStateOf("") }
    var search by rememberSaveable { mutableStateOf("") }
    var level by rememberSaveable { mutableStateOf(filterPreferences.level) }
    var category by rememberSaveable { mutableStateOf(filterPreferences.category) }
    var script by rememberSaveable { mutableStateOf(filterPreferences.script) }
    val pages = remember { LibraryTextPages(state, reading) }
    val listState = rememberLazyListState()
    val library = reading.library

    val filter = ReadingFilter(
        search = search,
        level = ReadingLevel.fromRaw(level),
        category = category.ifEmpty { null },
        script = ReadingScript.fromRaw(script),
    )

    LaunchedEffect(typedSearch) {
        delay(SEARCH_PAUSE_MILLIS)
        search = typedSearch.trim()
    }

    LaunchedEffect(filter, library) {
        val opened = library ?: return@LaunchedEffect
        pages.loadFirstPage(opened, filter)
        listState.scrollToItem(0)
        pages.measureKnownKanji(pages.texts)
    }

    // What the learner knows changed: only the rows' known shares change with it.
    LaunchedEffect(reading.profile) { pages.measureAllAgain() }

    LoadsMoreNearTheEnd(listState, pages) { reading.library?.let { pages.loadNextPage(it, filter) } }

    val filters = LibraryFilters(
        level = level,
        category = category,
        script = script,
        chooseLevel = { chosen ->
            level = chosen
            filterPreferences.level = chosen
        },
        chooseCategory = { chosen ->
            category = chosen
            filterPreferences.category = chosen
        },
        chooseScript = { chosen ->
            script = chosen
            filterPreferences.script = chosen
        },
    )

    Column(Modifier.fillMaxSize()) {
        PageTopBar(title = "Reading") {
            SearchToggleButton(isSearchFieldShown) {
                isSearchFieldShown = !isSearchFieldShown

                if (!isSearchFieldShown) {
                    typedSearch = ""
                }
            }
        }

        AnimatedVisibility(isSearchFieldShown) {
            LibrarySearchField(typedSearch, change = { typedSearch = it })
        }

        when {
            reading.problem != null -> CenteredMessage("The reading library is missing. ${reading.problem}")
            library == null -> PreparingLibraryMessage()
            else -> LibraryList(state, reading, listState, pages, search, filters, open)
        }
    }
}

/** Calls [loadMore] whenever the list's last visible row comes near the end of what is loaded. */
@Composable
private fun LoadsMoreNearTheEnd(listState: LazyListState, pages: LibraryTextPages, loadMore: suspend () -> Unit) {
    LaunchedEffect(listState, pages.texts, pages.total) {
        snapshotFlow { listState.layoutInfo.visibleItemsInfo.lastOrNull()?.index ?: 0 }
            .distinctUntilChanged()
            .filter { lastVisible -> lastVisible >= listState.layoutInfo.totalItemsCount - ROWS_LEFT_BEFORE_NEXT_PAGE }
            .collect { loadMore() }
    }
}

/** The whole page as one list: Quick Reading and Continue Reading, the library header, the texts. */
@Composable
private fun LibraryList(
    state: AppState,
    reading: ReadingState,
    listState: LazyListState,
    pages: LibraryTextPages,
    search: String,
    filters: LibraryFilters,
    open: (String) -> Unit,
) {
    val isSearching = search.isNotEmpty()

    LazyColumn(
        state = listState,
        // The texts fade out under the bar instead of being cut off at it.
        modifier = Modifier.fillMaxSize().fadingTopEdge(12.dp),
        contentPadding = readableListPadding(top = 12.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        if (!isSearching) {
            item(key = "quick") { QuickReadingPanel(state, reading, open, Modifier.padding(bottom = 20.dp)) }
            item(key = "continue") { ContinueReadingSection(reading, open) }
        }

        item(key = "header") { LibraryHeader(reading, isSearching, pages.total, filters) }

        if (pages.texts.isEmpty() && !pages.isLoading && pages.hasLoaded) {
            item(key = "empty") { NoTextsMessage(isSearching) }
        }

        items(pages.texts, key = { it.id }) { text ->
            ReadingTextRow(text, pages.knownKanjiShares[text.id], reading.entry(text.uid), reading.categoryName(text.primaryCategory)) { open(text.uid) }
        }

        if (pages.isLoading) {
            item(key = "loading") { MoreTextsLoadingIndicator() }
        }
    }
}

@Composable
private fun SearchToggleButton(isSearchFieldShown: Boolean, toggle: () -> Unit) {
    IconButton(onClick = toggle) {
        Icon(
            if (isSearchFieldShown) Icons.Outlined.Close else Icons.Outlined.Search,
            contentDescription = if (isSearchFieldShown) "Close the search" else "Search texts",
        )
    }
}

@Composable
private fun LibrarySearchField(text: String, change: (String) -> Unit) {
    OutlinedTextField(
        value = text,
        onValueChange = change,
        modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp).padding(bottom = 8.dp),
        placeholder = { Text("Titles, authors, words, kanji") },
        leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
        singleLine = true,
        shape = RoundedCornerShape(Radius.control),
    )
}

/** Shown while the reading library is being unpacked on the device. */
@Composable
private fun PreparingLibraryMessage() {
    Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(12.dp)) {
            CircularProgressIndicator(color = Akarui.colors.accent)
            MutedText("Preparing the reading library…")
        }
    }
}

@Composable
private fun NoTextsMessage(isSearching: Boolean) {
    val message = if (isSearching) {
        "No texts found. Searched in titles and authors, and in the words and kanji of every text."
    } else {
        "No texts here. Try another level or category."
    }

    MutedText(message, Modifier.padding(vertical = 32.dp).fillMaxWidth(), textAlign = TextAlign.Center)
}

@Composable
private fun MoreTextsLoadingIndicator() {
    Box(Modifier.fillMaxWidth().padding(16.dp), contentAlignment = Alignment.Center) {
        CircularProgressIndicator(Modifier.size(24.dp), color = Akarui.colors.accent, strokeWidth = 2.dp)
    }
}
