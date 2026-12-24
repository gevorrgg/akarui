package app.akarui.android.ui.reading

import android.content.Context
import android.text.format.DateUtils
import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.slideOutHorizontally
import androidx.compose.animation.togetherWith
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
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ManageSearch
import androidx.compose.material.icons.outlined.ArrowDropDown
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.Refresh
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material.icons.outlined.WarningAmber
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.derivedStateOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.reading.QuickReading
import app.akarui.android.reading.QuickReadingChoice
import app.akarui.android.reading.QuickReadingLength
import app.akarui.android.reading.QuickReadingSettings
import app.akarui.android.reading.ReadingFilter
import app.akarui.android.reading.ReadingHistory
import app.akarui.android.reading.ReadingLevel
import app.akarui.android.reading.ReadingScript
import app.akarui.android.reading.ReadingState
import app.akarui.android.reading.ReadingTextSummary
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.MenuChip
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.fadingTopEdge
import app.akarui.android.ui.components.PageTopBar
import app.akarui.android.ui.components.readableListPadding
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.filter
import kotlinx.coroutines.launch
import kotlin.math.roundToInt

/**
 * Reading. Quick Reading at the top: Find a Text chooses the best text of the library for the learner
 * now, with topic, difficulty, length and script as optional settings. Below it, what was read lately,
 * and the whole library with its filters; the search finds texts by title, author, word or kanji. A
 * text opens in the reader, and Back returns here as it was.
 */
@Composable
fun ReadingScreen(state: AppState, navigator: Navigator) {
    val reading = state.reading
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    var openedText by rememberSaveable { mutableStateOf(reading.pendingText.also { reading.pendingText = null }) }
    val usesAnimations = Akarui.appearance.usesAnimations

    LaunchedEffect(Unit) { reading.open() }
    LaunchedEffect(progressVersion) { reading.reloadProfile(state.engine) }

    BackHandler(enabled = openedText != null) { openedText = null }

    AnimatedContent(
        targetState = openedText,
        transitionSpec = {
            if (!usesAnimations) {
                EnterTransition.None togetherWith ExitTransition.None
            } else {
                val direction = if (targetState != null) 1 else -1
                (slideInHorizontally(tween(260)) { width -> direction * width / 4 } + fadeIn(tween(220))) togetherWith
                    (slideOutHorizontally(tween(260)) { width -> -direction * width / 4 } + fadeOut(tween(160)))
            }
        },
        label = "reading",
    ) { uid ->
        if (uid == null) {
            ReadingLibraryContent(state, reading, open = { openedText = it })
        } else {
            Reader(state, reading, uid, back = { openedText = null }, openCharacter = navigator::openCharacter)
        }
    }
}

/** The reading choices kept on the device, as the Mac keeps them in its defaults. */
internal fun readingPreferences(context: Context) = context.getSharedPreferences("reading", Context.MODE_PRIVATE)

@Composable
private fun ReadingLibraryContent(state: AppState, reading: ReadingState, open: (String) -> Unit) {
    val preferences = readingPreferences(LocalContext.current)
    var isSearching by rememberSaveable { mutableStateOf(false) }
    var typedSearch by rememberSaveable { mutableStateOf("") }
    var search by rememberSaveable { mutableStateOf("") }
    var level by rememberSaveable { mutableStateOf(preferences.getInt("level", -1)) }
    var category by rememberSaveable { mutableStateOf(preferences.getString("category", "") ?: "") }
    var script by rememberSaveable { mutableStateOf(preferences.getString("script", "any") ?: "any") }
    var texts by remember { mutableStateOf<List<ReadingTextSummary>>(emptyList()) }
    var total by remember { mutableStateOf(0) }
    var isLoading by remember { mutableStateOf(false) }
    var hasLoaded by remember { mutableStateOf(false) }
    val knownShares = remember { mutableStateMapOf<Int, Double>() }
    val listState = rememberLazyListState()
    val library = reading.library
    val pageSize = 60

    val filter = ReadingFilter(
        search = search,
        level = ReadingLevel.fromRaw(level),
        category = category.ifEmpty { null },
        script = ReadingScript.fromRaw(script),
    )

    suspend fun measure(shown: List<ReadingTextSummary>) {
        val opened = reading.library ?: return
        if (shown.isEmpty()) return
        val profile = reading.profile
        for ((id, textProfile) in opened.profiles(shown.map { it.id }, withVocabulary = false)) {
            knownShares[id] = QuickReading.kanjiShare(textProfile, profile).first
        }
    }

    // Searches when typing pauses, not on every key.
    LaunchedEffect(typedSearch) {
        delay(300)
        search = typedSearch.trim()
    }

    LaunchedEffect(filter, library) {
        val opened = library ?: return@LaunchedEffect
        isLoading = true
        val page = state.attempt("Loading the reading library") { opened.page(filter, 0, pageSize) }
        texts = page?.texts ?: emptyList()
        total = page?.total ?: 0
        knownShares.clear()
        isLoading = false
        hasLoaded = true
        listState.scrollToItem(0)
        measure(texts)
    }

    // What the learner knows changed: only the rows' known shares change with it.
    LaunchedEffect(reading.profile) {
        knownShares.clear()
        measure(texts)
    }

    // More texts as the list nears its end.
    LaunchedEffect(listState, texts, total) {
        snapshotFlow { listState.layoutInfo.visibleItemsInfo.lastOrNull()?.index ?: 0 }
            .distinctUntilChanged()
            .filter { last -> last >= listState.layoutInfo.totalItemsCount - 6 }
            .collect {
                val opened = reading.library ?: return@collect
                if (isLoading || texts.size >= total) return@collect
                isLoading = true
                val page = state.attempt("Loading more texts") { opened.page(filter, texts.size, pageSize) }
                val known = texts.map { it.id }.toSet()
                val added = page?.texts.orEmpty().filter { it.id !in known }
                texts = texts + added
                isLoading = false
                measure(added)
            }
    }

    Column(Modifier.fillMaxSize()) {
        PageTopBar(title = "Reading") {
            IconButton(onClick = {
                isSearching = !isSearching
                if (!isSearching) typedSearch = ""
            }) {
                Icon(if (isSearching) Icons.Outlined.Close else Icons.Outlined.Search, contentDescription = if (isSearching) "Close the search" else "Search texts")
            }
        }

        AnimatedVisibility(isSearching) {
            OutlinedTextField(
                value = typedSearch,
                onValueChange = { typedSearch = it },
                modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp).padding(bottom = 8.dp),
                placeholder = { Text("Titles, authors, words, kanji") },
                leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
                singleLine = true,
                shape = RoundedCornerShape(Radius.control),
            )
        }

        when {
            reading.problem != null -> CenteredMessage("The reading library is missing. ${reading.problem}")
            library == null -> Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    CircularProgressIndicator(color = Akarui.colors.accent)
                    MutedText("Preparing the reading library…")
                }
            }
            else -> LazyColumn(
                state = listState,
                // The texts fade out under the bar instead of being cut off at it.
                modifier = Modifier.fillMaxSize().fadingTopEdge(12.dp),
                contentPadding = readableListPadding(top = 12.dp),
                verticalArrangement = Arrangement.spacedBy(4.dp),
            ) {
                if (search.isEmpty()) {
                    item(key = "quick") {
                        QuickReadingPanel(state, reading, open, Modifier.padding(bottom = 20.dp))
                    }
                    item(key = "continue") { ContinueReading(reading, open) }
                }

                item(key = "header") {
                    LibraryHeader(
                        reading = reading,
                        isSearching = search.isNotEmpty(),
                        total = total,
                        level = level,
                        category = category,
                        script = script,
                        chooseLevel = {
                            level = it
                            preferences.edit().putInt("level", it).apply()
                        },
                        chooseCategory = {
                            category = it
                            preferences.edit().putString("category", it).apply()
                        },
                        chooseScript = {
                            script = it
                            preferences.edit().putString("script", it).apply()
                        },
                    )
                }

                if (texts.isEmpty() && !isLoading && hasLoaded) {
                    item(key = "empty") {
                        MutedText(
                            if (search.isNotEmpty()) "No texts found. Searched in titles and authors, and in the words and kanji of every text." else "No texts here. Try another level or category.",
                            Modifier.padding(vertical = 32.dp).fillMaxWidth(),
                            textAlign = androidx.compose.ui.text.style.TextAlign.Center,
                        )
                    }
                }

                items(texts, key = { it.id }) { text ->
                    ReadingTextRow(text, knownShares[text.id], reading.entry(text.uid), reading.categoryName(text.primaryCategory)) { open(text.uid) }
                }

                if (isLoading) {
                    item(key = "loading") {
                        Box(Modifier.fillMaxWidth().padding(16.dp), contentAlignment = Alignment.Center) {
                            CircularProgressIndicator(Modifier.size(24.dp), color = Akarui.colors.accent, strokeWidth = 2.dp)
                        }
                    }
                }
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun LibraryHeader(
    reading: ReadingState,
    isSearching: Boolean,
    total: Int,
    level: Int,
    category: String,
    script: String,
    chooseLevel: (Int) -> Unit,
    chooseCategory: (String) -> Unit,
    chooseScript: (String) -> Unit,
) {
    val colors = Akarui.colors

    Column(Modifier.padding(top = 8.dp, bottom = 8.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Row(verticalAlignment = Alignment.Bottom) {
            Text(if (isSearching) "Search Results" else "Library", fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = colors.ink, modifier = Modifier.weight(1f))
            MutedText(if (total == 1) "1 text" else "%,d texts".format(total))
        }

        // The levels scroll sideways, edge to edge.
        val levels = listOf(-1 to "All") + ReadingLevel.entries.map { it.raw to it.label }
        LazyRow(
            modifier = Modifier.edgeToEdge(16.dp),
            contentPadding = PaddingValues(horizontal = 16.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            items(levels, key = { it.first }) { (value, label) ->
                FilterChip(
                    selected = value == level,
                    onClick = { chooseLevel(value) },
                    label = { Text(label) },
                    colors = FilterChipDefaults.filterChipColors(selectedContainerColor = colors.accentSoft, selectedLabelColor = colors.accent),
                )
            }
        }

        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            MenuChip(
                label = reading.categoryName(category.ifEmpty { null }) ?: "All Categories",
                isActive = category.isNotEmpty(),
                options = listOf("" to "All Categories") + reading.categories.map { it.id to "${it.name} (${it.textCount})" },
                chosen = category,
                choose = chooseCategory,
            )
            MenuChip(
                label = ReadingScript.fromRaw(script).label,
                isActive = script != "any",
                options = ReadingScript.entries.map { it.raw to it.label },
                chosen = script,
                choose = chooseScript,
            )
        }

        MutedText(
            "Levels are AKARUI's estimates from the kanji, words, grammar and sentence length of each text, not official JLPT classifications.",
            fontSize = 12.sp,
        )
    }
}

/** Widens a row by the page's margin on both sides, so that it scrolls from edge to edge. */
internal fun Modifier.edgeToEdge(margin: androidx.compose.ui.unit.Dp): Modifier = layout { measurable, constraints ->
    val extra = margin.roundToPx() * 2
    val placeable = measurable.measure(constraints.copy(minWidth = constraints.maxWidth + extra, maxWidth = constraints.maxWidth + extra))
    layout(constraints.maxWidth, placeable.height) { placeable.place(-extra / 2, 0) }
}

/** One text in the library: title, author, level, reading time, category, and how much of it the learner can read. */
@Composable
private fun ReadingTextRow(text: ReadingTextSummary, knownShare: Double?, entry: ReadingHistory.Entry?, categoryName: String?, open: () -> Unit) {
    val colors = Akarui.colors
    val details = buildList {
        add(text.author)
        categoryName?.let { add(it) }
        add("${text.readingMinutes} min")
        add("%,d characters".format(text.characters))
    }.joinToString(" · ")

    Row(
        modifier = Modifier
            .fillMaxWidth()
            .background(colors.surface, RoundedCornerShape(Radius.control))
            .clickable(role = Role.Button, onClick = open)
            .padding(horizontal = 14.dp, vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Row(verticalAlignment = Alignment.Bottom, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(text.title, fontFamily = Akarui.appearance.characterFont, fontSize = 18.sp, color = colors.ink, maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f, fill = false))
                text.titleEnglish?.let { Text(it, color = colors.muted, fontSize = 14.sp, maxLines = 1, overflow = TextOverflow.Ellipsis) }
            }
            Text(details, color = colors.muted, fontSize = 13.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Text(text.excerpt, fontFamily = Akarui.appearance.characterFont, color = colors.muted, fontSize = 13.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }

        Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(4.dp)) {
            LevelBadge(text.level)
            if (knownShare != null) {
                Text(if (text.uniqueKanji == 0) "Kana only" else "${(knownShare * 100).roundToInt()}% known", fontSize = 12.sp, color = colors.muted)
            }
            if (entry?.finishedAt != null) {
                Icon(Icons.Outlined.CheckCircle, contentDescription = "You finished this text", tint = colors.good, modifier = Modifier.size(18.dp))
            }
        }
    }
}

@Composable
internal fun LevelBadge(level: ReadingLevel) {
    val colors = Akarui.colors
    Text(
        level.label,
        fontSize = 12.sp,
        fontWeight = FontWeight.SemiBold,
        color = colors.accent,
        modifier = Modifier.background(colors.accentSoft, RoundedCornerShape(50)).padding(horizontal = 8.dp, vertical = 3.dp),
    )
}

/** The texts opened lately and not yet finished, to go back to. */
@Composable
private fun ContinueReading(reading: ReadingState, open: (String) -> Unit) {
    val unfinished = reading.recent.filter { it.finishedAt == null }.take(4)
    if (unfinished.isEmpty()) return
    val colors = Akarui.colors

    Column(Modifier.padding(bottom = 20.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text("Continue Reading", fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = colors.ink, modifier = Modifier.padding(bottom = 6.dp))
        for (entry in unfinished) {
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .background(colors.surface, RoundedCornerShape(Radius.control))
                    .clickable(role = Role.Button) { open(entry.uid) }
                    .padding(horizontal = 14.dp, vertical = 12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(entry.title, fontFamily = Akarui.appearance.characterFont, fontSize = 16.sp, color = colors.ink, maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f))
                Spacer(Modifier.width(12.dp))
                MutedText(DateUtils.getRelativeTimeSpanString(entry.lastOpenedAt, System.currentTimeMillis(), DateUtils.MINUTE_IN_MILLIS).toString(), fontSize = 13.sp)
            }
        }
    }
}

/**
 * Quick Reading: Find a Text picks the text of the library that suits the learner best now; each further
 * press picks the next one, never one already shown, until the settings change.
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun QuickReadingPanel(state: AppState, reading: ReadingState, open: (String) -> Unit, modifier: Modifier = Modifier) {
    val preferences = readingPreferences(LocalContext.current)
    var category by rememberSaveable { mutableStateOf(preferences.getString("quick.category", "") ?: "") }
    var level by rememberSaveable { mutableStateOf(preferences.getInt("quick.level", -1)) }
    var length by rememberSaveable { mutableStateOf(preferences.getString("quick.length", "automatic") ?: "automatic") }
    var script by rememberSaveable { mutableStateOf(preferences.getString("quick.script", "any") ?: "any") }
    var choice by remember { mutableStateOf<QuickReadingChoice?>(null) }
    var shown by remember { mutableStateOf(emptySet<Int>()) }
    var isChoosing by remember { mutableStateOf(false) }
    var foundNothing by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val colors = Akarui.colors

    val settingsKey by remember { derivedStateOf { "$category|$level|$length|$script" } }
    LaunchedEffect(settingsKey) {
        // New settings: start again from the best text for them.
        shown = emptySet()
        choice = null
        foundNothing = false
    }

    fun findText() {
        val library = reading.library ?: return
        scope.launch {
            isChoosing = true
            if (reading.profile.strengths.isEmpty()) reading.reloadProfile(state.engine)
            choice?.let { shown = shown + it.text.id }
            val settings = QuickReadingSettings(
                category = category.ifEmpty { null },
                level = ReadingLevel.fromRaw(level),
                length = QuickReadingLength.fromRaw(length),
                script = ReadingScript.fromRaw(script),
            )
            var chosen = state.attempt("Choosing a text") { QuickReading.choose(library, reading.profile, reading.recent, settings, shown) }
            if (chosen == null && shown.isNotEmpty()) {
                shown = emptySet()
                chosen = state.attempt("Choosing a text") { QuickReading.choose(library, reading.profile, reading.recent, settings, emptySet()) }
            }
            choice = chosen
            foundNothing = chosen == null
            isChoosing = false
        }
    }

    Column(
        modifier = modifier.fillMaxWidth().background(colors.surface, RoundedCornerShape(Radius.card)).padding(20.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text("Quick Reading", fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = colors.ink)
            MutedText("Picks a text from the library that suits what you know now.")
        }

        Button(
            onClick = ::findText,
            enabled = reading.library != null && !isChoosing,
            colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent),
        ) {
            if (isChoosing) {
                CircularProgressIndicator(Modifier.size(18.dp), color = colors.onAccent, strokeWidth = 2.dp)
            } else {
                Icon(if (choice == null) Icons.AutoMirrored.Outlined.ManageSearch else Icons.Outlined.Refresh, contentDescription = null, modifier = Modifier.size(18.dp))
            }
            Spacer(Modifier.width(8.dp))
            Text(if (choice == null) "Find a Text" else "Another Text")
        }

        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            MenuChip(
                label = reading.categoryName(category.ifEmpty { null }) ?: "Any Topic",
                isActive = category.isNotEmpty(),
                options = listOf("" to "Any Topic") + reading.categories.map { it.id to it.name },
                chosen = category,
                choose = {
                    category = it
                    preferences.edit().putString("quick.category", it).apply()
                },
            )
            MenuChip(
                label = ReadingLevel.fromRaw(level)?.label ?: "Automatic difficulty",
                isActive = level != -1,
                options = listOf(-1 to "Automatic") + ReadingLevel.entries.map { it.raw to it.label },
                chosen = level,
                choose = {
                    level = it
                    preferences.edit().putInt("quick.level", it).apply()
                },
            )
            MenuChip(
                label = QuickReadingLength.fromRaw(length).let { if (it == QuickReadingLength.Automatic) "Automatic length" else it.label },
                isActive = length != "automatic",
                options = QuickReadingLength.entries.map { it.raw to it.label },
                chosen = length,
                choose = {
                    length = it
                    preferences.edit().putString("quick.length", it).apply()
                },
            )
            MenuChip(
                label = ReadingScript.fromRaw(script).let { if (it == ReadingScript.Any) "Any script" else it.label },
                isActive = script != "any",
                options = ReadingScript.entries.map { it.raw to if (it == ReadingScript.Any) "Any" else it.label },
                chosen = script,
                choose = {
                    script = it
                    preferences.edit().putString("quick.script", it).apply()
                },
            )
        }

        val shownChoice = choice
        if (shownChoice != null) {
            HorizontalDivider(color = colors.ghost)
            QuickReadingResult(shownChoice, reading.categoryName(shownChoice.text.primaryCategory), Modifier.then(if (isChoosing) Modifier.background(colors.surface.copy(alpha = 0.5f)) else Modifier)) {
                open(shownChoice.text.uid)
            }
        } else if (foundNothing) {
            MutedText("No text in the library fits these settings. Try Any Topic or Automatic.")
        }
    }
}

@Composable
private fun QuickReadingResult(choice: QuickReadingChoice, categoryName: String?, modifier: Modifier, read: () -> Unit) {
    val colors = Akarui.colors

    Column(modifier, verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                Text(choice.text.title, fontFamily = Akarui.appearance.characterFont, fontSize = 24.sp, color = colors.ink, modifier = Modifier.weight(1f, fill = false))
                LevelBadge(choice.text.level)
            }
            MutedText(listOfNotNull(choice.text.author, categoryName, "${choice.text.readingMinutes} min").joinToString(" · "))
        }

        Text(choice.text.excerpt, fontFamily = Akarui.appearance.characterFont, fontSize = 15.sp, color = colors.ink.copy(alpha = 0.85f), maxLines = 2, overflow = TextOverflow.Ellipsis)

        Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
            for (reason in choice.reasons) MutedText(reason, fontSize = 13.sp)
            if (choice.relaxed.isNotEmpty()) {
                MutedText("Nothing fitted every setting, so the ${choice.relaxed.joinToString(", ")} was widened.", fontSize = 13.sp)
            }
        }

        if (choice.isHarderThanWanted) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Icon(Icons.Outlined.WarningAmber, contentDescription = null, tint = colors.ink, modifier = Modifier.size(18.dp))
                Text("This may be more challenging than you prefer: it is the closest text the library has.", fontSize = 13.sp, color = colors.ink)
            }
        }

        OutlinedButton(onClick = read) { Text("Read") }
    }
}
