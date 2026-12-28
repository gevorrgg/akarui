package app.akarui.android.ui.cards

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.decks.AddWordToLesson
import app.akarui.android.ui.theme.Akarui

/** One dictionary identity from Cards, Reading, lessons or exam mistakes, with system Back. */
@Composable
internal fun WordDetailPage(state: AppState, navigator: Navigator, id: String, back: () -> Unit) {
    BackHandler(onBack = back)
    val focus = LocalFocusManager.current
    val progress by state.progressVersion.collectAsStateWithLifecycle()
    val loaded by rememberLoaded(id, progress) {
        focus.clearFocus()
        state.engine.send("word.detail", arguments("id" to id), WordPresentation.serializer())
    }
    Column(
        Modifier.fillMaxSize().background(Akarui.colors.page).windowInsetsPadding(WindowInsets.safeDrawing)
            // Don't let taps in empty margins reach the list underneath.
            .pointerInput(Unit) { awaitPointerEventScope { while (true) awaitPointerEvent() } },
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        PageHeader("Word", leading = {
            IconButton(onClick = back) {
                Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back", tint = Akarui.colors.ink)
            }
        }) {
            (loaded as? Loaded.Ready<WordPresentation>)?.value?.mark?.let { MarkButtons(state, it) }
        }
        ShowLoaded(loaded) { word ->
            Column(
                Modifier.widthIn(max = 560.dp).fillMaxWidth().verticalScroll(rememberScrollState())
                    .padding(horizontal = 20.dp, vertical = 20.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap),
            ) {
                WordCard(word, if (state.speech.isAvailable) state::speak else null, openCharacter = navigator::openCharacter)
                FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.CenterHorizontally)) {
                    PrimaryButton("Practise this word", onClick = { navigator.startSession(focus = SessionFocus(wordId = id)) })
                    AddWordToLesson(state, id, word.text)
                }
                if (word.skills.isNotEmpty()) {
                    Heading("Learning progress", Modifier.fillMaxWidth())
                    for (skill in word.skills) {
                        FlowRow(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                            Text(skill.name, Modifier.padding(end = 12.dp), color = Akarui.colors.ink)
                            MutedText(skill.state)
                        }
                    }
                }
            }
        }
    }
}
