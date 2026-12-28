package app.akarui.android.ui.settings

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Text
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
import app.akarui.android.BuildConfig
import app.akarui.android.protocol.SettingDescription
import app.akarui.android.protocol.SettingsState
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonElement

/**
 * The app's own settings (appearance and sound), then the learner's data (backups, sync and
 * erasing) and the version. What sessions ask and how is on the Exercises page, not here. Each
 * control changes the setting at once; nothing is decorative.
 */
@Composable
fun SettingsScreen(state: AppState) {
    state.settingsPage?.let { SettingsPage(state, it) }
}

/** The engine's sections that are not about learning, then Your data and About. */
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

        YourDataSection(state)
        AboutSection(hasRecordings = state.speech.recordedVoiceNames.isNotEmpty())
    }
}

/** Credit the speakers and accent data in builds that include the natural voices. */
@Composable
private fun AboutSection(hasRecordings: Boolean) {
    val version = "${BuildConfig.VERSION_NAME} (${BuildConfig.VERSION_CODE})"

    Column(Modifier.padding(top = 12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Heading("About")

        Row(Modifier.fillMaxWidth().heightIn(min = Akarui.appearance.rowHeight), verticalAlignment = Alignment.CenterVertically) {
            Text("Version", Modifier.weight(1f), color = Akarui.colors.ink)
            MutedText(version)
        }

        if (hasRecordings) {
            MutedText("Natural voices: VOICEVOX:四国めたん and VOICEVOX:青山龍星, with pitch accents from Kanjium (CC BY-SA 4.0).", fontSize = 13.sp)
            MutedText("Other phrases use an installed Japanese voice.", fontSize = 13.sp)
        } else {
            MutedText("Pronunciation uses the Japanese voice installed on this device.", fontSize = 13.sp)
        }
    }
}
