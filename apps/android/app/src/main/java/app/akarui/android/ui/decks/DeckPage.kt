package app.akarui.android.ui.decks

import app.akarui.android.ui.AwaitFirstContent
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.outlined.AddCircleOutline
import androidx.compose.material.icons.outlined.MoreVert
import androidx.compose.material.icons.outlined.PlayArrow
import androidx.compose.material.icons.outlined.RemoveCircleOutline
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.CollectionEntry
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.cards.WordListing
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.WordRow
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/**
 * One deck: what it is, Start exercise and Add to study, and its kanji in centred rows, each with its
 * meaning and reading, outlined by how well it is known. A kanji opens the same character sheet as
 * everywhere else. A deck of the learner's own can be edited or deleted from the menu.
 */
@Composable
internal fun DeckPage(state: AppState, navigator: Navigator, deckId: String, back: () -> Unit, changed: () -> Unit, deleted: () -> Unit) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    var deck by remember(deckId) { mutableStateOf<DeckDetail?>(null) }
    var isEditing by rememberSaveable(deckId) { mutableStateOf(false) }
    var isConfirmingDelete by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    val libraryVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    LaunchedEffect(deckId, progressVersion, libraryVersion, state.marks.version) {
        state.attempt("Opening the lesson") { state.engine.send("deck", arguments("id" to deckId), DeckDetail.serializer()) }?.let { deck = it }
    }

    suspend fun saveFields(fields: DeckFields): Boolean {
        val saved = state.attempt("Changing the lesson") {
            state.engine.send("deck.save", arguments("id" to deckId, *fields.engineArguments()), DeckDetail.serializer())
        } ?: return false

        deck = saved
        changed()
        return true
    }

    fun toggleStudy(shown: DeckDetail) {
        scope.launch {
            toggleDeckInStudy(state, shown)?.let { deck = it }
        }
    }

    Column(Modifier.fillMaxSize()) {
        DeckTopBar(
            title = deck?.name.orEmpty(),
            isOwnDeck = deck?.isCustom == true,
            back = back,
            edit = { isEditing = true },
            delete = { isConfirmingDelete = true },
        )

        val shown = deck

        if (shown == null) {
            AwaitFirstContent()
            CenteredMessage("Getting ready…")
        } else {
            DeckContent(state, navigator, shown, toggleStudy = { toggleStudy(shown) })
        }
    }

    val shown = deck

    if (isEditing && shown != null) {
        DeckEditor(state, title = "Edit lesson", fields = DeckFields.from(shown), labels = shown.editor, dismiss = { isEditing = false }, save = ::saveFields)
    }

    if (isConfirmingDelete && shown != null) {
        DeleteDeckDialog(
            deck = shown,
            delete = {
                isConfirmingDelete = false
                scope.launch {
                    if (deleteDeck(state, deckId)) {
                        deleted()
                    }
                }
            },
            cancel = { isConfirmingDelete = false },
        )
    }
}

/** The deck's name with a back arrow, and for the learner's own deck a menu to edit or delete it. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun DeckTopBar(title: String, isOwnDeck: Boolean, back: () -> Unit, edit: () -> Unit, delete: () -> Unit) {
    val colors = Akarui.colors

    TopAppBar(
        title = { Text(title, maxLines = 1, overflow = TextOverflow.Ellipsis) },
        navigationIcon = {
            IconButton(onClick = back) { Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back to the lessons") }
        },
        actions = {
            if (isOwnDeck) {
                EditOrDeleteMenu(edit, delete)
            }
        },
        colors = TopAppBarDefaults.topAppBarColors(
            containerColor = colors.page,
            titleContentColor = colors.ink,
            navigationIconContentColor = colors.ink,
            actionIconContentColor = colors.ink,
        ),
        // The page already sits below the status bar.
        windowInsets = WindowInsets(0),
    )
}

/** The three-dot button with Edit deck and Delete deck. */
@Composable
private fun EditOrDeleteMenu(edit: () -> Unit, delete: () -> Unit) {
    var isOpen by remember { mutableStateOf(false) }

    Box {
        IconButton(onClick = { isOpen = true }) { Icon(Icons.Outlined.MoreVert, contentDescription = "Edit or delete this lesson") }

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            DropdownMenuItem(text = { Text("Edit lesson") }, onClick = {
                isOpen = false
                edit()
            })
            DropdownMenuItem(text = { Text("Delete lesson", color = Akarui.colors.missed) }, onClick = {
                isOpen = false
                delete()
            })
        }
    }
}

/** Render large personal word lessons lazily. Words have dictionary identities, not a list of signs. */
@Composable
private fun DeckContent(state: AppState, navigator: Navigator, deck: DeckDetail, toggleStudy: () -> Unit) {
    if (deck.script == "words") {
        Box(Modifier.fillMaxSize(), contentAlignment = Alignment.TopCenter) {
            LazyColumn(
                Modifier.widthIn(max = 760.dp).fillMaxSize(),
                contentPadding = PaddingValues(horizontal = 20.dp, vertical = 8.dp),
            ) {
                item { LessonOverview(deck, navigator, toggleStudy) }
                if (deck.words.isEmpty()) item { MutedText("Add words to this lesson with Edit lesson.") }
                items(deck.words, key = { it.mark?.id ?: it.text }) { word ->
                    val mark = word.mark
                    if (mark == null) WordRow(word, if (state.speech.isAvailable) state::speak else null)
                    else {
                        val entry = CollectionEntry(word.text, word.reading, word.meaning, mark, strength = word.strength ?: 0.0)
                        WordListing(state, entry, navigator::openWord)
                    }
                }
            }
        }
        return
    }
    Column(
        Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(horizontal = 20.dp, vertical = 8.dp),
        verticalArrangement = Arrangement.spacedBy(18.dp),
    ) {
        LessonOverview(deck, navigator, toggleStudy)

        if (deck.script == "kanji" && deck.studyCount > 0 && !deck.isInStudy) {
            MutedText("${deck.studyCount} of ${deck.count} already in My list", fontSize = 13.sp)
        }

        if (deck.kanji.isEmpty()) {
            val scriptName = deck.editor.label.lowercase()
            MutedText("No $scriptName yet. Add $scriptName to this lesson with Edit lesson.")
        } else {
            DeckKanjiGrid(state, deck, open = { symbol -> navigator.openCharacter(symbol) })
            KnowledgeLegend(deck.starsExplanation, showsOutlines = deck.hasStarted)
            LessonWords(state, deck.words)
        }
    }
}

@Composable
private fun LessonOverview(deck: DeckDetail, navigator: Navigator, toggleStudy: () -> Unit) {
    fun practise(difficultOnly: Boolean) {
        if (deck.script == "words") {
            navigator.startSession(focus = SessionFocus(wordDeckId = deck.id, difficultOnly = difficultOnly))
        } else {
            navigator.startSession(if (difficultOnly) deck.difficultSymbols else deck.kanji.map { it.symbol })
        }
    }
    Column(verticalArrangement = Arrangement.spacedBy(18.dp)) {
        DeckDescription(deck)
        DeckActions(deck, start = { practise(false) }, toggleStudy = toggleStudy)
        if (deck.difficultSymbols.isNotEmpty()) {
            TextButton(onClick = { practise(true) }) {
                Text("Practise difficult cards (${deck.difficultSymbols.size})")
            }
        }
    }
}

/** What the deck is about and how many entries the learner has seen. */
@Composable
private fun DeckDescription(deck: DeckDetail) {
    val summary = buildList {
        add(deck.countText ?: kanjiCount(deck.count))
        add(lessonState(deck.state, deck.dueCount, deck.isMarkedKnown))
        // Untouched and completed lessons already have an unambiguous count and state.
        if (deck.hasStarted && deck.learnedCount < deck.count) {
            val notStarted = deck.count - deck.learnedCount - deck.learningCount
            if (deck.learnedCount > 0) add("${deck.learnedCount} learned")
            if (deck.learningCount > 0) add("${deck.learningCount} learning")
            if (notStarted > 0) add("$notStarted not started")
        }
    }.joinToString(" · ")

    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        if (deck.description.isNotEmpty()) {
            Text(deck.description, fontSize = 18.sp, color = Akarui.colors.ink)
        }

        MutedText(summary)
        LessonProgress(deck.learnedCount, deck.count)
    }
}

/** Start only this lesson. Kanji lessons can also be added to or removed from My list. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun DeckActions(deck: DeckDetail, start: () -> Unit, toggleStudy: () -> Unit) {
    val colors = Akarui.colors
    val hasCards = deck.count > 0

    FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Button(
            onClick = start,
            enabled = hasCards,
            colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent),
        ) {
            Icon(Icons.Outlined.PlayArrow, contentDescription = null, modifier = Modifier.size(18.dp))
            Spacer(Modifier.width(8.dp))
            Text(deck.actionLabel)
        }

        if (deck.script == "kanji") {
            FilledTonalButton(
                onClick = toggleStudy,
                enabled = hasCards,
                colors = ButtonDefaults.filledTonalButtonColors(containerColor = colors.accentSoft, contentColor = colors.accent),
            ) {
                Icon(if (deck.isInStudy) Icons.Outlined.RemoveCircleOutline else Icons.Outlined.AddCircleOutline, contentDescription = null, modifier = Modifier.size(18.dp))
                Spacer(Modifier.width(8.dp))
                Text(if (deck.isInStudy) "Remove from study" else "Add to study")
            }
        }
    }
}

/** Common words that use the kanji of the lesson, as on the sheet of a character. */
@Composable
private fun LessonWords(state: AppState, words: List<WordPresentation>) {
    if (words.isEmpty()) {
        return
    }

    val speak: ((String) -> Unit)? = if (state.speech.isAvailable) state::speak else null

    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Heading("Words")
        words.forEach { WordRow(it, speak) }
    }
}

/**
 * What the stars under the kanji mean and, once some kanji have one, what their outlines mean.
 * Before any kanji of the lesson is studied there are no outlines, so explaining them would only puzzle.
 */
@Composable
private fun KnowledgeLegend(starsExplanation: String, showsOutlines: Boolean) {
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(8.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        StarsLegendItem(starsExplanation)
        if (showsOutlines) {
            Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                LegendItem(Akarui.colors.good, "Learned")
                LegendItem(learningOutlineColor(), "Learning")
            }
        }
    }
}

@Composable
private fun StarsLegendItem(explanation: String) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        Text("★", color = Akarui.colors.accent, fontSize = 13.sp)
        MutedText(explanation, fontSize = 13.sp, textAlign = TextAlign.Center)
    }
}

@Composable
private fun LegendItem(color: Color, label: String) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        Box(Modifier.size(14.dp).border(2.dp, color, RoundedCornerShape(4.dp)))
        MutedText(label, fontSize = 13.sp)
    }
}

/** Asks before deleting a deck of the learner's own. */
@Composable
private fun DeleteDeckDialog(deck: DeckDetail, delete: () -> Unit, cancel: () -> Unit) {
    AlertDialog(
        onDismissRequest = cancel,
        title = { Text("Delete “${deck.name}”?") },
        text = { Text("The ${deck.editor.label.lowercase()} and your progress with them stay.") },
        confirmButton = { TextButton(onClick = delete) { Text("Delete", color = Akarui.colors.missed) } },
        dismissButton = { TextButton(onClick = cancel) { Text("Cancel") } },
    )
}

// Engine requests about a deck

/**
 * Adds the deck's kanji to My list, or takes them out. My list is a session type, so Learn and
 * Exercises are told to reload. Returns the deck as it now is, or null when the engine refused.
 */
private suspend fun toggleDeckInStudy(state: AppState, deck: DeckDetail): DeckDetail? {
    val adds = !deck.isInStudy
    val action = if (adds) "Adding the lesson to study" else "Removing the lesson from study"

    val updated = state.attempt(action) {
        state.engine.send("deck.study", arguments("id" to deck.id, "add" to adds), DeckDetail.serializer())
    } ?: return null

    state.sessionTypesChanged()
    return updated
}

/** Deletes a deck of the learner's own; returns whether it is gone. */
private suspend fun deleteDeck(state: AppState, deckId: String): Boolean {
    val isDeleted = state.attempt("Deleting the lesson") {
        state.engine.send("deck.delete", arguments("id" to deckId))
        true
    }

    return isDeleted == true
}
