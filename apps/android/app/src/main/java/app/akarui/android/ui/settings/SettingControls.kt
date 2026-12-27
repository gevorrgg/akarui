package app.akarui.android.ui.settings

import android.content.ActivityNotFoundException
import android.content.Intent
import android.provider.Settings
import androidx.compose.foundation.background
import androidx.compose.foundation.border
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
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Checkbox
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.HorizontalDivider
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
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import app.akarui.android.protocol.SettingControl
import app.akarui.android.protocol.SettingDescription
import app.akarui.android.protocol.SettingsSection
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.components.SliderRecommendation
import app.akarui.android.ui.theme.Akarui
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.boolean
import kotlinx.serialization.json.double
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlin.math.roundToInt

// The engine describes each setting and the kind of control it takes; these draw the controls.

/** Controls too wide to stand beside the title; they go below it. */
private val ControlsBelowTheTitle = setOf("multiple-choice", "palette", "slider")

/** One section of engine settings: its title, what it is for, and a row per setting. */
@Composable
internal fun SettingsSectionView(section: SettingsSection, values: JsonObject, state: AppState, change: (SettingDescription, JsonElement) -> Unit) {
    Column(Modifier.padding(top = 12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        if (section.title.isNotEmpty()) {
            Heading(section.title)
        }

        if (section.explanation.isNotEmpty()) {
            MutedText(section.explanation, fontSize = 13.sp)
        }

        for (setting in section.settings) {
            val value = values.getValue(setting.group).jsonObject.getValue(setting.key)
            SettingRow(setting, value, state) { newValue -> change(setting, newValue) }
        }
    }
}

/** A setting's title and description, with its control beside them or, for wide controls, below. */
@Composable
private fun SettingRow(setting: SettingDescription, value: JsonElement, state: AppState, change: (JsonElement) -> Unit) {
    val controlGoesBelow = setting.control.type in ControlsBelowTheTitle

    Column(Modifier.fillMaxWidth().heightIn(min = Akarui.appearance.rowHeight).padding(vertical = 6.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(setting.title, color = Akarui.colors.ink)

                if (setting.description.isNotEmpty()) {
                    MutedText(setting.description, fontSize = 13.sp)
                }
            }

            if (!controlGoesBelow) {
                SettingControlView(setting, value, state, change)
            }
        }

        if (controlGoesBelow) {
            SettingControlView(setting, value, state, change)
        }
    }
}

/** The control the engine asks for: a switch, a menu, check boxes, a slider, a voice menu or colour swatches. */
@Composable
private fun SettingControlView(setting: SettingDescription, value: JsonElement, state: AppState, change: (JsonElement) -> Unit) {
    when (setting.control.type) {
        "toggle" -> Switch(checked = value.jsonPrimitive.boolean, onCheckedChange = { change(JsonPrimitive(it)) })
        "choice" -> ChoiceMenuControl(setting.control, value, change)
        "multiple-choice" -> CheckboxListControl(setting.control, value, change)
        "slider" -> SliderControl(setting, value, change)
        "voice" -> VoiceMenu(state, setting.control.choices.orEmpty(), value, change)
        "palette" -> PaletteSwatches(state, value, change)
        else -> MutedText("Unknown control ${setting.control.type}")
    }
}

/** The chosen label as a link-coloured menu button, the choices in a menu. */
@Composable
private fun ChoiceMenuControl(control: SettingControl, value: JsonElement, change: (JsonElement) -> Unit) {
    var isOpen by remember { mutableStateOf(false) }
    val choices = control.choices.orEmpty()
    val chosenLabel = choices.firstOrNull { it.value == value }?.label ?: value.toString()

    Box {
        MenuButtonText(chosenLabel, open = { isOpen = true })

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            for (choice in choices) {
                DropdownMenuItem(text = { Text(choice.label) }, onClick = {
                    isOpen = false
                    change(choice.value)
                })
            }
        }
    }
}

/** Check boxes; at least one stays checked where the setting needs one (levels, kana groups). */
@Composable
private fun CheckboxListControl(control: SettingControl, value: JsonElement, change: (JsonElement) -> Unit) {
    val choices = control.choices.orEmpty()
    val chosen = value.jsonArray.toSet()
    val needsOne = control.atLeastOne == true

    Column {
        for (choice in choices) {
            val isChosen = choice.value in chosen
            val isTheLastOneChecked = isChosen && chosen.size == 1

            Row(verticalAlignment = Alignment.CenterVertically) {
                Checkbox(
                    checked = isChosen,
                    enabled = !(needsOne && isTheLastOneChecked),
                    onCheckedChange = { isChecked ->
                        // Kept in the engine's order of the choices.
                        val newChoices = choices.filter { other -> if (other.value == choice.value) isChecked else other.value in chosen }
                        change(JsonArray(newChoices.map { it.value }))
                    },
                )
                Text(choice.label, color = Akarui.colors.ink)
            }
        }
    }
}

/** A slider in the engine's steps that saves when let go, its value beside it in the engine's format. */
@Composable
private fun SliderControl(setting: SettingDescription, value: JsonElement, change: (JsonElement) -> Unit) {
    val control = setting.control
    val minimum = control.minimum ?: 0.0
    val maximum = control.maximum ?: 100.0
    val step = control.step ?: 1.0
    // A Material slider counts the stops between its ends, not the steps.
    val stopsBetweenEnds = (((maximum - minimum) / step).roundToInt() - 1).coerceAtLeast(0)
    val sliderState = remember(value, minimum, maximum, stopsBetweenEnds) {
        SliderState(value.jsonPrimitive.double.toFloat(), stopsBetweenEnds, minimum.toFloat()..maximum.toFloat())
    }

    Row(verticalAlignment = Alignment.CenterVertically) {
        Slider(
            state = sliderState,
            onValueChange = { sliderState.value = it },
            onValueChangeFinished = {
                // Convert the thumb's Float back to an engine stop (0.97f itself exceeds 0.97).
                val stop = ((sliderState.value - minimum) / step).roundToInt()
                val chosen = (minimum + stop * step).coerceIn(minimum, maximum)
                change(if (control.format == "count") JsonPrimitive(chosen.roundToInt()) else JsonPrimitive(chosen))
            },
            modifier = Modifier.weight(1f).semantics { contentDescription = setting.title },
        )
        Text(formatSliderValue(sliderState.value.toDouble(), control.format), Modifier.padding(start = 12.dp), color = Akarui.colors.ink)
    }

    control.recommended?.let { recommended ->
        SliderRecommendation(formatSliderValue(recommended, control.format)) {
            change(if (control.format == "count") JsonPrimitive(recommended.roundToInt()) else JsonPrimitive(recommended))
        }
    }
}

/** "80%" for a percent, "1.2×" for a speed, otherwise a whole number. */
private fun formatSliderValue(value: Double, format: String?): String = when (format) {
    "percent" -> "${Math.round(value * 100)}%"
    "speed" -> String.format("%.1f×", value)
    else -> Math.round(value).toString()
}

/**
 * The app's own natural voices that this build has (female and male, as the engine names them), then the
 * phone's Japanese voices; without any, a button that opens the system's speech settings to add one.
 */
@Composable
private fun VoiceMenu(state: AppState, recordedVoices: List<Choice>, value: JsonElement, change: (JsonElement) -> Unit) {
    val context = LocalContext.current

    if (!state.speech.isAvailable) {
        QuietButton("Add a Japanese voice", onClick = {
            try {
                context.startActivity(Intent("com.android.settings.TTS_SETTINGS").addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
            } catch (_: ActivityNotFoundException) {
                // Some device vendors expose text-to-speech only inside their accessibility settings.
                context.startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
            }
        })
        return
    }

    var isOpen by remember { mutableStateOf(false) }
    val chosenName = value.jsonPrimitive.content
    val recordedVoicesInThisBuild = recordedVoices.filter { voice -> voice.value.jsonPrimitive.content in state.speech.recordedVoiceNames }
    // Without the speech pack, the default value means the phone's best voice.
    val defaultChoices = recordedVoicesInThisBuild.ifEmpty {
        recordedVoices.take(1).map { voice -> Choice(voice.value, "Best on this phone") }
    }
    val installedVoices = state.speech.voiceNames
    // A synced desktop voice or a removed device voice falls back locally. Leave the synced value alone.
    val chosenLabel = defaultChoices.firstOrNull { voice -> voice.value.jsonPrimitive.content == chosenName }?.label
        ?: chosenName.takeIf { it in installedVoices }
        ?: "Best on this phone"

    Box {
        MenuButtonText(chosenLabel, open = { isOpen = true })

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            for (voice in defaultChoices) {
                DropdownMenuItem(text = { Text(voice.label) }, onClick = {
                    isOpen = false
                    change(voice.value)
                })
            }

            if (defaultChoices.isNotEmpty() && installedVoices.isNotEmpty()) {
                HorizontalDivider()
            }

            for (name in installedVoices) {
                DropdownMenuItem(text = { Text(name) }, onClick = {
                    isOpen = false
                    change(JsonPrimitive(name))
                })
            }
        }
    }
}

/** "Label ▾" in the accent colour, opening its menu when tapped. */
@Composable
private fun MenuButtonText(label: String, open: () -> Unit) {
    Text("$label ▾", color = Akarui.colors.accent, modifier = Modifier.clickable(onClick = open).padding(8.dp))
}

/** A round swatch of each palette's accent, in the current light or dark look; the chosen one is ringed. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun PaletteSwatches(state: AppState, value: JsonElement, change: (JsonElement) -> Unit) {
    val chosenPalette = value.jsonPrimitive.content
    val isDark = Akarui.colors.isDark

    FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        for (paletteName in state.tokens.paletteNames) {
            val accent = state.tokens.colors(paletteName, isDark).accent
            val ringColor = if (paletteName == chosenPalette) Akarui.colors.ink else Color.Transparent

            Box(
                Modifier
                    .size(36.dp)
                    .border(3.dp, ringColor, CircleShape)
                    .padding(4.dp)
                    .background(accent, CircleShape)
                    .clickable { change(JsonPrimitive(paletteName)) }
                    .semantics { contentDescription = "$paletteName colours" },
            )
        }
    }
}
