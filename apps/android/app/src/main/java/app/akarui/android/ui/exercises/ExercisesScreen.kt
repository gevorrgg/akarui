package app.akarui.android.ui.exercises

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material.icons.outlined.Remove
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material.icons.outlined.Tune
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderState
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.VerticalDivider
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.ExerciseInfo
import app.akarui.android.protocol.NamedChoice
import app.akarui.android.protocol.ProfilesState
import app.akarui.android.protocol.SavedSessionType
import app.akarui.android.protocol.SessionType
import app.akarui.android.protocol.SessionTypeDetail
import app.akarui.android.protocol.SettingDescription
import app.akarui.android.protocol.SettingsSection
import app.akarui.android.protocol.SettingsState
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.components.rememberLoaded
import app.akarui.android.ui.settings.SettingsSectionView
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch
import kotlinx.serialization.builtins.ListSerializer
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonPrimitive
import kotlin.math.roundToInt

/** Everything the list shows, read from the engine in one go. */
private data class ExercisesState(
    val profiles: ProfilesState,
    val exercises: List<ExerciseInfo>,
    val settings: SettingsState,
) {
    val learningSections: List<SettingsSection>
        get() = settings.sections.filter { it.isForLearning }

    /** The exercises that can be asked with the chosen script, in the engine's order. */
    fun exercises(category: String): List<ExerciseInfo> = exercises.filter { it.category == category && it.suitsScript }
}

/**
 * Where the page is: the item chosen in the list, then the pages opened from it. Kept as text, so
 * that it survives rotation: "type:smart", then "mix:smart"; or "settings:study".
 */
private data class Place(val kind: String, val id: String) {
    val text: String get() = "$kind:$id"

    companion object {
        fun of(text: String): Place = Place(text.substringBefore(':'), text.substringAfter(':'))
    }
}

/**
 * What sessions ask and how: the session types and the settings of every session, in one list in two
 * groups that say what they apply to. A session type is a short page; its mix, its characters and its
 * exercises each open a page of their own. Where the window is wide the chosen item shows beside the
 * list, as Material's list and detail layout does; on a phone it opens over it.
 */
@Composable
fun ExercisesScreen(state: AppState) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    // The script decides which exercises exist.
    val settings by state.settings.collectAsStateWithLifecycle()
    val script = settings?.study?.script

    val loaded = rememberLoaded(progressVersion, sessionTypesVersion, script) {
        val profiles = state.engine.send("profiles", arguments(), ProfilesState.serializer())
        val exercises = state.engine.send("exercises", arguments(), ListSerializer(ExerciseInfo.serializer()))
        val settingsState = state.engine.send("settings", arguments(), SettingsState.serializer())

        ExercisesState(profiles, exercises, settingsState)
    }

    ShowLoaded(loaded.value) { shown ->
        ExercisesContent(state, shown)
    }
}

@Composable
private fun ExercisesContent(state: AppState, loaded: ExercisesState) {
    var placeTexts by rememberSaveable { mutableStateOf(listOf<String>()) }
    val places = placeTexts.map(Place::of).filter { place -> exists(loaded, place) }

    BoxWithConstraints(Modifier.fillMaxSize()) {
        val isWide = maxWidth >= 840.dp

        fun open(place: Place, fromList: Boolean) {
            placeTexts = if (fromList) listOf(place.text) else placeTexts + place.text
        }

        fun back() {
            placeTexts = placeTexts.dropLast(1)
        }

        if (isWide) {
            // The list keeps a choice: the session type in use until another is chosen.
            val shown = places.ifEmpty { listOf(Place("type", loaded.profiles.activeProfileId)) }

            BackHandler(enabled = shown.size > 1) { back() }

            Row(Modifier.fillMaxSize()) {
                Box(Modifier.width(340.dp).fillMaxHeight()) {
                    ExercisesList(loaded, chosen = shown.first(), open = { place -> open(place, fromList = true) })
                }
                VerticalDivider(color = Akarui.colors.ghost)
                Box(Modifier.weight(1f).fillMaxHeight()) {
                    PlacePage(state, loaded, shown, canGoBack = shown.size > 1, back = ::back, open = { place -> open(place, fromList = false) }, show = { id ->
                        placeTexts = listOf(Place("type", id).text)
                    })
                }
            }
        } else {
            BackHandler(enabled = places.isNotEmpty()) { back() }

            if (places.isEmpty()) {
                ExercisesList(loaded, chosen = null, open = { place -> open(place, fromList = true) })
            } else {
                PlacePage(state, loaded, places, canGoBack = true, back = ::back, open = { place -> open(place, fromList = false) }, show = { id ->
                    placeTexts = listOf(Place("type", id).text)
                })
            }
        }
    }
}

private fun exists(loaded: ExercisesState, place: Place): Boolean = when (place.kind) {
    "settings" -> loaded.learningSections.any { it.id == place.id }
    else -> loaded.profiles.profiles.any { it.id == place.id }
}

// The list

@Composable
private fun ExercisesList(loaded: ExercisesState, chosen: Place?, open: (Place) -> Unit) {
    var query by rememberSaveable { mutableStateOf("") }
    val activeId = loaded.profiles.activeProfileId

    Page {
        OutlinedTextField(
            value = query,
            onValueChange = { query = it },
            placeholder = { Text("Search exercises and settings") },
            leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
            singleLine = true,
            shape = RoundedCornerShape(28.dp),
            modifier = Modifier.fillMaxWidth(),
        )

        if (query.isBlank()) {
            Section("Session types", "Start Learning uses the checked one. Each keeps its own length, mix and exercises.") {
                for (profile in loaded.profiles.profiles) {
                    val place = Place("type", profile.id)

                    ListRow(profile.name, profile.description, isChosen = chosen?.text == place.text, isChecked = profile.id == activeId) { open(place) }
                }
            }

            Section("Every session", "These apply to every session, whichever its type.") {
                for (section in loaded.learningSections) {
                    val place = Place("settings", section.id)

                    ListRow(section.title, "", isChosen = chosen?.text == place.text) { open(place) }
                }
            }
        } else {
            val activeName = loaded.profiles.profiles.firstOrNull { it.id == activeId }?.name.orEmpty()
            val exercises = loaded.exercises.filter { exercise ->
                exercise.suitsScript && listOf(exercise.name, exercise.trains, exercise.categoryName).any { it.contains(query.trim(), ignoreCase = true) }
            }
            val settings = loaded.learningSections.flatMap { section -> section.settings.filter { it.matches(query) }.map { section to it } }

            if (exercises.isNotEmpty()) {
                Section("Exercises in $activeName") {
                    for (exercise in exercises) {
                        ListRow(exercise.name, exercise.categoryName) { open(Place("exercises", activeId)) }
                    }
                }
            }

            if (settings.isNotEmpty()) {
                Section("Every session") {
                    for ((section, setting) in settings) {
                        ListRow(setting.title, section.title) { open(Place("settings", section.id)) }
                    }
                }
            }

            if (exercises.isEmpty() && settings.isEmpty()) {
                MutedText("Nothing found for “${query.trim()}”.", Modifier.padding(top = 24.dp))
            }
        }
    }
}

/** Whether a search finds a setting: by its name, what it does, or one of its choices. */
private fun SettingDescription.matches(query: String): Boolean {
    val trimmed = query.trim()

    return trimmed.isEmpty() || (listOf(title, description) + control.choices.orEmpty().map { it.label }).any { it.contains(trimmed, ignoreCase = true) }
}

/** A row of the list: what it opens and what that is for, checked where Start Learning uses it. */
@Composable
private fun ListRow(title: String, detail: String, isChosen: Boolean = false, isChecked: Boolean = false, open: () -> Unit) {
    val background = if (isChosen) Akarui.colors.accentSoft else androidx.compose.ui.graphics.Color.Transparent

    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .background(background, RoundedCornerShape(12.dp))
            .clickable(role = Role.Button, onClick = open)
            .padding(horizontal = 12.dp, vertical = 8.dp)
            .semantics { if (isChecked) stateDescription = "Used by Start Learning" },
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(title, color = Akarui.colors.ink)

            if (detail.isNotEmpty()) {
                MutedText(detail, fontSize = 13.sp)
            }
        }

        if (isChecked) {
            Icon(Icons.Outlined.Check, contentDescription = null, tint = Akarui.colors.accent, modifier = Modifier.padding(start = 8.dp))
        }

        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = null, tint = Akarui.colors.muted, modifier = Modifier.padding(start = 4.dp))
    }
}

// The pages

/** The deepest place opened, with a back arrow and its name above it. */
@Composable
private fun PlacePage(
    state: AppState,
    loaded: ExercisesState,
    places: List<Place>,
    canGoBack: Boolean,
    back: () -> Unit,
    open: (Place) -> Unit,
    show: (String) -> Unit,
) {
    val place = places.last()
    val typeName = loaded.profiles.profiles.firstOrNull { it.id == place.id }?.name.orEmpty()
    val title = when (place.kind) {
        "mix" -> "Mix"
        "characters" -> "Characters"
        "exercises" -> "Exercises"
        "settings" -> loaded.learningSections.firstOrNull { it.id == place.id }?.title.orEmpty()
        else -> typeName
    }

    Page {
        Row(verticalAlignment = Alignment.CenterVertically) {
            if (canGoBack) {
                IconButton(onClick = back) {
                    Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back")
                }
            }

            Text(title, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
        }

        when (place.kind) {
            "settings" -> LearningSection(state, loaded, place.id)
            "type" -> WithSessionType(state, place.id) { editing -> SessionTypeOverview(state, loaded, editing, open, show) }
            "mix" -> WithSessionType(state, place.id) { editing -> MixPage(editing) }
            "characters" -> WithSessionType(state, place.id) { editing -> CharactersPage(editing) }
            "exercises" -> WithSessionType(state, place.id) { editing -> ExerciseListPage(loaded, editing) }
        }
    }
}

/** One group of the settings every session uses: study, cards, writing or reviews. */
@Composable
private fun LearningSection(state: AppState, loaded: ExercisesState, id: String) {
    var values by remember(loaded.settings) { mutableStateOf(loaded.settings.values) }
    val scope = rememberCoroutineScope()

    fun change(setting: SettingDescription, value: JsonElement) {
        scope.launch {
            state.attempt("Changing “${setting.title}”") { state.changeSetting(setting.group, setting.key, value) }?.let { values = it }
        }
    }

    MutedText("This applies to every session, whichever its type.", fontSize = 13.sp)

    for (section in loaded.learningSections.filter { it.id == id }) {
        SettingsSectionView(section.copy(title = ""), values, state, ::change)
    }
}

// Loading and saving a session type

/**
 * One session type as the pages edit it: what the engine said about it, the type as it now is, and
 * saving a change. Every change is saved at once; the engine refuses anything a session could not
 * follow, and the page then shows what is really saved.
 */
private class SessionTypeEditing(val detail: SessionTypeDetail, val sessionType: SessionType, val save: (SessionType, String) -> Unit)

@Composable
private fun WithSessionType(state: AppState, id: String, content: @Composable (SessionTypeEditing) -> Unit) {
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    val loaded = rememberLoaded(id, sessionTypesVersion) {
        state.engine.send("profile.get", arguments("id" to id), SessionTypeDetail.serializer())
    }

    ShowLoaded(loaded.value) { detail ->
        val scope = rememberCoroutineScope()
        var sessionType by remember(detail) { mutableStateOf(SessionType(detail.profile)) }

        fun save(changed: SessionType, action: String) {
            val previous = sessionType
            sessionType = changed

            scope.launch {
                val saved = state.attempt(action) {
                    state.engine.send("profile.save", arguments("profile" to changed.json), SavedSessionType.serializer())
                }

                sessionType = saved?.let { SessionType(it.profile) } ?: previous

                if (saved != null) {
                    state.sessionTypesChanged()
                }
            }
        }

        content(SessionTypeEditing(detail, sessionType, ::save))
    }
}

/** A session type on one short page: whether Start Learning uses it, its name, length and difficulty, and a row each for what it asks. */
@Composable
private fun SessionTypeOverview(state: AppState, loaded: ExercisesState, editing: SessionTypeEditing, open: (Place) -> Unit, show: (String) -> Unit) {
    val sessionType = editing.sessionType
    val choices = editing.detail.choices
    val id = sessionType.id
    val isUsed = loaded.profiles.activeProfileId == id
    val scope = rememberCoroutineScope()
    var isConfirmingDelete by remember { mutableStateOf(false) }

    Section("", sessionType.description) {
        if (isUsed) {
            Row(Modifier.heightIn(min = Akarui.appearance.rowHeight), verticalAlignment = Alignment.CenterVertically) {
                Icon(Icons.Outlined.Check, contentDescription = null, tint = Akarui.colors.accent)
                Text("Start Learning uses this type", Modifier.padding(start = 8.dp), color = Akarui.colors.muted)
            }
        } else {
            QuietButton("Use for Start Learning", onClick = {
                scope.launch {
                    state.attempt("Choosing the session type") {
                        state.engine.send("profile.activate", arguments("id" to id))
                        state.sessionTypesChanged()
                    }
                }
            })
        }

        CommittedField("Name", sessionType.name) { name -> editing.save(sessionType.with("name", name), "Renaming the session type") }
    }

    Section("Length and difficulty") {
        OptionRow("Questions") {
            NumberStepper("Questions", sessionType.questionCount, 5..100, step = 5, format = { it.toString() }) { count ->
                editing.save(sessionType.with("questionCount", count), "Changing the length")
            }
        }

        OptionRow("Difficulty") {
            Menu("Difficulty", choices.difficulty, sessionType.difficulty) { difficulty ->
                editing.save(sessionType.with("difficulty", difficulty), "Changing the difficulty")
            }
        }

        ShareSlider(
            title = "Recall from memory",
            detail = "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
            value = sessionType.recallShare,
            step = 10,
            format = { "$it%" },
        ) { share -> editing.save(sessionType.with("recallShare", share), "Changing recall from memory") }
    }

    Section("What it asks") {
        ListRow("Mix", mixSummary(editing)) { open(Place("mix", id)) }
        ListRow("Characters", choices.source.firstOrNull { it.value == sessionType.source }?.label.orEmpty()) { open(Place("characters", id)) }
        ListRow("Exercises", exercisesSummary(loaded, sessionType)) { open(Place("exercises", id)) }
    }

    Row(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        QuietButton("Make a copy", onClick = {
            scope.launch {
                state.attempt("Copying the session type") {
                    val copied = state.engine.send("profile.copy", arguments("id" to id), SavedSessionType.serializer())
                    state.sessionTypesChanged()
                    show(SessionType(copied.profile).id)
                }
            }
        })

        if (!editing.detail.isBuiltIn) {
            QuietButton("Delete", onClick = { isConfirmingDelete = true })
        }
    }

    if (isConfirmingDelete) {
        AlertDialog(
            onDismissRequest = { isConfirmingDelete = false },
            title = { Text("Delete “${sessionType.name}”?") },
            text = { Text("Start Learning then uses Smart session. Your progress is not affected.") },
            confirmButton = {
                TextButton(onClick = {
                    isConfirmingDelete = false
                    scope.launch {
                        state.attempt("Deleting the session type") {
                            val profiles = state.engine.send("profile.delete", arguments("id" to id), ProfilesState.serializer())
                            state.sessionTypesChanged()
                            show(profiles.activeProfileId)
                        }
                    }
                }) { Text("Delete", color = Akarui.colors.missed) }
            },
            dismissButton = { TextButton(onClick = { isConfirmingDelete = false }) { Text("Cancel") } },
        )
    }
}

/** The largest shares, as a mix is read at a glance: "Writing 40% · Reading 30% · …". */
private fun mixSummary(editing: SessionTypeEditing): String {
    val sessionType = editing.sessionType
    val total = sessionType.totalShare.coerceAtLeast(1)
    val largest = editing.detail.categories
        .map { it.label to sessionType.share(it.value) }
        .filter { it.second > 0 }
        .sortedByDescending { it.second }
    val shown = largest.take(2).map { (label, share) -> "$label ${(share * 100.0 / total).roundToInt()}%" }

    return (shown + if (largest.size > 2) listOf("…") else emptyList()).joinToString(" · ")
}

private fun exercisesSummary(loaded: ExercisesState, sessionType: SessionType): String {
    val available = loaded.exercises.filter { it.suitsScript && it.canBeHeard }
    val used = available.count { sessionType.isEnabled(it.id) }

    return "$used of ${available.size} on"
}

/** How much of a session each kind of exercise takes. */
@Composable
private fun MixPage(editing: SessionTypeEditing) {
    val sessionType = editing.sessionType

    Section("", "The shares are relative: the percentage beside each is how much of a session it takes. A kind at 0 is left out.") {
        for (category in editing.detail.categories) {
            ShareSlider(
                title = category.label,
                detail = category.description,
                value = sessionType.share(category.value),
                step = 5,
                format = { share -> describeShare(sessionType, category.value, share) },
            ) { share -> editing.save(sessionType.withShare(category.value, share), "Changing the mix") }
        }
    }

    SwitchRow("Lean toward weak skills", "Moves the mix toward what you forget", sessionType.adaptsToWeakSkills) { leans ->
        editing.save(sessionType.with("adaptsToWeakSkills", leans), "Changing the mix")
    }
}

/** How much of a session a category takes, if its share were [share]. */
private fun describeShare(sessionType: SessionType, category: String, share: Int): String {
    val total = sessionType.totalShare - sessionType.share(category) + share

    return if (total > 0) "${(share * 100.0 / total).roundToInt()}%" else "0%"
}

/** Which characters a session takes, in which order, and what is practised about them. */
@Composable
private fun CharactersPage(editing: SessionTypeEditing) {
    val sessionType = editing.sessionType
    val choices = editing.detail.choices

    OptionRow("Take them from") {
        Menu("Take them from", choices.source, sessionType.source) { source ->
            editing.save(sessionType.with("source", source), "Changing where characters come from")
        }
    }

    if (sessionType.source == "custom") {
        CommittedField("Kanji", sessionType.customSymbols, placeholder = "Type or paste kanji") { symbols ->
            editing.save(sessionType.with("customSymbols", symbols), "Changing your list of kanji")
        }
    }

    OptionRow("Order of new ones") {
        Menu("Order of new ones", choices.order, sessionType.order) { order ->
            editing.save(sessionType.with("order", order), "Changing the order")
        }
    }

    OptionRow("Most strokes") {
        NumberStepper("Most strokes", sessionType.maximumStrokes, 0..24, step = 1, format = { if (it == 0) "No limit" else it.toString() }) { strokes ->
            editing.save(sessionType.with("maximumStrokes", strokes), "Changing the most strokes")
        }
    }

    SwitchRow("Skip mastered ones", "", sessionType.skipsMastered) { skips ->
        editing.save(sessionType.with("skipsMastered", skips), "Changing which characters come")
    }

    Section("Skills", "What is practised about each character. At least one stays on.") {
        SkillChips(editing.detail.skills, sessionType.enabledSkills) { skills -> editing.save(sessionType.withSkills(skills), "Changing the skills") }
    }
}

/** Every exercise of the session type, by kind: one line each, its options behind a button beside it. */
@Composable
private fun ExerciseListPage(loaded: ExercisesState, editing: SessionTypeEditing) {
    for (category in editing.detail.categories) {
        val exercises = loaded.exercises(category.value)

        if (exercises.isNotEmpty()) {
            val footer = if (editing.sessionType.share(category.value) == 0) "${category.label} is at 0 in the mix, so these are not asked." else ""

            Section(category.label, footer) {
                for (exercise in exercises) {
                    ExerciseRow(exercise, editing)
                }
            }
        }
    }
}

/** One exercise: on or off, and, behind a button, how often and how many times at least. What differs from the usual shows under its name. */
@Composable
private fun ExerciseRow(exercise: ExerciseInfo, editing: SessionTypeEditing) {
    val sessionType = editing.sessionType
    val isOn = sessionType.isEnabled(exercise.id) && exercise.canBeHeard
    var isShowingOptions by remember { mutableStateOf(false) }

    val detail = if (!exercise.canBeHeard) {
        "Needs a Japanese voice on this device"
    } else {
        val frequency = sessionType.frequency(exercise.id)
        val frequencyLabel = if (isOn && frequency != "normal") editing.detail.choices.frequency.firstOrNull { it.value == frequency }?.label else null
        val count = sessionType.exactCount(exercise.id)
        val countLabel = if (isOn && count > 0) "always $count×" else null

        listOfNotNull(exercise.trains.ifEmpty { null }, frequencyLabel, countLabel).joinToString(" · ")
    }

    OptionRow(exercise.name, detail) {
        if (isOn) {
            IconButton(onClick = { isShowingOptions = true }) {
                Icon(Icons.Outlined.Tune, contentDescription = "Options: ${exercise.name}", tint = Akarui.colors.muted)
            }
        }

        Switch(
            checked = isOn,
            enabled = exercise.canBeHeard,
            onCheckedChange = { turnsOn ->
                val action = if (turnsOn) "Turning on “${exercise.name}”" else "Turning off “${exercise.name}”"
                editing.save(sessionType.withEnabled(exercise.id, turnsOn), action)
            },
            modifier = Modifier.semantics { contentDescription = exercise.name },
        )
    }

    if (isShowingOptions) {
        AlertDialog(
            onDismissRequest = { isShowingOptions = false },
            title = { Text(exercise.name) },
            text = {
                Column {
                    OptionRow("How often") {
                        Menu("How often", editing.detail.choices.frequency, sessionType.frequency(exercise.id)) { frequency ->
                            editing.save(sessionType.withFrequency(exercise.id, frequency), "Changing how often “${exercise.name}” comes")
                        }
                    }

                    OptionRow("Always include") {
                        NumberStepper("Always include", sessionType.exactCount(exercise.id), 0..50, step = 1, format = { if (it == 0) "No" else "$it×" }) { count ->
                            editing.save(sessionType.withExactCount(exercise.id, count), "Changing how often “${exercise.name}” comes")
                        }
                    }

                    MutedText("Every session asks it at least that many times, whatever the mix.", fontSize = 13.sp)
                }
            },
            confirmButton = { TextButton(onClick = { isShowingOptions = false }) { Text("Done") } },
        )
    }
}

// Rows and controls, in the look of the Settings page

@Composable
private fun Section(title: String, footer: String = "", content: @Composable () -> Unit) {
    Column(Modifier.padding(top = 12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        if (title.isNotEmpty()) {
            Heading(title)
        }

        content()

        if (footer.isNotEmpty()) {
            MutedText(footer, fontSize = 13.sp)
        }
    }
}

@Composable
private fun OptionRow(title: String, detail: String = "", control: @Composable () -> Unit) {
    Row(Modifier.fillMaxWidth().heightIn(min = Akarui.appearance.rowHeight).padding(vertical = 4.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) {
            Text(title, color = Akarui.colors.ink)

            if (detail.isNotEmpty()) {
                MutedText(detail, fontSize = 13.sp)
            }
        }

        control()
    }
}

@Composable
private fun SwitchRow(title: String, detail: String, isOn: Boolean, enabled: Boolean = true, change: (Boolean) -> Unit) {
    OptionRow(title, detail) {
        Switch(checked = isOn, onCheckedChange = change, enabled = enabled, modifier = Modifier.semantics { contentDescription = title })
    }
}

/** The chosen label as a link-coloured menu button, the choices in a menu, as on the Settings page. */
@Composable
private fun Menu(title: String, choices: List<NamedChoice>, value: String, onChoose: (String) -> Unit) {
    var isOpen by remember { mutableStateOf(false) }
    val chosenLabel = choices.firstOrNull { it.value == value }?.label ?: value

    Box {
        Text(
            "$chosenLabel ▾",
            color = Akarui.colors.accent,
            modifier = Modifier
                .widthIn(max = 220.dp)
                .clickable(role = Role.Button) { isOpen = true }
                .padding(8.dp)
                .semantics { contentDescription = "$title, $chosenLabel" },
        )

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            for (choice in choices) {
                DropdownMenuItem(
                    text = {
                        Column {
                            Text(choice.label)

                            if (choice.description.isNotEmpty()) {
                                MutedText(choice.description, fontSize = 13.sp)
                            }
                        }
                    },
                    onClick = {
                        isOpen = false

                        if (choice.value != value) {
                            onChoose(choice.value)
                        }
                    },
                )
            }
        }
    }
}

/** − value +, each press saved. */
@Composable
private fun NumberStepper(title: String, value: Int, range: IntRange, step: Int, format: (Int) -> String, change: (Int) -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        IconButton(onClick = { change((value - step).coerceAtLeast(range.first)) }, enabled = value > range.first) {
            Icon(Icons.Outlined.Remove, contentDescription = "Less: $title")
        }

        Text(format(value), color = Akarui.colors.ink, modifier = Modifier.widthIn(min = 28.dp))

        IconButton(onClick = { change((value + step).coerceAtMost(range.last)) }, enabled = value < range.last) {
            Icon(Icons.Outlined.Add, contentDescription = "More: $title")
        }
    }
}

/** A slider from 0 to 100 that saves when it is let go, with its value beside the title. */
@Composable
private fun ShareSlider(title: String, detail: String, value: Int, step: Int, format: (Int) -> String, commit: (Int) -> Unit) {
    val sliderState = remember(value, step) { SliderState(value.toFloat(), 100 / step - 1, 0f..100f) }
    val current = sliderState.value.roundToInt()

    Column(Modifier.fillMaxWidth().padding(vertical = 4.dp)) {
        OptionRow(title, detail) {
            Text(format(current), color = Akarui.colors.ink, modifier = Modifier.padding(start = 12.dp))
        }

        Slider(
            state = sliderState,
            onValueChange = { sliderState.value = it },
            onValueChangeFinished = {
                val chosen = sliderState.value.roundToInt()

                if (chosen != value) {
                    commit(chosen)
                }
            },
            modifier = Modifier.semantics { contentDescription = title },
        )
    }
}

/** A text field that saves when the learner presses Done or leaves it, not on every key. */
@Composable
private fun CommittedField(label: String, text: String, placeholder: String = "", commit: (String) -> Unit) {
    var draft by remember(text) { mutableStateOf(text) }
    var hadFocus by remember { mutableStateOf(false) }
    val focusManager = LocalFocusManager.current

    fun finish() {
        val trimmed = draft.trim()

        if (trimmed.isEmpty()) {
            draft = text
        } else if (trimmed != text) {
            commit(trimmed)
        }
    }

    OutlinedTextField(
        value = draft,
        onValueChange = { draft = it },
        label = { Text(label) },
        placeholder = if (placeholder.isEmpty()) null else ({ Text(placeholder) }),
        singleLine = true,
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Done),
        keyboardActions = KeyboardActions(onDone = { focusManager.clearFocus() }),
        modifier = Modifier
            .fillMaxWidth()
            .padding(vertical = 4.dp)
            .onFocusChanged { focus ->
                if (hadFocus && !focus.isFocused) {
                    finish()
                }

                hadFocus = focus.isFocused
            },
    )
}

/** Chips that turn skills on and off; the last one stays on, since a session needs one. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun SkillChips(skills: List<NamedChoice>, chosen: List<String>, change: (List<String>) -> Unit) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        for (skill in skills) {
            val isChosen = skill.value in chosen
            val isLast = isChosen && chosen.size == 1

            FilterChip(
                selected = isChosen,
                enabled = !isLast,
                onClick = {
                    val newSkills = skills.map { it.value }.filter { other -> if (other == skill.value) !isChosen else other in chosen }
                    change(newSkills)
                },
                label = { Text(skill.label) },
                colors = FilterChipDefaults.filterChipColors(
                    selectedContainerColor = Akarui.colors.accentSoft,
                    selectedLabelColor = Akarui.colors.accent,
                    disabledSelectedContainerColor = Akarui.colors.accentSoft,
                ),
            )
        }
    }
}
