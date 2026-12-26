package app.akarui.android.ui.learn

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.ui.text.font.FontWeight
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
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.ActivitySquaresView
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.components.Title
import app.akarui.android.ui.components.rememberLoaded
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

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
    Page {
        Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(8.dp)) {
            if (home.nextSymbol.isNotEmpty()) JapaneseText(home.nextSymbol, fontSize = 76.sp)

            Title(home.lessonName.ifEmpty { home.workText }, textAlign = TextAlign.Center)
            if (home.lessonPreview.isNotEmpty()) JapaneseText(home.lessonPreview, fontSize = 23.sp)
            if (home.lessonName.isNotEmpty()) ProgressLine(home.lessonProgress)
            MutedText(home.sessionText.ifEmpty { home.workText }, textAlign = TextAlign.Center)
            if (home.hasReachedLimit) MutedText(home.limitText, textAlign = TextAlign.Center)
            Button(onClick = { navigator.startSession() }) {
                Text(
                    if (home.hasStarted) "Continue Learning" else "Start Learning",
                    fontWeight = FontWeight.SemiBold,
                    textAlign = TextAlign.Center,
                )
            }
            home.kanaToConfirm?.let { kana -> KnownAlphabetButton(state, kana) }
        }

        QuickPractice(state, home.quickPractice, navigator)

        Heading(if (home.goalProgress >= 1.0) "Today’s goal reached" else "Today")
        if (home.goalText.isNotEmpty()) {
            MutedText(home.goalText)
            ProgressLine(home.goalProgress)
        }
        if (home.today.text.isNotEmpty()) MutedText(home.today.text.removePrefix("Today: "))
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            ActivitySquaresView(home.activity.copy(streakText = home.streakText.ifEmpty { home.activity.streakText }))
        }
    }
}

@Composable
private fun ProgressLine(value: Double) {
    LinearProgressIndicator(
        progress = { value.toFloat().coerceIn(0f, 1f) },
        modifier = Modifier.fillMaxWidth().height(5.dp),
        color = Akarui.colors.accent,
        trackColor = Akarui.colors.ghost,
        drawStopIndicator = {},
    )
}

/** "I already know hiragana": marks the whole alphabet as known, once the learner has confirmed it. */
@Composable
private fun KnownAlphabetButton(state: AppState, kana: KanaToConfirm) {
    val scope = rememberCoroutineScope()
    var isAsking by remember(kana) { mutableStateOf(false) }

    LinkButton(kana.buttonLabel, onClick = { isAsking = true })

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
