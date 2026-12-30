package app.akarui.android.ui.learn

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.clickable
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowForward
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
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.ActivitySquares
import app.akarui.android.protocol.HomeState
import app.akarui.android.protocol.KanaToConfirm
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

/** Keep the lesson and its shortcuts in view together on short, wide screens. */
@Composable
private fun Home(state: AppState, navigator: Navigator, home: HomeState) {
    BoxWithConstraints(
        Modifier.fillMaxSize().navigationBarsPadding().testTag("Learn viewport"),
        contentAlignment = Alignment.Center,
    ) {
        val visibleHeight = maxHeight
        val sideBySide = maxWidth >= 610.dp && maxHeight < 500.dp
        val compact = maxHeight < 630.dp || Akarui.appearance.isCompact
        val shortPhone = maxHeight < 514.dp && maxWidth >= 310.dp && LocalDensity.current.fontScale <= 1.15f
        val content = Modifier.widthIn(max = if (sideBySide) 960.dp else 554.dp)
            .fillMaxWidth().verticalScroll(rememberScrollState())
        if (sideBySide) {
            Row(content, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                val column = Modifier.weight(1f).heightIn(min = visibleHeight)
                Box(column.padding(vertical = 8.dp), contentAlignment = Alignment.TopCenter) {
                    Course(state, navigator, home, compact, inlineSymbol = true)
                }
                // A long lesson can outgrow the viewport. Align both columns
                // with the same scroll end even when their heights differ.
                Column(column.align(Alignment.Bottom)) {
                    Spacer(Modifier.weight(1f))
                    Practice(state, navigator, home, compact)
                }
            }
        } else {
            // Anchor both sections to the viewport rather than the number of
            // lesson actions. On tall screens share the extra room with the
            // symbol and the gap below the shortcuts instead of one large gap.
            val extraSpacing = (visibleHeight - 680.dp).coerceAtLeast(0.dp) / 4
            val symbolArea = visibleHeight * 0.29f + extraSpacing
            Column(content.heightIn(min = visibleHeight)) {
                Course(state, navigator, home, compact, inlineSymbol = shortPhone, symbolArea = symbolArea)
                Spacer(Modifier.height(if (compact) 8.dp else 16.dp))
                // Only this gap flexes. The shortcuts stay with Today and
                // scroll with the lesson if the content needs more height.
                Spacer(Modifier.weight(1f))
                Practice(state, navigator, home, compact, belowShortcuts = extraSpacing)
            }
        }
    }
}

@Composable
private fun Course(
    state: AppState, navigator: Navigator, home: HomeState, compact: Boolean, inlineSymbol: Boolean,
    symbolArea: Dp = 0.dp,
) {
    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally) {
        if (inlineSymbol && home.nextSymbol.isNotEmpty()) {
            // Keep both actions above the navigation bar on short screens.
            Row(Modifier.fillMaxWidth().padding(top = 8.dp)) {
                LessonSymbol(home, navigator, compact, Modifier.weight(0.46f))
                LessonDetails(home, compact, Modifier.weight(0.54f))
            }
        } else {
            if (home.nextSymbol.isNotEmpty()) {
                Box(Modifier.heightIn(min = symbolArea), contentAlignment = Alignment.Center) {
                    LessonSymbol(home, navigator, compact, Modifier.fillMaxWidth())
                }
            }
            LessonDetails(home, compact, Modifier.padding(horizontal = 20.dp))
        }
        Column(Modifier.padding(horizontal = 20.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            if (home.canStartSession) {
                Spacer(Modifier.height(if (compact) 8.dp else 18.dp))
                StartLesson(home, navigator, compact)
            }
            home.kanaToConfirm?.let { kana -> KnownAlphabetButton(state, kana) }
        }
    }
}

@Composable
private fun LessonDetails(home: HomeState, compact: Boolean, modifier: Modifier) {
    Column(modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        Text(
            home.lessonName.ifEmpty { home.workText },
            modifier = Modifier.testTag("Learn lesson title"),
            color = Akarui.colors.ink,
            textAlign = TextAlign.Center,
            fontSize = if (compact) 20.sp else 25.sp,
            fontWeight = FontWeight.SemiBold,
            letterSpacing = (-0.45).sp,
        )
        if (home.lessonPreview.isNotEmpty() && home.lessonPreview != home.nextSymbol) {
            Spacer(Modifier.height(if (compact) 2.dp else 6.dp))
            val size = if (compact) 18.sp else 23.sp
            if (home.nextWordId != null) WordPreview(home.lessonPreview, size, Alignment.CenterHorizontally)
            else JapaneseText(home.lessonPreview, fontSize = size, color = Akarui.colors.muted)
        }
        if (home.lessonName.isNotEmpty() && home.lessonProgress > 0) {
            Spacer(Modifier.height(8.dp))
            ProgressLine(home.lessonProgress, Modifier.width(136.dp))
        }
        Spacer(Modifier.height(if (compact) 3.dp else 8.dp))
        MutedText(home.sessionText.ifEmpty { home.workText }, textAlign = TextAlign.Center)
        if (home.hasReachedLimit) MutedText(home.limitText, textAlign = TextAlign.Center)
    }
}

/** Scale the symbol and the space above the lesson together in both layouts. */
@Composable
private fun LessonSymbol(home: HomeState, navigator: Navigator, compact: Boolean, modifier: Modifier) {
    BoxWithConstraints(modifier, contentAlignment = Alignment.TopCenter) {
        val height = (maxWidth * 0.46f).coerceIn(88.dp, if (compact) 138.dp else 230.dp)
        val symbol = home.nextSymbol
        val size = with(LocalDensity.current) {
            val available = maxWidth.toPx() * 0.56f / symbol.codePointCount(0, symbol.length)
            minOf(available, height.toPx() * 0.47f, 98.sp.toPx()).coerceAtLeast(20.sp.toPx()).toSp()
        }
        val open = home.nextWordId?.let { id ->
            Modifier.clickable(onClickLabel = "Open word") { navigator.openWord(id) }
        } ?: Modifier
        Spacer(Modifier.height(height))
        Box(Modifier.heightIn(min = height * 0.91f), contentAlignment = Alignment.Center) {
            JapaneseText(symbol, fontSize = size, modifier = open.testTag("Learn lesson symbol"))
        }
    }
}

@Composable
private fun StartLesson(home: HomeState, navigator: Navigator, compact: Boolean) {
    val action = if (home.hasStarted) "Continue Learning" else "Start Learning"
    Button(
        onClick = { navigator.startSession() },
        colors = primaryButtonColors(),
        modifier = Modifier.widthIn(max = if (home.hasStarted) 300.dp else 262.dp)
            .fillMaxWidth().heightIn(min = if (compact) 48.dp else 52.dp),
    ) {
        Text(action, Modifier.weight(1f, fill = false), fontSize = 16.sp,
            fontWeight = FontWeight.SemiBold, textAlign = TextAlign.Center)
        Spacer(Modifier.width(10.dp))
        Icon(Icons.AutoMirrored.Outlined.ArrowForward, null, Modifier.size(19.dp))
    }
}

@Composable
private fun Practice(
    state: AppState, navigator: Navigator, home: HomeState, compact: Boolean, belowShortcuts: Dp = 0.dp,
) {
    val section = Modifier.fillMaxWidth().padding(horizontal = 20.dp)
    Column(section.padding(bottom = belowShortcuts)) {
        QuickPractice(state, home.quickPracticeLibrary, navigator, compact)
    }
    TodayProgress(home, section.padding(vertical = if (compact) 14.dp else 22.dp))
}

/** Move the track below the labels before large text squeezes it out of view. */
@Composable
private fun TodayProgress(home: HomeState, modifier: Modifier) {
    BoxWithConstraints(modifier) {
        val separateTrack = maxWidth < 268.dp * LocalDensity.current.fontScale
        Column(Modifier.testTag("Daily goal"), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Row(
                Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(14.dp),
            ) {
                Text("Today", color = Akarui.colors.ink, fontSize = 14.sp, fontWeight = FontWeight.Medium)
                if (separateTrack) Spacer(Modifier.weight(1f))
                else ProgressLine(home.goalProgress, Modifier.weight(1f))
                MutedText(home.goalText, fontSize = 14.sp, textAlign = TextAlign.End)
            }
            if (separateTrack) ProgressLine(home.goalProgress, Modifier.fillMaxWidth())
        }
    }
}

@Composable
private fun ProgressLine(value: Double, modifier: Modifier) {
    LinearProgressIndicator(
        progress = { value.toFloat().coerceIn(0f, 1f) },
        modifier = modifier.height(3.dp),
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
