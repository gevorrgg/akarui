package app.akarui.android.ui.exercises

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Chat
import androidx.compose.material.icons.automirrored.filled.MenuBook
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material.icons.filled.AutoAwesome
import androidx.compose.material.icons.filled.Draw
import androidx.compose.material.icons.filled.Favorite
import androidx.compose.material.icons.filled.GpsFixed
import androidx.compose.material.icons.filled.GridView
import androidx.compose.material.icons.filled.Hearing
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.Psychology
import androidx.compose.material.icons.filled.Shuffle
import androidx.compose.material.icons.filled.ThumbDown
import androidx.compose.material.icons.filled.Tune
import androidx.compose.material.icons.filled.Visibility
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.FavoriteBorder
import androidx.compose.material.icons.outlined.Remove
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material.icons.outlined.ThumbDown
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
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.ExerciseInfo
import app.akarui.android.protocol.NamedChoice
import app.akarui.android.protocol.ProfilesState
import app.akarui.android.protocol.SavedSessionType
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.SessionType
import app.akarui.android.protocol.SessionTypeDetail
import app.akarui.android.protocol.SettingDescription
import app.akarui.android.protocol.SettingsSection
import app.akarui.android.protocol.SettingsState
import app.akarui.android.protocol.SettingsValues
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.BackToLearnButton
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
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.contentOrNull
import kotlin.math.roundToInt

/** Everything the page shows, read from the engine in one go. */
private data class ExercisesState(
    val profiles: ProfilesState,
    val exercises: List<ExerciseInfo>,
    val settings: SettingsState,
    /** The kinds of exercise, in the engine's order, with what each trains. */
    val categories: List<NamedChoice>,
) {
    val learningSections: List<SettingsSection>
        get() = settings.sections.filter { it.isForLearning }

    val activeName: String
        get() = profiles.profiles.firstOrNull { it.id == profiles.activeProfileId }?.name ?: "the session type in use"

    /** The exercises that can be asked with the chosen script. */
    val available: List<ExerciseInfo>
        get() = exercises.filter { it.suitsScript }

    /** The exercises that can be asked with the chosen script, in the engine's order. */
    fun exercises(category: String): List<ExerciseInfo> = exercises.filter { it.category == category && it.suitsScript }

    /** As [exercises], liked ones first and disliked ones last. */
    fun exercisesIn(category: String): List<ExerciseInfo> =
        exercises(category).sortedBy { when (it.preference) { "like" -> 0; "dislike" -> 2; else -> 1 } }
}

/**
 * What can be practised, as on the Mac: a list of sessions and exercises, each started with a tap,
 * and beside the title a gear that opens every setting of automatic sessions.
 */
@Composable
fun ExercisesScreen(state: AppState, navigator: Navigator) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    // The script decides which exercises exist.
    val settings by state.settings.collectAsStateWithLifecycle()
    val script = settings?.study?.script

    val loaded = rememberLoaded(progressVersion, sessionTypesVersion, script) {
        val profiles = state.engine.send("profiles", arguments(), ProfilesState.serializer())
        val exercises = state.engine.send("exercises", arguments(), ListSerializer(ExerciseInfo.serializer()))
        val settingsState = state.engine.send("settings", arguments(), SettingsState.serializer())
        val active = state.engine.send("profile.get", arguments("id" to profiles.activeProfileId), SessionTypeDetail.serializer())

        ExercisesState(profiles, exercises, settingsState, active.categories)
    }

    ShowLoaded(loaded.value) { shown ->
        ExercisesContent(state, navigator, shown)
    }
}

@Composable
private fun ExercisesContent(state: AppState, navigator: Navigator, loaded: ExercisesState) {
    var placeTexts by rememberSaveable { mutableStateOf(listOf<String>()) }
    // Likes change here at once, then as the engine says.
    var exercises by remember(loaded) { mutableStateOf(loaded.exercises) }
    val shown = loaded.copy(exercises = exercises)
    val scope = rememberCoroutineScope()

    fun open(place: String) {
        placeTexts = placeTexts + place
    }

    fun back() {
        placeTexts = placeTexts.dropLast(1)
    }

    fun prefer(exercise: ExerciseInfo, preference: String) {
        val previous = exercises
        exercises = exercises.map { if (it.id == exercise.id) it.copy(preference = preference) else it }

        scope.launch {
            val updated = state.attempt("Saving how you like “${exercise.name}”") {
                state.engine.send("exercise.prefer", arguments("id" to exercise.id, "preference" to preference), ListSerializer(ExerciseInfo.serializer()))
            }

            exercises = updated ?: previous
        }
    }

    BackHandler(enabled = placeTexts.isNotEmpty()) { back() }

    val place = placeTexts.lastOrNull()

    when {
        place == null -> ExercisesHome(shown, navigator, open = ::open, prefer = ::prefer)
        place.startsWith("category:") -> {
            val value = place.substringAfter(':')
            val category = shown.categories.firstOrNull { it.value == value } ?: NamedChoice(value, value)
            SubPage(category.label, ::back) { CategoryPage(shown, category, navigator, ::prefer) }
        }
        place == "settings" -> SubPage("Exercise Settings", ::back) { ExerciseSettings(state, shown, open = ::open) }
        place == "characters" -> SubPage("Characters", ::back) {
            WithSessionType(state, shown.profiles.activeProfileId) { editing -> CharactersPage(editing) }
        }
        else -> SubPage("Exercises", ::back) {
            WithSessionType(state, shown.profiles.activeProfileId) { editing -> ExerciseListPage(shown, editing) }
        }
    }
}

// The list

/**
 * What can be started, as on the Mac: the session types, the JLPT levels, liked exercises, then the
 * library of exercises by kind; every row starts its session at once. The gear opens Exercise Settings.
 */
@Composable
private fun ExercisesHome(loaded: ExercisesState, navigator: Navigator, open: (String) -> Unit, prefer: (ExerciseInfo, String) -> Unit) {
    val activeName = loaded.activeName

    Page {
        Row(verticalAlignment = Alignment.CenterVertically) {
            BackToLearnButton()
            Text("Exercises", Modifier.weight(1f), fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)

            IconButton(onClick = { open("settings") }) {
                Icon(Icons.Outlined.Settings, contentDescription = "Exercise Settings", tint = Akarui.colors.ink)
            }
        }

        Section("Sessions", "Start Learning uses $activeName. Change it in Exercise Settings.") {
            for (profile in loaded.profiles.profiles) {
                val badge = if (profile.id == loaded.profiles.activeProfileId) "Start Learning" else null

                LaunchRow(sessionTypeIcon(profile.id), profile.name, profile.description, badge) {
                    navigator.startSession(focus = SessionFocus(profileId = profile.id))
                }
            }
        }

        Section("JLPT", "Only the kanji of that level, new and known, in the mix of $activeName.") {
            for (level in listOf(5, 4, 3, 2, 1)) {
                LaunchRow(ExerciseIcon(text = "$level", color = levelColors.getValue(level)), "JLPT N$level", levelDetails.getValue(level), null) {
                    navigator.startSession(focus = SessionFocus(level = level))
                }
            }
        }

        val favorites = loaded.available.filter { it.preference == "like" }

        if (favorites.isNotEmpty()) {
            Section("Favorites", "Liked exercises come up more often in mixed sessions.") {
                for (exercise in favorites) {
                    ExerciseLaunchRow(exercise, navigator, prefer)
                }
            }
        }

        Section("Library") {
            for (category in loaded.categories) {
                val count = loaded.exercisesIn(category.value).size

                if (count > 0) {
                    LinkRow(category.label, category.description, value = "$count", icon = categoryIcon(category.value)) { open("category:${category.value}") }
                }
            }
        }
    }
}

/** One kind of exercise: a row that starts a session of all of them, then each exercise, liked ones first. */
@Composable
private fun CategoryPage(loaded: ExercisesState, category: NamedChoice, navigator: Navigator, prefer: (ExerciseInfo, String) -> Unit) {
    Section("") {
        LaunchRow(categoryIcon(category.value), "Practice ${category.label}", category.description, null) {
            navigator.startSession(focus = SessionFocus(category = category.value))
        }
    }

    Section("Exercises", "Tap an exercise to practise only it. A heart brings it up more often in mixed sessions, a thumbs-down less often.") {
        for (exercise in loaded.exercisesIn(category.value)) {
            ExerciseLaunchRow(exercise, navigator, prefer)
        }
    }
}

/** A page opened from the list, with a back arrow and its name above it. */
@Composable
private fun SubPage(title: String, back: () -> Unit, content: @Composable () -> Unit) {
    Page {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconButton(onClick = back) {
                Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back")
            }

            Text(title, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
        }

        content()
    }
}

/** A row that starts something when tapped: its icon, what it is, a badge, and a play sign. */
@Composable
private fun LaunchRow(icon: ExerciseIcon, title: String, detail: String, badge: String?, start: () -> Unit) {
    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .clip(RoundedCornerShape(12.dp))
            .clickable(role = Role.Button, onClickLabel = "Start", onClick = start)
            .padding(horizontal = 8.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        icon.Tile()

        Column(Modifier.weight(1f)) {
            Text(title, color = Akarui.colors.ink)

            if (detail.isNotEmpty()) {
                MutedText(detail, fontSize = 13.sp)
            }
        }

        if (badge != null) {
            Text(
                badge,
                fontSize = 12.sp,
                color = Akarui.colors.muted,
                modifier = Modifier.background(Akarui.colors.ghost.copy(alpha = 0.5f), RoundedCornerShape(50)).padding(horizontal = 8.dp, vertical = 2.dp),
            )
        }

        Icon(Icons.Filled.PlayArrow, contentDescription = null, tint = Akarui.colors.muted.copy(alpha = 0.6f), modifier = Modifier.size(16.dp))
    }
}

/** A row that opens a page: what it is, and its current value beside the arrow. */
@Composable
private fun LinkRow(title: String, detail: String, value: String = "", icon: ExerciseIcon? = null, open: () -> Unit) {
    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .clip(RoundedCornerShape(12.dp))
            .clickable(role = Role.Button, onClick = open)
            // With an icon it lines up with the rows that start sessions; without, with the settings.
            .padding(horizontal = if (icon != null) 8.dp else 0.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        icon?.Tile()

        Column(Modifier.weight(1f)) {
            Text(title, color = Akarui.colors.ink)

            if (detail.isNotEmpty()) {
                MutedText(detail, fontSize = 13.sp)
            }
        }

        if (value.isNotEmpty()) {
            MutedText(value)
        }

        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = null, tint = Akarui.colors.muted)
    }
}

/** One exercise: tapped, it starts a session of only it; beside it, the heart and the thumbs-down. */
@Composable
private fun ExerciseLaunchRow(exercise: ExerciseInfo, navigator: Navigator, prefer: (ExerciseInfo, String) -> Unit) {
    val detail = if (exercise.canBeHeard) exercise.description.ifEmpty { exercise.trains } else "Needs a Japanese voice on this device"

    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .clip(RoundedCornerShape(12.dp))
            .clickable(enabled = exercise.canBeHeard, role = Role.Button, onClickLabel = "Start") {
                navigator.startSession(focus = SessionFocus(exerciseId = exercise.id))
            }
            .padding(start = 8.dp, top = 4.dp, bottom = 4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(exercise.name, color = if (exercise.canBeHeard) Akarui.colors.ink else Akarui.colors.muted)

            if (detail.isNotEmpty()) {
                MutedText(detail, fontSize = 13.sp)
            }
        }

        val isLiked = exercise.preference == "like"
        val isDisliked = exercise.preference == "dislike"

        IconButton(onClick = { prefer(exercise, if (isLiked) "neutral" else "like") }) {
            Icon(
                if (isLiked) Icons.Filled.Favorite else Icons.Outlined.FavoriteBorder,
                contentDescription = if (isLiked) "Liked ${exercise.name}. Tap to undo." else "Like ${exercise.name}",
                tint = if (isLiked) Color(0xFFEC3C6C) else Akarui.colors.muted.copy(alpha = 0.7f),
                modifier = Modifier.size(20.dp),
            )
        }

        IconButton(onClick = { prefer(exercise, if (isDisliked) "neutral" else "dislike") }) {
            Icon(
                if (isDisliked) Icons.Filled.ThumbDown else Icons.Outlined.ThumbDown,
                contentDescription = if (isDisliked) "Disliked ${exercise.name}. Tap to undo." else "Dislike ${exercise.name}",
                tint = if (isDisliked) Akarui.colors.ink else Akarui.colors.muted.copy(alpha = 0.7f),
                modifier = Modifier.size(20.dp),
            )
        }
    }
}

// Icons: the small coloured squares before a row, as in the Mac's System Settings.

private class ExerciseIcon(val vector: ImageVector? = null, val text: String = "", val color: Color) {
    @Composable
    fun Tile() {
        Box(
            Modifier.size(28.dp).background(color, RoundedCornerShape(7.dp)).semantics { },
            contentAlignment = Alignment.Center,
        ) {
            if (vector != null) {
                Icon(vector, contentDescription = null, tint = Color.White, modifier = Modifier.size(17.dp))
            } else {
                Text(text, color = Color.White, fontSize = 14.sp, fontWeight = FontWeight.Bold)
            }
        }
    }
}

private val levelColors = mapOf(5 to Color(0xFF2FB452), 4 to Color(0xFF1FA8B0), 3 to Color(0xFF1F74F0), 2 to Color(0xFF5856D6), 1 to Color(0xFF9A4FD8))

private val levelDetails = mapOf(
    5 to "The first kanji, for everyday basics",
    4 to "Kanji of daily life and simple texts",
    3 to "Kanji for everyday reading and conversation",
    2 to "Kanji of newspapers, work and general writing",
    1 to "The full set for advanced reading",
)

private fun sessionTypeIcon(id: String): ExerciseIcon = when (id) {
    "smart" -> ExerciseIcon(Icons.Filled.AutoAwesome, color = Color(0xFF1F74F0))
    "writer" -> ExerciseIcon(Icons.Filled.Draw, color = Color(0xFFF28A00))
    "reader" -> ExerciseIcon(Icons.AutoMirrored.Filled.MenuBook, color = Color(0xFF1FA8B0))
    "listener" -> ExerciseIcon(Icons.Filled.Hearing, color = Color(0xFFEC3C6C))
    "five-way" -> ExerciseIcon(Icons.Filled.Shuffle, color = Color(0xFF9A4FD8))
    "rescue" -> ExerciseIcon(Icons.Filled.GpsFixed, color = Color(0xFFE9372A))
    else -> ExerciseIcon(Icons.Filled.Tune, color = Color(0xFF82828A))
}

private fun categoryIcon(category: String): ExerciseIcon = when (category) {
    "recognition" -> ExerciseIcon(Icons.Filled.Visibility, color = Color(0xFF5856D6))
    "reading" -> ExerciseIcon(Icons.AutoMirrored.Filled.MenuBook, color = Color(0xFF1FA8B0))
    "writing" -> ExerciseIcon(Icons.Filled.Draw, color = Color(0xFFF28A00))
    "listening" -> ExerciseIcon(Icons.Filled.Hearing, color = Color(0xFFEC3C6C))
    "vocabulary" -> ExerciseIcon(Icons.AutoMirrored.Filled.Chat, color = Color(0xFF2FB452))
    "structure" -> ExerciseIcon(Icons.Filled.GridView, color = Color(0xFF9C7A56))
    "recall" -> ExerciseIcon(Icons.Filled.Psychology, color = Color(0xFF9A4FD8))
    else -> ExerciseIcon(Icons.Filled.Tune, color = Color(0xFF82828A))
}

// Exercise Settings

/**
 * Everything that shapes automatic sessions, on one page: which session type Start Learning uses, its
 * length, its kinds and their weights, its exercises, how likes and dislikes count, and the settings of
 * every session.
 */
@Composable
private fun ExerciseSettings(state: AppState, loaded: ExercisesState, open: (String) -> Unit) {
    val activeId = loaded.profiles.activeProfileId

    WithSessionType(state, activeId) { editing ->
        val sessionType = editing.sessionType
        val choices = editing.detail.choices
        val scope = rememberCoroutineScope()
        var isConfirmingDelete by remember { mutableStateOf(false) }
        var values by remember(loaded.settings) { mutableStateOf(loaded.settings.values) }

        fun changeSetting(setting: SettingDescription, value: JsonElement) {
            scope.launch {
                state.attempt("Changing “${setting.title}”") { state.changeSetting(setting.group, setting.key, value) }?.let { values = it }
            }
        }

        fun changePreferences(vararg changes: Pair<String, Any?>) {
            scope.launch {
                state.attempt("Changing how likes and dislikes count") {
                    state.engine.send("exercises.preferences", arguments(*changes), SettingsValues.serializer())
                }?.let { values = it.values }
            }
        }

        Section("Session type", "Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own.") {
            OptionRow("Start Learning uses") {
                Menu("Start Learning uses", loaded.profiles.profiles.map { NamedChoice(it.id, it.name) }, activeId) { id ->
                    scope.launch {
                        state.attempt("Choosing the session type") {
                            state.engine.send("profile.activate", arguments("id" to id))
                            state.sessionTypesChanged()
                        }
                    }
                }
            }

            if (!editing.detail.isBuiltIn) {
                CommittedField("Name", sessionType.name) { name -> editing.save(sessionType.with("name", name), "Renaming the session type") }
            }

            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.End)) {
                QuietButton("Make a copy", onClick = {
                    scope.launch {
                        state.attempt("Copying the session type") {
                            val copied = state.engine.send("profile.copy", arguments("id" to activeId), SavedSessionType.serializer())
                            state.engine.send("profile.activate", arguments("id" to SessionType(copied.profile).id))
                            state.sessionTypesChanged()
                        }
                    }
                })

                if (!editing.detail.isBuiltIn) {
                    QuietButton("Delete", onClick = { isConfirmingDelete = true })
                }
            }
        }

        Section("Session") {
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
                minimum = 0,
                step = 10,
                format = { "$it%" },
            ) { share -> editing.save(sessionType.with("recallShare", share), "Changing recall from memory") }

            SwitchRow("Lean toward weak skills", "Moves the mix toward what you forget", sessionType.adaptsToWeakSkills) { leans ->
                editing.save(sessionType.with("adaptsToWeakSkills", leans), "Changing the mix")
            }

            LinkRow("Characters", "Which ones, in which order, and which skills", value = choices.source.firstOrNull { it.value == sessionType.source }?.label.orEmpty()) {
                open("characters")
            }
        }

        Section("Categories", "A category that is off never comes up in this session type. You can still practise it from the library.") {
            for (category in editing.detail.categories) {
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    categoryIcon(category.value).Tile()

                    Box(Modifier.weight(1f)) {
                        SwitchRow(category.label, category.description, sessionType.share(category.value) > 0) { isOn ->
                            val action = if (isOn) "Turning on ${category.label}" else "Turning off ${category.label}"
                            editing.save(sessionType.withShare(category.value, if (isOn) SHARE_WHEN_TURNED_ON else 0), action)
                        }
                    }
                }
            }
        }

        val weighted = editing.detail.categories.filter { sessionType.share(it.value) > 0 }

        if (weighted.isNotEmpty()) {
            Section("Selection weights", "How much of a session each category takes. The weights are relative; the percentage is the part of a session.") {
                for (category in weighted) {
                    ShareSlider(
                        title = category.label,
                        detail = "",
                        value = sessionType.share(category.value),
                        minimum = 5,
                        step = 5,
                        format = { share -> describeShare(sessionType, category.value, share) },
                    ) { share -> editing.save(sessionType.withShare(category.value, share), "Changing the weights") }
                }
            }
        }

        Section("Individual exercises", "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself.") {
            LinkRow("Exercises", "Each one on or off, how often it comes, and how many times at least", value = exercisesSummary(loaded, sessionType)) { open("exercises") }
        }

        val exerciseValues = values["exercises"] as? JsonObject
        val favorsLiked = (exerciseValues?.get("favorsLiked") as? JsonPrimitive)?.booleanOrNull ?: true
        val dislikedHandling = (exerciseValues?.get("dislikedHandling") as? JsonPrimitive)?.contentOrNull ?: "less"

        Section("Likes and dislikes", "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in.") {
            SwitchRow("Liked exercises come more often", "Exercises with a heart get a higher priority", favorsLiked) { isOn ->
                changePreferences("favorsLiked" to isOn)
            }

            OptionRow("Disliked exercises", "Exercises with a thumbs-down") {
                Menu("Disliked exercises", listOf(NamedChoice("less", "Come less often"), NamedChoice("exclude", "Never come automatically")), dislikedHandling) { handling ->
                    changePreferences("dislikedHandling" to handling)
                }
            }
        }

        for ((index, section) in loaded.learningSections.withIndex()) {
            SettingsSectionView(section, values, state, ::changeSetting)

            if (index == 0) {
                MutedText("This applies to every session, whichever its type.", fontSize = 13.sp)
            }
        }

        if (isConfirmingDelete) {
            AlertDialog(
                onDismissRequest = { isConfirmingDelete = false },
                title = { Text("Delete “${sessionType.name}”?") },
                text = { Text("Start Learning then uses another session type. Your progress is not affected.") },
                confirmButton = {
                    TextButton(onClick = {
                        isConfirmingDelete = false
                        scope.launch {
                            state.attempt("Deleting the session type") {
                                state.engine.send("profile.delete", arguments("id" to activeId), ProfilesState.serializer())
                                state.sessionTypesChanged()
                            }
                        }
                    }) { Text("Delete", color = Akarui.colors.missed) }
                },
                dismissButton = { TextButton(onClick = { isConfirmingDelete = false }) { Text("Cancel") } },
            )
        }
    }
}

/** A kind turned back on starts with a modest weight, which the learner can then move. */
private const val SHARE_WHEN_TURNED_ON = 15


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

private fun exercisesSummary(loaded: ExercisesState, sessionType: SessionType): String {
    val available = loaded.exercises.filter { it.suitsScript && it.canBeHeard }
    val used = available.count { sessionType.isEnabled(it.id) }

    return "$used of ${available.size} on"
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

/** A slider from its minimum to 100 that saves when it is let go, with its value beside the title. */
@Composable
private fun ShareSlider(title: String, detail: String, value: Int, minimum: Int = 0, step: Int, format: (Int) -> String, commit: (Int) -> Unit) {
    val sliderState = remember(value, minimum, step) { SliderState(value.toFloat(), (100 - minimum) / step - 1, minimum.toFloat()..100f) }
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
