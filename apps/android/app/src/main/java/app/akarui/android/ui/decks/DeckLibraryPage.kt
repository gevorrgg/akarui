package app.akarui.android.ui.decks

import app.akarui.android.ui.components.FilteredResults
import app.akarui.android.ui.AwaitFirstContent
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.height
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.style.TextAlign
import app.akarui.android.protocol.LibraryProgress
import app.akarui.android.ui.components.MutedText
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.ui.platform.testTag
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import app.akarui.android.ui.components.LibraryPicker
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.LessonPages
import app.akarui.android.ui.components.HeaderSearch
import app.akarui.android.ui.components.PageHeader
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.rememberClearsFocusOnScroll
import app.akarui.android.ui.theme.Akarui
import kotlinx.serialization.json.JsonPrimitive

/** The five libraries share one centred control. The course stage comes from Learn, not the open section. */
@Composable
internal fun DeckLibraryPage(
    state: AppState,
    decksVersion: Int,
    script: String,
    chooseScript: (String) -> Unit,
    cache: LessonPages,
    open: (String) -> Unit,
    created: (String) -> Unit,
) {
    var searches by rememberSaveable { mutableStateOf<Map<String, String>>(emptyMap()) }
    val query = searches[script].orEmpty()
    val focus = LocalFocusManager.current
    val shown = rememberLessonLibrary(state, decksVersion, cache, script, query.trim())
    val library = shown?.library
    val tabs = remember(state) { listOf(Choice(JsonPrimitive(MY_PATH), "My Path")) + state.libraryScripts }
    var newLessonScript by rememberSaveable { mutableStateOf<String?>(null) }
    fun switchShelf(selected: String) {
        if (script == selected) return
        focus.clearFocus()
        chooseScript(selected)
    }

    ClosesSearchOnTapOrScroll {
        PageHeader(
            "Lessons",
            HeaderSearch(query, { searches = searches + (script to it) }, "Search lessons"),
            leading = { available -> library?.overall?.let { CourseProgressButton(it, available) } },
        ) {
            NewLessonButton(script, state.libraryScripts) { newLessonScript = it }
        }

        FilteredResults(selection = script to query, filters = {
            Column(
                Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 6.dp).testTag("Lesson pickers"),
                horizontalAlignment = Alignment.CenterHorizontally,
            ) {
                LibraryPicker(tabs, script, "Script", ::switchShelf, Modifier.testTag("Lesson script"))
                if (library?.script == script) library.progress?.let { ShelfProgress(it) }
            }
        }) {
            Box(Modifier.fillMaxSize().fadingTopEdge(12.dp)) {
                LessonList(state, script, shown) { id ->
                    if (shown?.script == script && shown.searchResults?.search.orEmpty() == query.trim()) open(id)
                }
            }
        }
    }

    newLessonScript?.let { category ->
        // Never borrow labels from the previous library during a quick category change.
        var source by remember(category) { mutableStateOf(cache.lessons[category]) }
        LaunchedEffect(category, cache) {
            if (source == null) {
                source = state.attempt("Opening the lesson editor") { loadLessons(state, category) }
                val loaded = source
                if (loaded == null) newLessonScript = null else cache.lessons[category] = loaded
            }
        }
        source?.let { NewDeckSheet(state, it, dismiss = { newLessonScript = null }, created = created) }
    }
}

/** Only the mixed path needs a type picker. Its four choices are exactly the editable libraries. */
@Composable
private fun NewLessonButton(script: String, categories: List<Choice>, create: (String) -> Unit) {
    var choosing by remember(script) { mutableStateOf(false) }
    Box {
        IconButton(onClick = { if (script == MY_PATH) choosing = true else create(script) }) {
            Icon(Icons.Outlined.Add, contentDescription = "New lesson", tint = Akarui.colors.ink)
        }
        DropdownMenu(expanded = choosing, onDismissRequest = { choosing = false }) {
            for (category in categories) {
                DropdownMenuItem(
                    text = { Text(category.label) },
                    modifier = Modifier.testTag("New lesson: ${category.valueText}"),
                    onClick = {
                        choosing = false
                        create(category.valueText)
                    },
                )
            }
        }
    }
}

/**
 * A full-page column where a tap outside the search field, or scrolling the list, closes the search
 * and its keyboard, as on the iPhone.
 */
@Composable
private fun ClosesSearchOnTapOrScroll(content: @Composable ColumnScope.() -> Unit) {
    val focusManager = LocalFocusManager.current
    val clearsFocusOnScroll = rememberClearsFocusOnScroll()

    Column(
        Modifier
            .fillMaxSize()
            .pointerInput(Unit) { detectTapGestures { focusManager.clearFocus() } }
            .nestedScroll(clearsFocusOnScroll),
        content = content,
    )
}

/** A tap or keyboard activation explains the denominator without adding a permanent second label. */
@Composable
private fun ShelfProgress(progress: LibraryProgress) {
    var expanded by remember(progress) { mutableStateOf(false) }
    val explain = if (progress.explanation.isBlank()) Modifier else Modifier
        .semantics { stateDescription = progress.explanation }
        .clickable(onClickLabel = "Explain progress") { expanded = !expanded }
    Column(
        Modifier.testTag("Lesson progress").then(explain).padding(vertical = 6.dp, horizontal = 12.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(5.dp),
    ) {
        MutedText(progress.label, fontSize = 13.sp, textAlign = TextAlign.Center)
        Box(Modifier.widthIn(max = 190.dp).fillMaxWidth().height(2.5.dp).testTag("Lesson progress bar")) {
            LinearProgressIndicator(
                progress = { progress.fraction.toFloat().coerceIn(0f, 1f) },
                modifier = Modifier.fillMaxSize(),
                gapSize = 0.dp, strokeCap = StrokeCap.Round,
                color = Akarui.colors.accent, trackColor = Akarui.colors.ghost, drawStopIndicator = {},
            )
        }
        if (expanded) MutedText(progress.explanation, textAlign = TextAlign.Center)
    }
}

/** Only the list waits for its first result. Previously visited shelves show the cached rows immediately. */
@Composable
internal fun LoadingLessons() {
    AwaitFirstContent()
    Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) { CircularProgressIndicator(color = Akarui.colors.accent) }
}

/** The editor for a new deck of the learner's own; once the engine has made it, the deck opens. */
@Composable
private fun NewDeckSheet(state: AppState, library: DeckLibrary, dismiss: () -> Unit, created: (String) -> Unit) {
    DeckEditor(state, title = "New lesson", fields = DeckFields(library.script), labels = library.editor, dismiss = dismiss) { fields ->
        val made = state.attempt("Making the lesson") {
            state.engine.send("deck.create", arguments(*fields.engineArguments()), DeckDetail.serializer())
        }

        if (made != null) {
            dismiss()
            created(made.id)
        }

        made != null
    }
}
