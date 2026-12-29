package app.akarui.android.ui.exercises

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.NamedChoice
import app.akarui.android.protocol.ProfilesState
import app.akarui.android.protocol.SavedSessionType
import app.akarui.android.protocol.SessionType
import app.akarui.android.protocol.SettingDescription
import app.akarui.android.protocol.SettingsValues
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.settings.SettingsSectionView
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.contentOrNull
import kotlin.math.roundToInt

/** A kind turned back on starts with a modest weight, which the learner can then move. */
private const val SHARE_WHEN_TURNED_ON = 15

/**
 * Everything that shapes automatic sessions, on one page: which session type Start Learning uses, its
 * length, its kinds and their weights, its exercises, how likes and dislikes count, and the settings of
 * every session.
 */
@Composable
internal fun ExerciseSettingsPage(state: AppState, loaded: ExercisesState, open: (ExercisesSubpage) -> Unit) {
    WithSessionType(state, loaded.profiles.activeProfileId) { editing ->
        val scope = rememberCoroutineScope()
        var isConfirmingDelete by remember { mutableStateOf(false) }
        var values by remember(loaded.settings) { mutableStateOf(loaded.settings.values) }

        fun changeSetting(setting: SettingDescription, value: JsonElement) {
            scope.launch {
                state.attempt("Changing “${setting.title}”") { state.changeSetting(setting.group, setting.key, value) }?.let { values = it }
            }
        }

        fun changeLikingRules(change: Pair<String, Any?>) {
            scope.launch {
                state.attempt("Changing how likes and dislikes count") {
                    state.engine.send("exercises.preferences", arguments(change), SettingsValues.serializer())
                }?.let { state.applySettingsValues(it.values) }
            }
        }

        ActiveSessionTypeSection(state, loaded.profiles, editing, askToDelete = { isConfirmingDelete = true })
        SessionShapeSection(editing, openCharacters = { open(ExercisesSubpage.Characters) })
        CategoriesSection(editing)
        SelectionWeightsSection(editing)
        IndividualExercisesSection(loaded, editing.sessionType, openExercises = { open(ExercisesSubpage.ExerciseList) })
        LikesAndDislikesSection(LikingRules.from(values), ::changeLikingRules)
        EverySessionSections(state, loaded, values, ::changeSetting)

        if (isConfirmingDelete) {
            DeleteSessionTypeDialog(
                sessionTypeName = editing.sessionType.name,
                delete = {
                    isConfirmingDelete = false
                    scope.launch { deleteSessionType(state, loaded.profiles.activeProfileId) }
                },
                cancel = { isConfirmingDelete = false },
            )
        }
    }
}

/** Which session type Start Learning uses, its name (for the learner's own), and copying or deleting it. */
@Composable
private fun ActiveSessionTypeSection(state: AppState, profiles: ProfilesState, editing: SessionTypeEditing, askToDelete: () -> Unit) {
    val scope = rememberCoroutineScope()
    val sessionType = editing.sessionType
    val isTheLearnersOwn = !editing.detail.isBuiltIn

    SettingsGroup("Session type", "Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own.") {
        OptionRow("Start Learning uses") {
            ChoiceMenu(
                "Start Learning uses", profiles.profiles.map { NamedChoice(it.id, it.name) },
                profiles.activeProfileId, icon = { sessionTypeIcon(it).Tile() },
            ) { id ->
                scope.launch { activateSessionType(state, id) }
            }
        }

        if (isTheLearnersOwn) {
            CommittedTextField("Name", sessionType.name) { name -> editing.save(sessionType.with("name", name), "Renaming the session type") }
        }

        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.End)) {
            QuietButton("Make a copy", onClick = { scope.launch { copySessionType(state, profiles.activeProfileId) } })

            if (isTheLearnersOwn) {
                QuietButton("Delete", onClick = askToDelete)
            }
        }
    }
}

/** How long a session is, how hard, how much is recalled from memory, and which characters it takes. */
@Composable
private fun SessionShapeSection(editing: SessionTypeEditing, openCharacters: () -> Unit) {
    val sessionType = editing.sessionType
    val choices = editing.detail.choices
    val sourceLabel = choices.source.firstOrNull { it.value == sessionType.source }?.label.orEmpty()

    SettingsGroup("Session") {
        OptionRow("Questions") {
            NumberStepper("Questions", sessionType.questionCount, 5..100, step = 5, format = { it.toString() }) { count ->
                editing.save(sessionType.with("questionCount", count), "Changing the length")
            }
        }

        OptionRow("Difficulty") {
            ChoiceMenu("Difficulty", choices.difficulty, sessionType.difficulty) { difficulty ->
                editing.save(sessionType.with("difficulty", difficulty), "Changing the difficulty")
            }
        }

        PercentSlider(
            title = "Recall from memory",
            detail = "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
            value = sessionType.recallShare,
            recommended = editing.detail.recommended.recallShare,
            minimum = 0,
            step = 10,
            format = { "$it%" },
        ) { share -> editing.save(sessionType.with("recallShare", share), "Changing recall from memory") }

        SwitchRow("Lean toward weak skills", "Moves the mix toward what you forget", sessionType.adaptsToWeakSkills) { leans ->
            editing.save(sessionType.with("adaptsToWeakSkills", leans), "Changing the mix")
        }

        LinkRow("Characters", "Which ones, in which order, and which skills", value = sourceLabel, open = openCharacters)
    }
}

/** Each kind of exercise on or off for this session type. */
@Composable
private fun CategoriesSection(editing: SessionTypeEditing) {
    val sessionType = editing.sessionType

    SettingsGroup("Categories", "A category that is off never comes up in this session type. You can still practise it from the library.") {
        for (category in editing.detail.categories) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                categoryIcon(category.value).Tile()

                Box(Modifier.weight(1f)) {
                    SwitchRow(category.label, category.description, sessionType.share(category.value) > 0) { isOn ->
                        val action = if (isOn) "Turning on ${category.label}" else "Turning off ${category.label}"
                        val share = if (isOn) SHARE_WHEN_TURNED_ON else 0
                        editing.save(sessionType.withShare(category.value, share), action)
                    }
                }
            }
        }
    }
}

/** How much of a session each kind that is on takes; shown only when at least one is on. */
@Composable
private fun SelectionWeightsSection(editing: SessionTypeEditing) {
    val sessionType = editing.sessionType
    val categoriesThatAreOn = editing.detail.categories.filter { sessionType.share(it.value) > 0 }

    if (categoriesThatAreOn.isEmpty()) {
        return
    }

    SettingsGroup("Selection weights", "How much of a session each category takes. The weights are relative; the percentage is the part of a session.") {
        for (category in categoriesThatAreOn) {
            PercentSlider(
                title = category.label,
                detail = "",
                value = sessionType.share(category.value),
                recommended = editing.detail.recommended.categoryShares.getValue(category.value),
                minimum = 5,
                step = 5,
                format = { share -> partOfSession(sessionType, category.value, share) },
            ) { share -> editing.save(sessionType.withShare(category.value, share), "Changing the weights") }
        }
    }
}

/** A link to every exercise of the session type, with how many of them are on. */
@Composable
private fun IndividualExercisesSection(loaded: ExercisesState, sessionType: SessionType, openExercises: () -> Unit) {
    SettingsGroup("Individual exercises", "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself.") {
        LinkRow("Exercises", "Each one on or off, how often it comes, and how many times at least", value = exercisesOnSummary(loaded, sessionType), open = openExercises)
    }
}

/** How likes and dislikes count, as the engine keeps them in the "exercises" settings group. */
private data class LikingRules(val likedComeMoreOften: Boolean, val dislikedHandling: String) {
    companion object {
        fun from(values: JsonObject): LikingRules {
            val exerciseValues = values["exercises"] as? JsonObject
            val favorsLiked = (exerciseValues?.get("favorsLiked") as? JsonPrimitive)?.booleanOrNull ?: true
            val dislikedHandling = (exerciseValues?.get("dislikedHandling") as? JsonPrimitive)?.contentOrNull ?: "less"

            return LikingRules(favorsLiked, dislikedHandling)
        }
    }
}

/** Whether liked exercises come more often, and whether disliked ones come less often or never. */
@Composable
private fun LikesAndDislikesSection(rules: LikingRules, changeLikingRules: (Pair<String, Any?>) -> Unit) {
    val dislikedChoices = listOf(NamedChoice("less", "Come less often"), NamedChoice("exclude", "Never come automatically"))

    SettingsGroup("Likes and dislikes", "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in.") {
        SwitchRow("Liked exercises come more often", "Exercises with a heart get a higher priority", rules.likedComeMoreOften) { isOn ->
            changeLikingRules("favorsLiked" to isOn)
        }

        OptionRow("Disliked exercises", "Exercises with a thumbs-down") {
            ChoiceMenu("Disliked exercises", dislikedChoices, rules.dislikedHandling) { handling ->
                changeLikingRules("dislikedHandling" to handling)
            }
        }
    }
}

/** The Settings page's learning sections, which apply to every session type alike. */
@Composable
private fun EverySessionSections(state: AppState, loaded: ExercisesState, values: JsonObject, changeSetting: (SettingDescription, JsonElement) -> Unit) {
    for ((index, section) in loaded.learningSections.withIndex()) {
        SettingsSectionView(section, values, state, changeSetting)

        if (index == 0) {
            MutedText("This applies to every session, whichever its type.", fontSize = 13.sp)
        }
    }
}

/** Asks before deleting the learner's own session type. */
@Composable
private fun DeleteSessionTypeDialog(sessionTypeName: String, delete: () -> Unit, cancel: () -> Unit) {
    AlertDialog(
        onDismissRequest = cancel,
        title = { Text("Delete “$sessionTypeName”?") },
        text = { Text("Start Learning then uses another session type. Your progress is not affected.") },
        confirmButton = { TextButton(onClick = delete) { Text("Delete", color = Akarui.colors.missed) } },
        dismissButton = { TextButton(onClick = cancel) { Text("Cancel") } },
    )
}

// Engine requests about session types

private suspend fun activateSessionType(state: AppState, sessionTypeId: String) {
    state.attempt("Choosing the session type") {
        state.engine.send("profile.activate", arguments("id" to sessionTypeId))
        state.sessionTypesChanged()
    }
}

/** Copies a session type and makes the copy the one Start Learning uses, ready to change. */
private suspend fun copySessionType(state: AppState, sessionTypeId: String) {
    state.attempt("Copying the session type") {
        val copied = state.engine.send("profile.copy", arguments("id" to sessionTypeId), SavedSessionType.serializer())
        state.engine.send("profile.activate", arguments("id" to SessionType(copied.profile).id))
        state.sessionTypesChanged()
    }
}

private suspend fun deleteSessionType(state: AppState, sessionTypeId: String) {
    state.attempt("Deleting the session type") {
        state.engine.send("profile.delete", arguments("id" to sessionTypeId), ProfilesState.serializer())
        state.sessionTypesChanged()
    }
}

// Summaries

/** "12 of 30 on": how many exercises the session type uses, of those this device can ask. */
private fun exercisesOnSummary(loaded: ExercisesState, sessionType: SessionType): String {
    val askable = loaded.exercises.filter { it.suitsScript && it.canBeHeard }
    val used = askable.count { sessionType.isEnabled(it.id) }

    return "$used of ${askable.size} on"
}

/** How much of a session a category takes, as a percentage, if its weight were [share]. */
private fun partOfSession(sessionType: SessionType, category: String, share: Int): String {
    val totalWeight = sessionType.totalShare - sessionType.share(category) + share

    if (totalWeight <= 0) {
        return "0%"
    }

    return "${(share * 100.0 / totalWeight).roundToInt()}%"
}
