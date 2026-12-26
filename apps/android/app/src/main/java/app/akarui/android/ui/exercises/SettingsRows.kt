package app.akarui.android.ui.exercises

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
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.Remove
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
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.NamedChoice
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.SliderRecommendation
import app.akarui.android.ui.theme.Akarui
import kotlin.math.roundToInt

// Rows and controls in the look of the Settings page. Every change is reported at once to the caller,
// which saves it.

/** A group of rows under a heading, with a grey note below it when there is one. */
@Composable
internal fun SettingsGroup(title: String, footer: String = "", content: @Composable () -> Unit) {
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

/** A setting's title and description on the left, its control on the right. */
@Composable
internal fun OptionRow(title: String, detail: String = "", control: @Composable () -> Unit) {
    Row(
        Modifier.fillMaxWidth().heightIn(min = Akarui.appearance.rowHeight).padding(vertical = 4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        TitleAndDetail(title, detail, Modifier.weight(1f))
        control()
    }
}

/** A setting that is on or off. */
@Composable
internal fun SwitchRow(title: String, detail: String, isOn: Boolean, enabled: Boolean = true, change: (Boolean) -> Unit) {
    OptionRow(title, detail) {
        Switch(checked = isOn, onCheckedChange = change, enabled = enabled, modifier = Modifier.semantics { contentDescription = title })
    }
}

/** The chosen label as a link-coloured menu button, the choices in a menu, as on the Settings page. */
@Composable
internal fun ChoiceMenu(title: String, choices: List<NamedChoice>, value: String, choose: (String) -> Unit) {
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
                    text = { TitleAndDetail(choice.label, choice.description, titleColor = Color.Unspecified) },
                    onClick = {
                        isOpen = false

                        if (choice.value != value) {
                            choose(choice.value)
                        }
                    },
                )
            }
        }
    }
}

/** − value +, each press saved; the buttons stop at the ends of [range]. */
@Composable
internal fun NumberStepper(title: String, value: Int, range: IntRange, step: Int, format: (Int) -> String, change: (Int) -> Unit) {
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
internal fun PercentSlider(
    title: String,
    detail: String,
    value: Int,
    recommended: Int,
    minimum: Int = 0,
    step: Int,
    format: (Int) -> String,
    commit: (Int) -> Unit,
) {
    // A Material slider counts the stops between its ends, not the steps.
    val stopsBetweenEnds = (100 - minimum) / step - 1
    val sliderState = remember(value, minimum, step) { SliderState(value.toFloat(), stopsBetweenEnds, minimum.toFloat()..100f) }
    val shownValue = sliderState.value.roundToInt()

    Column(Modifier.fillMaxWidth().padding(vertical = 4.dp)) {
        OptionRow(title, detail) {
            Text(format(shownValue), color = Akarui.colors.ink, modifier = Modifier.padding(start = 12.dp))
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
        // The original weights already add up to 100. Only the learner's current mix needs scaling.
        SliderRecommendation(if (recommended < minimum) "$recommended% (off)" else "$recommended%") {
            if (value != recommended) commit(recommended)
        }
    }
}

/**
 * A text field that saves when the learner presses Done or leaves it, not on every key. An empty field
 * goes back to the saved text.
 */
@Composable
internal fun CommittedTextField(label: String, text: String, placeholder: String = "", commit: (String) -> Unit) {
    var draft by remember(text) { mutableStateOf(text) }
    var hadFocus by remember { mutableStateOf(false) }
    val focusManager = LocalFocusManager.current

    fun finishEditing() {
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
                val focusWasLost = hadFocus && !focus.isFocused

                if (focusWasLost) {
                    finishEditing()
                }

                hadFocus = focus.isFocused
            },
    )
}

/** Chips that turn skills on and off; the last one stays on, since a session needs one. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun SkillChips(skills: List<NamedChoice>, chosen: List<String>, change: (List<String>) -> Unit) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        for (skill in skills) {
            val isChosen = skill.value in chosen
            val isTheLastOneOn = isChosen && chosen.size == 1

            FilterChip(
                selected = isChosen,
                enabled = !isTheLastOneOn,
                onClick = { change(skillsWithToggled(skills, chosen, skill.value)) },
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

/** The chosen skills with [toggled] turned on or off, kept in the engine's order of [skills]. */
private fun skillsWithToggled(skills: List<NamedChoice>, chosen: List<String>, toggled: String): List<String> =
    skills.map { it.value }.filter { skill -> if (skill == toggled) skill !in chosen else skill in chosen }
