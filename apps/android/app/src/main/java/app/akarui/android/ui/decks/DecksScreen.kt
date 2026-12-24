package app.akarui.android.ui.decks

import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfo
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalFocusManager
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.ui.components.ChoiceMenu
import app.akarui.android.ui.components.SearchTitleLine
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.rememberClearsFocusOnScroll
import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.slideOutHorizontally
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.AddCircleOutline
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.MoreVert
import androidx.compose.material.icons.outlined.PlayArrow
import androidx.compose.material.icons.outlined.RemoveCircleOutline
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.DeckDetail
import app.akarui.android.protocol.DeckKanji
import app.akarui.android.protocol.DeckLevel
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.protocol.DeckSummary
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.CharacterPeekCard
import app.akarui.android.ui.components.DeckPeekCard
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.tapOrPeek
import app.akarui.android.ui.components.LearnedCountLine
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PageTopBar
import app.akarui.android.ui.components.readableListPadding
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonPrimitive

/**
 * Decks: the deck library. One level at a time (N5 to Advanced), its decks as rows, the learner's own
 * decks above them; search finds decks by name, topic, related words, meaning or the kanji itself.
 * A deck opens as a page of its own, and Back returns here as it was.
 */
@Composable
fun DecksScreen(state: AppState, navigator: Navigator) {
    var openedDeck by rememberSaveable { mutableStateOf<String?>(null) }
    /** Goes up whenever a deck of the learner's own is made, changed or deleted. */
    var decksVersion by remember { mutableIntStateOf(0) }
    val usesAnimations = Akarui.appearance.usesAnimations

    BackHandler(enabled = openedDeck != null) { openedDeck = null }

    AnimatedContent(
        targetState = openedDeck,
        transitionSpec = {
            if (!usesAnimations) {
                EnterTransition.None togetherWith ExitTransition.None
            } else {
                val direction = if (targetState != null) 1 else -1
                (slideInHorizontally(tween(260)) { width -> direction * width / 4 } + fadeIn(tween(220))) togetherWith
                    (slideOutHorizontally(tween(260)) { width -> -direction * width / 4 } + fadeOut(tween(160)))
            }
        },
        label = "decks",
    ) { deck ->
        if (deck == null) {
            DeckLibraryContent(state, decksVersion, open = { openedDeck = it }, created = { id ->
                decksVersion += 1
                openedDeck = id
            })
        } else {
            DeckPage(
                state = state,
                navigator = navigator,
                id = deck,
                back = { openedDeck = null },
                changed = { decksVersion += 1 },
                deleted = {
                    decksVersion += 1
                    openedDeck = null
                },
            )
        }
    }
}

@Composable
private fun DeckLibraryContent(state: AppState, decksVersion: Int, open: (String) -> Unit, created: (String) -> Unit) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    var library by remember { mutableStateOf<DeckLibrary?>(null) }
    var results by remember { mutableStateOf<DeckLibrary?>(null) }
    var query by rememberSaveable { mutableStateOf("") }
    var isCreating by remember { mutableStateOf(false) }
    val preferences = remember { state.preferences }
    var chosenLevel by rememberSaveable { mutableIntStateOf(preferences.decksLevel) }
    var slideDirection by remember { mutableIntStateOf(1) }
    val trimmedQuery = query.trim()

    LaunchedEffect(progressVersion, sessionTypesVersion, decksVersion) {
        state.attempt("Loading the decks") { state.engine.send("decks", arguments(), DeckLibrary.serializer()) }?.let { library = it }
    }

    // Searches when typing pauses, not on every key.
    LaunchedEffect(trimmedQuery, progressVersion, decksVersion) {
        if (trimmedQuery.isEmpty()) {
            results = null
            return@LaunchedEffect
        }
        delay(200)
        state.attempt("Searching the decks") {
            state.engine.send("decks", arguments("search" to trimmedQuery), DeckLibrary.serializer())
        }?.let { results = it }
    }

    val isCompact = !currentWindowAdaptiveInfo().windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    val focusManager = LocalFocusManager.current
    val clearsFocusOnScroll = rememberClearsFocusOnScroll()

    Column(
        Modifier
            .fillMaxSize()
            // A tap anywhere else on the page closes the search, as on the iPhone.
            .pointerInput(Unit) { detectTapGestures { focusManager.clearFocus() } }
            .nestedScroll(clearsFocusOnScroll),
    ) {
        SearchTitleLine("Decks", query, { query = it }, prompt = "Search decks") {
            IconButton(onClick = { isCreating = true }) {
                Icon(Icons.Outlined.Add, contentDescription = "New deck", tint = Akarui.colors.ink)
            }
        }

        val levels = library?.levels.orEmpty()
        if (levels.isNotEmpty()) {
            val choices = levels.map { Choice(JsonPrimitive(it.level), it.name.removePrefix("JLPT ")) }
            val choose: (String) -> Unit = { value ->
                val order = levels.map { it.level }
                val chosen = value.toIntOrNull() ?: 5
                slideDirection = if (order.indexOf(chosen) >= order.indexOf(chosenLevel)) 1 else -1
                chosenLevel = chosen
                preferences.decksLevel = chosen
            }
            val count: @Composable (Modifier) -> Unit = { modifier ->
                if (trimmedQuery.isEmpty()) {
                    levels.firstOrNull { it.level == chosenLevel }?.let { level -> LearnedCountLine(level.learnedCount, level.totalCount, modifier) }
                }
            }

            if (isCompact) {
                // On a phone the level is a small menu, with the count beside it: one short line.
                Row(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
                    ChoiceMenu(choices, chosenLevel.toString(), "JLPT level", choose, isEnabled = trimmedQuery.isEmpty())
                    count(Modifier.padding(start = 12.dp))
                }
            } else {
                Column(Modifier.fillMaxWidth().padding(vertical = 6.dp), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    if (trimmedQuery.isEmpty()) SegmentedChoice(choices, chosenLevel.toString(), onChoose = choose)
                    count(Modifier)
                }
            }
        }

        val shownLibrary = library
        // The decks fade out under the level above them instead of being cut off.
        Box(Modifier.weight(1f).fadingTopEdge(12.dp)) {
            when {
                trimmedQuery.isNotEmpty() -> SearchResults(state, results?.takeIf { it.search == trimmedQuery }?.results, open)
                shownLibrary == null -> CenteredMessage("Getting ready…")
                else -> {
                    val shownLevels = shownLibrary.levels.orEmpty()
                    val level = shownLevels.firstOrNull { it.level == chosenLevel } ?: shownLevels.firstOrNull()
                    LevelList(state, shownLibrary.custom.orEmpty(), level, slideDirection, open)
                }
            }
        }
    }

    if (isCreating) {
        DeckEditor(
            title = "New deck",
            name = "",
            description = "",
            symbols = "",
            dismiss = { isCreating = false },
        ) { name, description, symbols ->
            val made = state.attempt("Making the deck") {
                state.engine.send("deck.create", arguments("name" to name, "description" to description, "symbols" to symbols), DeckDetail.serializer())
            }
            made?.let { created(it.id) }
            made != null
        }
    }
}

@Composable
private fun LevelList(state: AppState, custom: List<DeckSummary>, level: DeckLevel?, slideDirection: Int, open: (String) -> Unit) {
    val usesAnimations = Akarui.appearance.usesAnimations

    AnimatedContent(
        targetState = level,
        contentKey = { it?.level },
        transitionSpec = {
            if (!usesAnimations) {
                EnterTransition.None togetherWith ExitTransition.None
            } else {
                (slideInHorizontally(tween(240)) { width -> slideDirection * width / 6 } + fadeIn(tween(240))) togetherWith
                    (slideOutHorizontally(tween(240)) { width -> -slideDirection * width / 6 } + fadeOut(tween(160)))
            }
        },
        label = "deck level",
    ) { shownLevel ->
        LazyColumn(
            modifier = Modifier.fillMaxSize(),
            contentPadding = readableListPadding(),
            verticalArrangement = Arrangement.spacedBy(2.dp),
        ) {
            if (custom.isNotEmpty()) {
                item { SectionHeading("My decks") }
                items(custom, key = { "custom-${it.id}" }) { deck -> DeckRow(state, deck, showsLevel = false, open = open) }
                item { Spacer(Modifier.height(16.dp)) }
            }

            if (shownLevel != null) {
                item { SectionHeading(shownLevel.name) }
                items(shownLevel.decks, key = { it.id }) { deck -> DeckRow(state, deck, showsLevel = false, open = open) }
                if (shownLevel.description.isNotEmpty()) {
                    item { MutedText(shownLevel.description, Modifier.padding(horizontal = 4.dp, vertical = 8.dp), fontSize = 13.sp) }
                }
            }
        }
    }
}

@Composable
private fun SearchResults(state: AppState, found: List<DeckSummary>?, open: (String) -> Unit) {
    when {
        found == null -> CenteredMessage("Searching…")
        found.isEmpty() -> CenteredMessage("No decks found. Searched in deck names, topics and related words, and in what each kanji means.")
        else -> LazyColumn(
            modifier = Modifier.fillMaxSize(),
            contentPadding = readableListPadding(),
            verticalArrangement = Arrangement.spacedBy(2.dp),
        ) {
            item { SectionHeading("Decks") }
            items(found, key = { it.id }) { deck -> DeckRow(state, deck, showsLevel = true, open = open) }
        }
    }
}

@Composable
private fun SectionHeading(text: String) {
    Text(
        text,
        modifier = Modifier.padding(start = 4.dp, top = 4.dp, bottom = 8.dp),
        fontSize = 14.sp,
        fontWeight = FontWeight.SemiBold,
        color = Akarui.colors.muted,
    )
}

/** A deck in the library: its first kanji, its name, its size and how much of it is learned. */
@OptIn(ExperimentalFoundationApi::class)
@Composable
private fun DeckRow(state: AppState, deck: DeckSummary, showsLevel: Boolean, open: (String) -> Unit) {
    val colors = Akarui.colors
    val detail = buildList {
        if (showsLevel && deck.levelName.isNotEmpty()) add(deck.levelName)
        add(if (deck.count == 1) "1 kanji" else "${deck.count} kanji")
        when {
            deck.matches.isNotEmpty() -> add(deck.matches)
            deck.description.isNotEmpty() -> add(deck.description)
        }
    }.joinToString(" · ")

    Row(
        modifier = Modifier
            .fillMaxWidth()
            .background(colors.surface, RoundedCornerShape(Radius.control))
            // A tap opens the deck; holding it shows it at a glance until the finger lifts, as on the Mac.
            .tapOrPeek("Open ${deck.name}", onTap = { open(deck.id) }) { DeckPeekCard(state, deck.id, deck.name) }
            .padding(horizontal = 14.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        JapaneseText(deck.preview.take(3), fontSize = 20.sp, modifier = Modifier.width(64.dp))

        Column(Modifier.weight(1f)) {
            Text(deck.name, color = colors.ink, fontSize = 16.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Text(detail, color = colors.muted, fontSize = 13.sp, maxLines = 2, overflow = TextOverflow.Ellipsis)
        }

        if (deck.isInStudy) {
            Icon(Icons.Outlined.CheckCircle, contentDescription = "In your study list", tint = colors.good, modifier = Modifier.size(20.dp))
        }

        if (deck.learnedCount > 0 || deck.learningCount > 0) {
            Text(
                "${deck.learnedCount}/${deck.count}",
                color = colors.muted,
                fontSize = 13.sp,
                modifier = Modifier.semantics { contentDescription = "${deck.learnedCount} of ${deck.count} learned" },
            )
        }
    }

}

@Composable
private fun outlineColor(state: String): Color? = when (state) {
    "learned" -> Akarui.colors.good
    "learning" -> Akarui.colors.accent.copy(alpha = 0.45f)
    else -> null
}

// The deck page

/**
 * One deck: what it is, Start exercise and Add to study, and its kanji in centred rows, each with its
 * meaning and reading, outlined by how well it is known. A kanji opens the same character sheet as
 * everywhere else; a long press on one of the learner's own decks offers to take it out.
 */
@OptIn(ExperimentalMaterial3Api::class, ExperimentalLayoutApi::class)
@Composable
private fun DeckPage(
    state: AppState,
    navigator: Navigator,
    id: String,
    back: () -> Unit,
    changed: () -> Unit,
    deleted: () -> Unit,
) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    var detail by remember(id) { mutableStateOf<DeckDetail?>(null) }
    var isEditing by remember { mutableStateOf(false) }
    var isConfirmingDelete by remember { mutableStateOf(false) }
    var isShowingMenu by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val colors = Akarui.colors

    LaunchedEffect(id, progressVersion) {
        state.attempt("Opening the deck") { state.engine.send("deck", arguments("id" to id), DeckDetail.serializer()) }?.let { detail = it }
    }

    suspend fun save(changes: Map<String, String>, action: String): Boolean {
        val saved = state.attempt(action) {
            state.engine.send("deck.save", arguments("id" to id, *changes.map { it.key to it.value }.toTypedArray()), DeckDetail.serializer())
        }
        saved?.let {
            detail = it
            changed()
        }
        return saved != null
    }

    Column(Modifier.fillMaxSize()) {
        TopAppBar(
            title = { Text(detail?.name ?: "", maxLines = 1, overflow = TextOverflow.Ellipsis) },
            navigationIcon = {
                IconButton(onClick = back) { Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back to the decks") }
            },
            actions = {
                if (detail?.isCustom == true) {
                    Box {
                        IconButton(onClick = { isShowingMenu = true }) { Icon(Icons.Outlined.MoreVert, contentDescription = "Edit or delete this deck") }
                        DropdownMenu(expanded = isShowingMenu, onDismissRequest = { isShowingMenu = false }) {
                            DropdownMenuItem(text = { Text("Edit deck") }, onClick = {
                                isShowingMenu = false
                                isEditing = true
                            })
                            DropdownMenuItem(text = { Text("Delete deck", color = colors.missed) }, onClick = {
                                isShowingMenu = false
                                isConfirmingDelete = true
                            })
                        }
                    }
                }
            },
            colors = TopAppBarDefaults.topAppBarColors(
                containerColor = colors.page,
                titleContentColor = colors.ink,
                navigationIconContentColor = colors.ink,
                actionIconContentColor = colors.ink,
            ),
            windowInsets = androidx.compose.foundation.layout.WindowInsets(0),
        )

        val shown = detail
        if (shown == null) {
            CenteredMessage("Getting ready…")
            return@Column
        }

        Column(
            Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(horizontal = 20.dp, vertical = 8.dp),
            verticalArrangement = Arrangement.spacedBy(18.dp),
        ) {
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                if (shown.description.isNotEmpty()) {
                    Text(shown.description, fontSize = 18.sp, color = colors.ink)
                }
                val newCount = shown.count - shown.learnedCount - shown.learningCount
                MutedText("${if (shown.count == 1) "1 kanji" else "${shown.count} kanji"} · ${shown.learnedCount} learned · ${shown.learningCount} learning · $newCount not started")
            }

            FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(
                    onClick = { navigator.startSession(shown.kanji.map { it.symbol }) },
                    enabled = shown.kanji.isNotEmpty(),
                    colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent),
                ) {
                    Icon(Icons.Outlined.PlayArrow, contentDescription = null, modifier = Modifier.size(18.dp))
                    Spacer(Modifier.width(8.dp))
                    Text("Start exercise")
                }

                FilledTonalButton(
                    onClick = {
                        scope.launch {
                            val add = !shown.isInStudy
                            state.attempt(if (add) "Adding the deck to study" else "Removing the deck from study") {
                                state.engine.send("deck.study", arguments("id" to id, "add" to add), DeckDetail.serializer())
                            }?.let {
                                detail = it
                                // My list is a session type: Learn and Exercises show it.
                                state.sessionTypesChanged()
                            }
                        }
                    },
                    enabled = shown.kanji.isNotEmpty(),
                    colors = ButtonDefaults.filledTonalButtonColors(containerColor = colors.accentSoft, contentColor = colors.accent),
                ) {
                    Icon(if (shown.isInStudy) Icons.Outlined.RemoveCircleOutline else Icons.Outlined.AddCircleOutline, contentDescription = null, modifier = Modifier.size(18.dp))
                    Spacer(Modifier.width(8.dp))
                    Text(if (shown.isInStudy) "Remove from study" else "Add to study")
                }
            }

            if (shown.studyCount > 0 && !shown.isInStudy) {
                MutedText("${shown.studyCount} of ${shown.count} already in My list", fontSize = 13.sp)
            }

            if (shown.kanji.isEmpty()) {
                MutedText("No kanji yet. Add kanji to this deck with Edit deck.")
            } else {
                FlowRow(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(6.dp, Alignment.CenterHorizontally),
                    verticalArrangement = Arrangement.spacedBy(10.dp),
                ) {
                    for (kanji in shown.kanji) {
                        KanjiItem(state, kanji, open = { navigator.openCharacter(kanji.symbol) })
                    }
                }

                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterHorizontally)) {
                    LegendItem(colors.good, "Learned")
                    LegendItem(colors.accent.copy(alpha = 0.45f), "Learning")
                }
            }
        }
    }

    if (isEditing) {
        val shown = detail
        if (shown != null) {
            DeckEditor(
                title = "Edit deck",
                name = shown.name,
                description = shown.description,
                symbols = shown.kanji.joinToString("") { it.symbol },
                dismiss = { isEditing = false },
            ) { name, description, symbols ->
                save(mapOf("name" to name, "description" to description, "symbols" to symbols), "Changing the deck")
            }
        }
    }

    if (isConfirmingDelete) {
        AlertDialog(
            onDismissRequest = { isConfirmingDelete = false },
            title = { Text("Delete “${detail?.name ?: ""}”?") },
            text = { Text("The kanji and your progress with them stay.") },
            confirmButton = {
                TextButton(onClick = {
                    isConfirmingDelete = false
                    scope.launch {
                        val isDeleted = state.attempt("Deleting the deck") {
                            state.engine.send("deck.delete", arguments("id" to id))
                            true
                        }
                        if (isDeleted == true) deleted()
                    }
                }) { Text("Delete", color = colors.missed) }
            },
            dismissButton = { TextButton(onClick = { isConfirmingDelete = false }) { Text("Cancel") } },
        )
    }
}

@Composable
private fun LegendItem(color: Color, label: String) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        Box(Modifier.size(14.dp).border(2.dp, color, RoundedCornerShape(4.dp)))
        MutedText(label, fontSize = 13.sp)
    }
}

/** One kanji, without a box: the character, its meaning and its kun reading (or on reading). Held, it shows its card. */
@Composable
private fun KanjiItem(state: AppState, kanji: DeckKanji, open: () -> Unit) {
    val colors = Akarui.colors
    val outline = outlineColor(kanji.state)
    val reading = kanji.kunReading.ifEmpty { kanji.onReading }
    val shape = RoundedCornerShape(12.dp)
    val stateName = when (kanji.state) {
        "learned" -> "learned"
        "learning" -> "learning"
        else -> "not started"
    }

    Column(
        modifier = Modifier
            .width(84.dp)
            .clip(shape)
            .then(if (outline != null) Modifier.border(1.5.dp, outline, shape) else Modifier)
            .tapOrPeek("Open ${kanji.symbol}", onTap = open) { CharacterPeekCard(state, kanji.symbol) }
            .padding(vertical = 8.dp, horizontal = 4.dp)
            .semantics { contentDescription = "${kanji.symbol}, ${kanji.meaning}, $reading, $stateName" },
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        JapaneseText(kanji.symbol, fontSize = 36.sp)
        Text(kanji.meaning, fontSize = 12.sp, fontWeight = FontWeight.Medium, color = colors.ink, maxLines = 1, overflow = TextOverflow.Ellipsis)
        JapaneseText(reading, fontSize = 11.sp, color = colors.muted)
    }
}

// Making and changing a deck

/**
 * The name, description and kanji of a deck of the learner's own, in a bottom sheet. Kanji are typed
 * or pasted; the engine keeps each known kanji once and drops anything else.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun DeckEditor(
    title: String,
    name: String,
    description: String,
    symbols: String,
    dismiss: () -> Unit,
    save: suspend (String, String, String) -> Boolean,
) {
    var editedName by remember { mutableStateOf(name) }
    var editedDescription by remember { mutableStateOf(description) }
    var editedSymbols by remember { mutableStateOf(symbols) }
    var isSaving by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val colors = Akarui.colors

    ModalBottomSheet(
        onDismissRequest = { if (!isSaving) dismiss() },
        sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true),
        containerColor = colors.page,
    ) {
        Column(
            Modifier.fillMaxWidth().widthIn(max = 560.dp).padding(horizontal = 24.dp).padding(bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp),
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(title, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = colors.ink, modifier = Modifier.weight(1f))
                TextButton(onClick = dismiss, enabled = !isSaving) { Text("Cancel") }
                Button(
                    onClick = {
                        isSaving = true
                        scope.launch {
                            if (save(editedName.trim(), editedDescription.trim(), editedSymbols)) dismiss()
                            isSaving = false
                        }
                    },
                    enabled = editedName.isNotBlank() && !isSaving,
                    colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent),
                ) { Text("Save") }
            }

            OutlinedTextField(editedName, { editedName = it }, Modifier.fillMaxWidth(), label = { Text("Name") }, singleLine = true)
            OutlinedTextField(editedDescription, { editedDescription = it }, Modifier.fillMaxWidth(), label = { Text("Description (optional)") }, singleLine = true)
            OutlinedTextField(
                editedSymbols,
                { editedSymbols = it },
                Modifier.fillMaxWidth(),
                label = { Text("Kanji") },
                placeholder = { Text("Type or paste kanji") },
                minLines = 3,
                maxLines = 8,
                textStyle = androidx.compose.ui.text.TextStyle(fontSize = 20.sp, fontFamily = Akarui.appearance.characterFont),
            )
            MutedText("Only kanji are kept, each once. Progress with them is shared with every other deck.", fontSize = 13.sp)
        }
    }
}
