package app.akarui.android.ui.learn

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.clickable
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.LocalFireDepartment
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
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
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.ActivitySquares
import app.akarui.android.protocol.HomeState
import app.akarui.android.protocol.KanaToConfirm
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.WordPreview
import app.akarui.android.ui.components.Loaded
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.primaryButtonColors
import app.akarui.android.ui.components.PageHeader
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.components.Title
import app.akarui.android.ui.PageProjection
import app.akarui.android.ui.rememberProjection
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch

/** The header and course share one home request, including the current local-day streak. */
@Composable
internal fun LearnScreen(
    state: AppState,
    navigator: Navigator,
    projection: PageProjection<HomeState>,
    openStudyDays: () -> Unit,
) {
    val marks = state.marks.version
    val home = rememberProjection(projection, marks, initial = state.firstDashboard?.takeIf { marks == 0 }) { state.home() }

    Column(Modifier.fillMaxSize()) {
        PageHeader(
            title = "Learn",
            leading = { (home as? Loaded.Ready<HomeState>)?.value?.let { StreakButton(it.activity, openStudyDays) } },
        )
        Box(Modifier.weight(1f)) {
            ShowLoaded(home) { shownHome -> Home(state, navigator, shownHome) }
        }
    }
}

/** Keep the count legible on all palettes and describe its meaning to TalkBack. */
@Composable
private fun StreakButton(activity: ActivitySquares, openStudyDays: () -> Unit) {
    val colors = Akarui.colors
    val flame = when {
        activity.streakDays == 0 -> colors.muted
        colors.isDark -> Color(0xFFFFA447)
        else -> Color(0xFFCF5700)
    }
    TextButton(
        onClick = openStudyDays,
        modifier = Modifier.testTag("Study streak").semantics { contentDescription = "Study Days, ${activity.streakText}" },
        contentPadding = PaddingValues(horizontal = 8.dp),
    ) {
        Icon(Icons.Filled.LocalFireDepartment, contentDescription = null, tint = flame)
        Spacer(Modifier.width(4.dp))
        Text(activity.streakDays.toString(), color = colors.ink, fontWeight = FontWeight.SemiBold)
    }
}

/** Compact the course before resorting to scrolling. Large text and short windows can still scroll. */
@Composable
private fun Home(state: AppState, navigator: Navigator, home: HomeState) {
    BoxWithConstraints(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
        val sideBySide = maxWidth >= 610.dp && maxHeight < 500.dp
        val compact = maxHeight < 630.dp || Akarui.appearance.isCompact
        val spacing = if (compact) 8.dp else 16.dp
        val content = Modifier.widthIn(max = if (sideBySide) 900.dp else 554.dp)
            .fillMaxWidth().verticalScroll(rememberScrollState()).padding(horizontal = 20.dp, vertical = spacing)
        if (sideBySide) {
            // Centre each column in the viewport, not in the taller neighbour's scrollable
            // height. Otherwise an extra course action pushes Today behind the bottom bar.
            val visibleHeight = (maxHeight - spacing * 2).coerceAtLeast(0.dp)
            Row(content, horizontalArrangement = Arrangement.spacedBy(24.dp)) {
                val column = Modifier.weight(1f).heightIn(min = visibleHeight)
                Box(column, contentAlignment = Alignment.Center) { Course(state, navigator, home, compact) }
                Box(column, contentAlignment = Alignment.Center) { Practice(state, navigator, home, compact) }
            }
        } else {
            Column(content, verticalArrangement = Arrangement.spacedBy(spacing)) {
                Course(state, navigator, home, compact)
                Practice(state, navigator, home, compact)
            }
        }
    }
}

@Composable
private fun Course(state: AppState, navigator: Navigator, home: HomeState, compact: Boolean) {
    Column(
        Modifier.fillMaxWidth(),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(if (compact) 3.dp else 8.dp),
    ) {
        if (home.nextSymbol.isNotEmpty()) {
            BoxWithConstraints(contentAlignment = Alignment.Center) {
                val size = with(LocalDensity.current) {
                    val preferred = if (compact) 50.sp else 72.sp
                    val fitted = maxWidth.toPx() * 0.95f / home.nextSymbol.length
                    fitted.coerceIn(24.sp.toPx(), preferred.toPx()).toSp()
                }
                val open = home.nextWordId?.let { id ->
                    Modifier.clickable(onClickLabel = "Open word") { navigator.openWord(id) }
                } ?: Modifier
                JapaneseText(home.nextSymbol, fontSize = size, modifier = open)
            }
        }
        Title(home.lessonName.ifEmpty { home.workText }, textAlign = TextAlign.Center)
        if (home.lessonPreview.isNotEmpty()) {
            val size = if (compact) 19.sp else 23.sp
            if (home.nextWordId != null) WordPreview(home.lessonPreview, size, Alignment.CenterHorizontally)
            else JapaneseText(home.lessonPreview, fontSize = size)
        }
        if (home.lessonName.isNotEmpty()) ProgressLine(home.lessonProgress)
        MutedText(home.sessionText.ifEmpty { home.workText }, textAlign = TextAlign.Center)
        if (home.hasReachedLimit) MutedText(home.limitText, textAlign = TextAlign.Center)
        if (home.canStartSession) {
            val focus = if (home.practiceOnly) SessionFocus(extraPractice = true) else null
            val firstLesson = !home.hasStarted && !home.practiceOnly
            val action = when {
                home.practiceOnly -> "Extra Practice"
                home.hasStarted -> "Continue Learning"
                else -> "Start Learning"
            }
            Button(
                onClick = { navigator.startSession(focus = focus) },
                colors = primaryButtonColors(),
                modifier = Modifier.widthIn(max = if (firstLesson) 240.dp else 304.dp)
                    .fillMaxWidth().heightIn(min = if (firstLesson) 48.dp else 56.dp),
            ) {
                Text(action, fontSize = if (firstLesson) 16.sp else 18.sp,
                    fontWeight = FontWeight.SemiBold, textAlign = TextAlign.Center)
            }
        }
        home.kanaToConfirm?.let { kana -> KnownAlphabetButton(state, kana) }
    }
}

@Composable
private fun Practice(state: AppState, navigator: Navigator, home: HomeState, compact: Boolean) {
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(if (compact) 6.dp else 10.dp)) {
        QuickPractice(state, home.quickPracticeLibrary, navigator, compact)
        Row(Modifier.fillMaxWidth().padding(top = 4.dp), verticalAlignment = Alignment.CenterVertically) {
            Heading("Today", Modifier.weight(1f))
            MutedText(home.goalText)
        }
        ProgressLine(home.goalProgress)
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
