package app.akarui.android.ui.learn

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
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
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.HomeState
import app.akarui.android.protocol.KanaToConfirm
import app.akarui.android.protocol.ProfilesState
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.ActivitySquaresView
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.components.SegmentedChoice
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.components.Title
import app.akarui.android.ui.components.rememberLoaded
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonPrimitive

/**
 * The home page has one main action: Start Learning. Around it, quietly: what is waiting today,
 * the next character, what was done today, and the last months of practice.
 */
@Composable
fun LearnScreen(state: AppState, navigator: Navigator) {
    val progressVersion by state.progressVersion.collectAsStateWithLifecycle()
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    val settings by state.settings.collectAsStateWithLifecycle()
    val home = rememberLoaded(progressVersion, sessionTypesVersion, settings) { state.home() }

    ShowLoaded(home.value) { shownHome ->
        Home(state, navigator, shownHome)
    }
}

@Composable
private fun Home(state: AppState, navigator: Navigator, home: HomeState) {
    val scope = rememberCoroutineScope()

    Page {
        Spacer(Modifier.height(24.dp))

        if (home.scripts.size > 1) {
            Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
                SegmentedChoice(home.scripts, home.script, onChoose = { script ->
                    scope.launch { state.attempt("Changing the script") { state.changeSetting("study", "script", JsonPrimitive(script)) } }
                })
            }
        }

        Column(Modifier.fillMaxWidth().padding(vertical = 24.dp), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(12.dp)) {
            if (home.nextSymbol.isNotEmpty()) {
                JapaneseText(home.nextSymbol, fontSize = 88.sp, color = Akarui.colors.ink.copy(alpha = 0.85f))
            }

            Title(home.workText, textAlign = TextAlign.Center)

            if (home.hasReachedLimit) {
                MutedText(home.limitText, textAlign = TextAlign.Center)
            }

            Spacer(Modifier.height(8.dp))
            PrimaryButton("Start Learning", onClick = { navigator.startSession() })
            ProfileChooser(state, home)
            home.kanaToConfirm?.let { kana -> KnownAlphabetButton(state, kana) }
        }

        if (home.today.text.isNotEmpty()) {
            MutedText(home.today.text, Modifier.fillMaxWidth(), textAlign = TextAlign.Center)
        }

        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            ActivitySquaresView(home.activity)
        }
    }
}

/** "I already know hiragana": marks the whole alphabet as known, once the learner has confirmed it. */
@Composable
private fun KnownAlphabetButton(state: AppState, kana: KanaToConfirm) {
    val scope = rememberCoroutineScope()
    var isAsking by remember(kana) { mutableStateOf(false) }

    QuietButton(kana.buttonLabel, onClick = { isAsking = true })

    if (!isAsking) {
        return
    }

    AlertDialog(
        onDismissRequest = { isAsking = false },
        title = { Text(kana.title) },
        text = { Text(kana.question) },
        confirmButton = {
            TextButton(onClick = {
                isAsking = false
                scope.launch { markAlphabetAsKnown(state, kana) }
            }) { Text(kana.confirmLabel) }
        },
        dismissButton = { TextButton(onClick = { isAsking = false }) { Text("Cancel") } },
    )
}

private suspend fun markAlphabetAsKnown(state: AppState, kana: KanaToConfirm) {
    state.attempt("Marking the alphabet as known") {
        state.engine.send("kana.mark-known", arguments("script" to kana.script))
        state.reloadAfterProgressChange()
    }
}

/** The session type Start Learning uses, changed from a small menu under the button; edited on Exercises. */
@Composable
private fun ProfileChooser(state: AppState, home: HomeState) {
    val scope = rememberCoroutineScope()
    var profiles by remember { mutableStateOf<ProfilesState?>(null) }
    var isOpen by remember { mutableStateOf(false) }

    Box {
        LinkButton(home.profile.name, onClick = {
            scope.launch {
                profiles = state.attempt("Loading the session types") { state.engine.send("profiles", arguments(), ProfilesState.serializer()) }
                isOpen = profiles != null
            }
        })

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            for (profile in profiles?.profiles.orEmpty()) {
                DropdownMenuItem(
                    text = {
                        Column {
                            Text(profile.name)
                            MutedText(profile.description, fontSize = 13.sp)
                        }
                    },
                    onClick = {
                        isOpen = false
                        scope.launch {
                            state.attempt("Changing the session type") {
                                state.engine.send("profile.activate", arguments("id" to profile.id))
                                state.sessionTypesChanged()
                            }
                        }
                    },
                )
            }
        }
    }
}
