package app.akarui.android.ui.exercises

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.ui.Alignment
import androidx.compose.ui.unit.dp
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Tune
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.ExerciseInfo
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui

/** Which characters a session takes, in which order, and what is practised about them. */
@Composable
internal fun SessionCharactersPage(editing: SessionTypeEditing) {
    val sessionType = editing.sessionType
    val choices = editing.detail.choices

    OptionRow("Take them from") {
        ChoiceMenu("Take them from", choices.source, sessionType.source) { source ->
            editing.save(sessionType.with("source", source), "Changing where characters come from")
        }
    }

    if (sessionType.source == "custom") {
        CommittedTextField("Kanji", sessionType.customSymbols, placeholder = "Type or paste kanji") { symbols ->
            editing.save(sessionType.with("customSymbols", symbols), "Changing your list of kanji")
        }
    }

    OptionRow("Order of new ones") {
        ChoiceMenu("Order of new ones", choices.order, sessionType.order) { order ->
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

    SettingsGroup("Skills", "What is practised about each character. At least one stays on.") {
        SkillChips(editing.detail.skills, sessionType.enabledSkills) { skills -> editing.save(sessionType.withSkills(skills), "Changing the skills") }
    }
}

/** Every exercise of the session type, by kind: one line each, its options behind a button beside it. */
@Composable
internal fun SessionExercisesPage(loaded: ExercisesState, editing: SessionTypeEditing) {
    for (category in editing.detail.categories) {
        val exercises = loaded.exercises(category.value)

        if (exercises.isEmpty()) {
            continue
        }

        val isLeftOutOfTheMix = editing.sessionType.share(category.value) == 0
        val footer = if (isLeftOutOfTheMix) "${category.label} is at 0 in the mix, so these are not asked." else ""

        SettingsGroup(category.label, footer) {
            for ((index, exercise) in exercises.withIndex()) {
                if (index > 0) ExerciseDivider()
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    ExerciseIcon(exerciseGlyph(exercise.id)).Tile()
                    SessionExerciseRow(exercise, editing)
                }
            }
        }
    }
}

/**
 * One exercise: on or off, and, behind a button, how often and how many times at least. What differs
 * from the usual shows under its name.
 */
@Composable
private fun SessionExerciseRow(exercise: ExerciseInfo, editing: SessionTypeEditing) {
    val sessionType = editing.sessionType
    val isOn = sessionType.isEnabled(exercise.id) && exercise.canBeHeard
    var isShowingOptions by remember { mutableStateOf(false) }

    OptionRow(exercise.name, sessionExerciseDetail(exercise, editing, isOn)) {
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
        ExerciseOptionsDialog(exercise, editing, close = { isShowingOptions = false })
    }
}

/**
 * The line under an exercise's name: what it trains, then how often it comes and how many times it is
 * always asked, when those differ from the usual. An exercise the device cannot speak says so instead.
 */
private fun sessionExerciseDetail(exercise: ExerciseInfo, editing: SessionTypeEditing, isOn: Boolean): String {
    if (!exercise.canBeHeard) {
        return NEEDS_JAPANESE_VOICE
    }

    val sessionType = editing.sessionType
    val frequency = sessionType.frequency(exercise.id)
    val unusualFrequency = if (isOn && frequency != "normal") editing.detail.choices.frequency.firstOrNull { it.value == frequency }?.label else null
    val exactCount = sessionType.exactCount(exercise.id)
    val alwaysIncluded = if (isOn && exactCount > 0) "always $exactCount×" else null

    return listOfNotNull(exercise.trains.ifEmpty { null }, unusualFrequency, alwaysIncluded).joinToString(" · ")
}

/** How often an exercise comes in this session type, and how many times every session asks it at least. */
@Composable
private fun ExerciseOptionsDialog(exercise: ExerciseInfo, editing: SessionTypeEditing, close: () -> Unit) {
    val sessionType = editing.sessionType
    val action = "Changing how often “${exercise.name}” comes"

    AlertDialog(
        onDismissRequest = close,
        title = { Text(exercise.name) },
        text = {
            Column {
                OptionRow("How often") {
                    ChoiceMenu("How often", editing.detail.choices.frequency, sessionType.frequency(exercise.id)) { frequency ->
                        editing.save(sessionType.withFrequency(exercise.id, frequency), action)
                    }
                }

                OptionRow("Always include") {
                    NumberStepper("Always include", sessionType.exactCount(exercise.id), 0..50, step = 1, format = { if (it == 0) "No" else "$it×" }) { count ->
                        editing.save(sessionType.withExactCount(exercise.id, count), action)
                    }
                }

                MutedText("Every session asks it at least that many times, whatever the mix.", fontSize = 13.sp)
            }
        },
        confirmButton = { TextButton(onClick = close) { Text("Done") } },
    )
}
