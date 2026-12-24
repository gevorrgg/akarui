package app.akarui.android.ui.settings

import android.content.Intent
import android.net.Uri
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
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
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderState
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.BuildConfig
import app.akarui.android.protocol.BackupExport
import app.akarui.android.protocol.BackupInspection
import app.akarui.android.protocol.EngineJson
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
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.boolean
import kotlinx.serialization.json.double
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import java.io.IOException

/**
 * The app's own settings (appearance and sound), then the learner's data (backups, sync and
 * erasing) and the version. What sessions ask and how is on the Exercises page, not here. Each
 * control changes the setting at once; nothing is decorative.
 */
@Composable
fun SettingsScreen(state: AppState) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val settingsPage = rememberLoaded(progressVersion) { state.engine.send("settings", arguments(), SettingsState.serializer()) }

    ShowLoaded(settingsPage.value) { page ->
        SettingsPage(state, page)
    }
}

@Composable
private fun SettingsPage(state: AppState, page: SettingsState) {
    var values by remember(page) { mutableStateOf(page.values) }
    val scope = rememberCoroutineScope()

    fun change(setting: SettingDescription, value: JsonElement) {
        scope.launch {
            state.attempt("Changing “${setting.title}”") { state.changeSetting(setting.group, setting.key, value) }?.let { values = it }
        }
    }

    Page {
        for (section in page.sections.filterNot { it.isForLearning }) {
            SettingsSectionView(section, values, state, ::change)
        }

        DataSection(state)
        AboutSection()
    }
}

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

@Composable
private fun SettingRow(setting: SettingDescription, value: JsonElement, state: AppState, change: (JsonElement) -> Unit) {
    val isWide = setting.control.type in setOf("multiple-choice", "palette", "slider")

    Column(Modifier.fillMaxWidth().heightIn(min = Akarui.appearance.rowHeight).padding(vertical = 6.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(setting.title, color = Akarui.colors.ink)

                if (setting.description.isNotEmpty()) {
                    MutedText(setting.description, fontSize = 13.sp)
                }
            }

            if (!isWide) {
                Control(setting, value, state, change)
            }
        }

        if (isWide) {
            Control(setting, value, state, change)
        }
    }
}

@Composable
private fun Control(setting: SettingDescription, value: JsonElement, state: AppState, change: (JsonElement) -> Unit) {
    when (setting.control.type) {
        "toggle" -> Switch(checked = value.jsonPrimitive.boolean, onCheckedChange = { change(JsonPrimitive(it)) })
        "choice" -> SingleChoice(setting, value, change)
        "multiple-choice" -> MultipleChoice(setting, value, change)
        "slider" -> SliderControl(setting, value, change)
        "voice" -> VoiceChoice(state, value, change)
        "palette" -> PaletteChoice(state, value, change)
        else -> MutedText("Unknown control ${setting.control.type}")
    }
}

@Composable
private fun SingleChoice(setting: SettingDescription, value: JsonElement, change: (JsonElement) -> Unit) {
    var isOpen by remember { mutableStateOf(false) }
    val choices = setting.control.choices.orEmpty()
    val chosenLabel = choices.firstOrNull { it.value == value }?.label ?: value.toString()

    Box {
        Text(
            "$chosenLabel ▾",
            color = Akarui.colors.accent,
            modifier = Modifier.clickable { isOpen = true }.padding(8.dp),
        )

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
private fun MultipleChoice(setting: SettingDescription, value: JsonElement, change: (JsonElement) -> Unit) {
    val chosen = value.jsonArray.toSet()
    val needsOne = setting.control.atLeastOne == true

    Column {
        for (choice in setting.control.choices.orEmpty()) {
            val isChosen = choice.value in chosen
            val isLastChosen = isChosen && chosen.size == 1

            Row(verticalAlignment = Alignment.CenterVertically) {
                Checkbox(
                    checked = isChosen,
                    enabled = !(needsOne && isLastChosen),
                    onCheckedChange = { isChecked ->
                        val newChoices = setting.control.choices.orEmpty().filter { other ->
                            if (other.value == choice.value) isChecked else other.value in chosen
                        }
                        change(JsonArray(newChoices.map { it.value }))
                    },
                )
                Text(choice.label, color = Akarui.colors.ink)
            }
        }
    }
}

@Composable
private fun SliderControl(setting: SettingDescription, value: JsonElement, change: (JsonElement) -> Unit) {
    val control = setting.control
    val minimum = (control.minimum ?: 0.0).toFloat()
    val maximum = (control.maximum ?: 100.0).toFloat()
    val step = (control.step ?: 1.0).toFloat()
    val stepCount = (((maximum - minimum) / step).toInt() - 1).coerceAtLeast(0)
    val sliderState = remember(value, minimum, maximum, stepCount) {
        SliderState(value.jsonPrimitive.double.toFloat(), stepCount, minimum..maximum)
    }

    Row(verticalAlignment = Alignment.CenterVertically) {
        Slider(
            state = sliderState,
            onValueChange = { sliderState.value = it },
            onValueChangeFinished = {
                val isWholeNumber = step >= 1f
                val chosen = sliderState.value
                change(if (isWholeNumber) JsonPrimitive(chosen.toInt()) else JsonPrimitive(chosen.toDouble()))
            },
            modifier = Modifier.weight(1f),
        )
        Text(formatSliderValue(sliderState.value.toDouble(), control.format), Modifier.padding(start = 12.dp), color = Akarui.colors.ink)
    }
}

private fun formatSliderValue(value: Double, format: String?): String = when (format) {
    "percent" -> "${Math.round(value * 100)}%"
    "speed" -> String.format("%.1f×", value)
    else -> Math.round(value).toString()
}

/** The phone's Japanese voices. Without one, how to add it. */
@Composable
private fun VoiceChoice(state: AppState, value: JsonElement, change: (JsonElement) -> Unit) {
    val context = LocalContext.current

    if (!state.speech.isAvailable) {
        QuietButton("Add a Japanese voice", onClick = {
            context.startActivity(Intent("com.android.settings.TTS_SETTINGS").addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        })
        return
    }

    var isOpen by remember { mutableStateOf(false) }
    val chosenName = value.jsonPrimitive.content.ifEmpty { "Default" }

    Box {
        Text("$chosenName ▾", color = Akarui.colors.accent, modifier = Modifier.clickable { isOpen = true }.padding(8.dp))

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            DropdownMenuItem(text = { Text("Default") }, onClick = {
                isOpen = false
                change(JsonPrimitive(""))
            })

            for (name in state.speech.voiceNames) {
                DropdownMenuItem(text = { Text(name) }, onClick = {
                    isOpen = false
                    change(JsonPrimitive(name))
                })
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun PaletteChoice(state: AppState, value: JsonElement, change: (JsonElement) -> Unit) {
    val chosenPalette = value.jsonPrimitive.content
    val isDark = Akarui.colors.isDark

    FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        for (paletteName in state.tokens.paletteNames) {
            val accent = state.tokens.colors(paletteName, isDark).accent
            val isChosen = paletteName == chosenPalette
            val ring = if (isChosen) Akarui.colors.ink else androidx.compose.ui.graphics.Color.Transparent

            Box(
                Modifier
                    .size(36.dp)
                    .border(3.dp, ring, CircleShape)
                    .padding(4.dp)
                    .background(accent, CircleShape)
                    .clickable { change(JsonPrimitive(paletteName)) }
                    .semantics { contentDescription = "$paletteName colours" },
            )
        }
    }
}

/** Backups as files the learner keeps; sync through a shared folder; and erasing everything. */
@Composable
private fun DataSection(state: AppState) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var message by remember { mutableStateOf<String?>(null) }
    var pendingRestore by remember { mutableStateOf<Pair<String, BackupInspection>?>(null) }
    var isConfirmingErase by remember { mutableStateOf(false) }
    var exportText by remember { mutableStateOf("") }

    val exportLauncher = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/json")) { address: Uri? ->
        address ?: return@rememberLauncherForActivityResult
        message = try {
            val stream = context.contentResolver.openOutputStream(address, "wt") ?: throw IOException("The file could not be opened.")
            stream.bufferedWriter().use { it.write(exportText) }
            "Backup saved."
        } catch (error: Exception) {
            "The backup could not be saved: ${error.message}"
        }
    }

    val restoreLauncher = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { address: Uri? ->
        address ?: return@rememberLauncherForActivityResult
        scope.launch {
            try {
                val text = (context.contentResolver.openInputStream(address) ?: throw IOException("The file could not be opened."))
                    .bufferedReader().use { it.readText() }
                val inspection = state.engine.send("backup.inspect", arguments("text" to text), BackupInspection.serializer())
                pendingRestore = text to inspection
            } catch (error: Exception) {
                message = "This file cannot be restored: ${error.message}"
            }
        }
    }

    val folderLauncher = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocumentTree()) { address: Uri? ->
        address ?: return@rememberLauncherForActivityResult
        val keepsAccess = Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_GRANT_WRITE_URI_PERMISSION
        context.contentResolver.takePersistableUriPermission(address, keepsAccess)
        state.preferences.syncFolder = address.toString()
        state.preferences.lastSyncedAt = null
        scope.launch {
            message = try {
                describeSync(state.syncIfConfigured())
            } catch (error: Exception) {
                "Sync failed: ${error.message}"
            }
        }
    }

    Column(Modifier.padding(top = 12.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Heading("Your data")
        MutedText("Progress stays on this phone. Back it up as a file, or sync it with your other devices through a folder that a sync service shares.", fontSize = 13.sp)

        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            QuietButton("Export a backup", onClick = {
                scope.launch {
                    try {
                        val backup = state.engine.send("backup.export", arguments(), BackupExport.serializer())
                        exportText = backup.text
                        exportLauncher.launch(backup.fileName)
                    } catch (error: Exception) {
                        message = "The backup could not be made: ${error.message}"
                    }
                }
            })
            QuietButton("Restore", onClick = { restoreLauncher.launch(arrayOf("application/json", "*/*")) })
        }

        val syncText = if (state.preferences.hasSyncFolder) "Choose another sync folder" else "Sync through a folder"
        QuietButton(syncText, onClick = { folderLauncher.launch(null) })

        if (state.preferences.hasSyncFolder) {
            QuietButton("Stop syncing", onClick = {
                state.preferences.syncFolder = null
                message = "This phone no longer syncs."
            })
        }

        QuietButton("Erase all progress", onClick = { isConfirmingErase = true })

        message?.let { MutedText(it, fontSize = 13.sp) }
    }

    pendingRestore?.let { (text, inspection) ->
        AlertDialog(
            onDismissRequest = { pendingRestore = null },
            title = { Text("Restore this backup?") },
            text = { Text(inspection.question) },
            confirmButton = {
                QuietButton("Restore", onClick = {
                    pendingRestore = null
                    scope.launch {
                        message = try {
                            state.engine.send("backup.import", arguments("text" to text))
                            state.reloadAfterProgressChange()
                            "Backup restored."
                        } catch (error: Exception) {
                            "The backup was not restored: ${error.message}"
                        }
                    }
                })
            },
            dismissButton = { QuietButton("Cancel", onClick = { pendingRestore = null }) },
        )
    }

    if (isConfirmingErase) {
        AlertDialog(
            onDismissRequest = { isConfirmingErase = false },
            title = { Text("Erase all progress?") },
            text = { Text("Every learned character and every review on this phone is removed. Export a backup first if you may want it back.") },
            confirmButton = {
                QuietButton("Erase", onClick = {
                    isConfirmingErase = false
                    scope.launch {
                        message = try {
                            state.engine.send("progress.erase")
                            state.reloadAfterProgressChange()
                            "Progress erased."
                        } catch (error: Exception) {
                            "Progress was not erased: ${error.message}"
                        }
                    }
                })
            },
            dismissButton = { QuietButton("Cancel", onClick = { isConfirmingErase = false }) },
        )
    }
}

/** Which version this is, for a report of a problem, and whose voice the app speaks with, as its terms ask. */
@Composable
private fun AboutSection() {
    val version = "${BuildConfig.VERSION_NAME} (${BuildConfig.VERSION_CODE})"

    Column(Modifier.padding(top = 12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Heading("About")

        Row(Modifier.fillMaxWidth().heightIn(min = Akarui.appearance.rowHeight), verticalAlignment = Alignment.CenterVertically) {
            Text("Version", Modifier.weight(1f), color = Akarui.colors.ink)
            MutedText(version)
        }

        MutedText("Natural voice: VOICEVOX:四国めたん, with pitch accents from Kanjium (CC BY-SA 4.0).", fontSize = 13.sp)
    }
}

/** What a finished sync tells the learner: what came from the other devices, if anything. */
private fun describeSync(result: app.akarui.android.protocol.SyncResult?): String {
    if (result == null || !result.hasChanges) {
        return "Synced. Nothing new from other devices."
    }

    return "Synced: ${result.addedReviewCount} reviews and ${result.updatedCharacterCount} characters from other devices."
}
