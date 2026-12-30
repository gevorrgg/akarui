package app.akarui.android.ui

import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.BackHandler
import androidx.activity.compose.LocalActivity
import androidx.activity.enableEdgeToEdge
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.ContentTransform
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.listSaver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.focusProperties
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.res.colorResource
import app.akarui.android.R
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.StartupState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.cards.WordDetailPage
import app.akarui.android.ui.character.CharacterSheet
import androidx.compose.ui.semantics.clearAndSetSemantics
import app.akarui.android.ui.components.LocalPeek
import app.akarui.android.ui.components.PeekOverlay
import app.akarui.android.ui.components.PeekState
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.session.SessionScreen
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.AkaruiTheme

/** Page identities are independent of their position in the rail or bottom bar. */
enum class Page(val title: String) {
    Learn("Learn"),
    Decks("Lessons"),
    Reading("Reading"),
    Cards("Cards"),
    Profile("Profile");

    companion object {
        /** Both layouts use the very same destinations and the same stable keys. */
        val compactPages = entries.toList()
        val sidebarPages = compactPages
    }
}

/** Profile is the selected tab throughout both detail flows. */
enum class ProfileDetail { Settings, Exercises }

/** What fills the window: one of the pages, or a study session over everything. */
sealed interface Screen {
    /** Tab visits are bounded to one entry per destination. Learn is the root, not an exit from another tab. */
    data class OnPage(
        val page: Page,
        val previousPages: List<Page> = emptyList(),
        val detail: ProfileDetail? = null,
        val opensSettings: Boolean = false,
        val opensStudyDays: Boolean = false,
    ) : Screen {
        val destinationId: String get() = detail?.name ?: page.name

        fun visit(destination: Page, opensStudyDays: Boolean = false): OnPage {
            if (destination == Page.Learn) return OnPage(Page.Learn)
            val history = (previousPages + page).filterNot { it == destination }
            return OnPage(destination, previousPages = history, opensStudyDays = opensStudyDays)
        }

        fun openDetail(destination: ProfileDetail, exerciseSettings: Boolean = false): OnPage =
            visit(Page.Profile).copy(detail = destination, opensSettings = exerciseSettings)

        fun back(): OnPage? {
            if (detail != null) return copy(detail = null, opensSettings = false)
            return previousPages.lastOrNull()?.let { OnPage(it, previousPages = previousPages.dropLast(1)) }
        }
    }
    data class Studying(
        val onlySymbols: List<String>?,
        val focus: SessionFocus?,
        val source: OnPage,
        val round: Int,
    ) : Screen
}

/** What views may ask of the app shell, the same on every platform (see INavigator). */
interface Navigator {
    fun finishSession()
    fun openSessionSettings()
    fun openReader(uid: String)
    fun startSession(onlySymbols: List<String>? = null, focus: SessionFocus? = null)
    fun openWord(id: String)
    fun openCharacter(symbol: String)
}

/** Keep the launch surface until the engine and the selected page are ready. */
@Composable
fun AkaruiApp(state: AppState) {
    val startup by state.startup.collectAsStateWithLifecycle()
    val appearance by state.appearance.collectAsStateWithLifecycle()

    val currentAppearance = appearance

    val failed = startup as? StartupState.Failed
    if (failed != null) {
        FirstContentComposed()
        Box(Modifier.fillMaxSize().background(colorResource(R.color.page)), contentAlignment = Alignment.Center) {
            Text("Akarui could not start: ${failed.message}", color = colorResource(R.color.launch_ink))
        }
        return
    }
    if (startup != StartupState.Ready || currentAppearance == null) return
    FirstContentComposed()

    LaunchedEffect(state) {
        snapshotFlow { state.speech.isAvailable }.collect { state.updateAudioAvailability(it) }
    }
    AkaruiTheme(currentAppearance) {
        SystemBarsFollowTheApp(currentAppearance.colors.isDark)
        AppShell(state)
        ProblemDialog(state)
    }
}

/**
 * The window's content: the pages with their navigation, or a study session over everything; the
 * peek of a held tile above them; and the character sheet above all, when a character is open.
 */
@Composable
private fun AppShell(state: AppState) {
    var screen by rememberSaveable(stateSaver = ScreenSaver) {
        mutableStateOf<Screen>(restoredDestination(listOfNotNull("Learn", state.launchPage)))
    }
    var openWordId by rememberSaveable { mutableStateOf<String?>(null) }
    var openCharacter by rememberSaveable { mutableStateOf<String?>(null) }
    val savedPages = rememberSaveableStateHolder()

    // Register before the children: open dialogs, search, lesson details and study sessions take priority.
    BackHandler(enabled = (screen as? Screen.OnPage)?.back() != null) {
        (screen as? Screen.OnPage)?.back()?.let { screen = it }
    }

    val navigator = object : Navigator {
        override fun finishSession() {
            screen = (screen as? Screen.Studying)?.source ?: return
        }

        override fun openSessionSettings() {
            screen = screen.sourcePage.openDetail(ProfileDetail.Exercises, exerciseSettings = true)
        }

        override fun openReader(uid: String) {
            state.reading.pendingText = uid
            screen = screen.sourcePage.visit(Page.Reading)
        }

        override fun startSession(onlySymbols: List<String>?, focus: SessionFocus?) {
            openWordId = null
            openCharacter = null
            val previous = screen as? Screen.Studying
            val source = previous?.source ?: screen as Screen.OnPage
            screen = Screen.Studying(onlySymbols, focus, source, (previous?.round ?: 0) + 1)
        }

        override fun openWord(id: String) {
            openCharacter = null
            openWordId = id
        }

        override fun openCharacter(symbol: String) {
            openCharacter = symbol
        }
    }

    val usesAnimations = Akarui.appearance.usesAnimations
    val peek = remember { PeekState() }

    CompositionLocalProvider(LocalPeek provides peek) {
        Box(Modifier.fillMaxSize()) {
            AnimatedContent(
                targetState = screen,
                transitionSpec = { slideBetween(initialState, targetState, usesAnimations) },
                // Changing pages keeps the bar in place; only entering and leaving a session moves everything.
                contentKey = { shown -> shown is Screen.Studying },
                modifier = Modifier.fillMaxSize().background(Akarui.colors.page).pageInteraction(openWordId == null),
                label = "screen",
            ) { shownScreen ->
                when (shownScreen) {
                    is Screen.Studying -> key(shownScreen.round) {
                        SessionScreen(state, navigator, shownScreen.onlySymbols, shownScreen.focus)
                    }

                    is Screen.OnPage -> savedPages.SaveableStateProvider("pages") {
                        PagesWithNavigation(state, navigator, shownScreen) { destination -> screen = destination }
                    }
                }
            }

            // Over the pages, under the character sheet: a held tile shows its card here.
            PeekOverlay(peek)
            WordNavigation(openWordId, back = { openWordId = null }) { id, back ->
                WordDetailPage(state, navigator, id, back)
            }
        }
    }

    openCharacter?.let { symbol ->
        CharacterSheet(state, navigator, symbol, onDismiss = { openCharacter = null })
    }
}

/** Leave the source composed so Back restores its search, filters and exact scroll offset.
 * The destination owns Back, not the outgoing card that Compose keeps for its exit animation.
 */
@Composable
internal fun WordNavigation(wordId: String?, back: () -> Unit, content: @Composable (String, () -> Unit) -> Unit) {
    val currentId by rememberUpdatedState(wordId)
    val focus = LocalFocusManager.current
    val animate = Akarui.appearance.usesAnimations
    BackHandler(enabled = wordId != null, onBack = back)
    LaunchedEffect(wordId) {
        if (wordId != null) focus.clearFocus()
    }
    AnimatedContent(
        targetState = wordId,
        modifier = Modifier.fillMaxSize(),
        transitionSpec = { sideSlide(targetState != null, animate, shareOfWidth = 4, slideMillis = 260, fadeInMillis = 220) },
        label = "word card",
    ) { shownId ->
        if (shownId != null) {
            Box(Modifier.fillMaxSize().pageInteraction(shownId == currentId)) {
                content(shownId) { if (shownId == currentId) back() }
            }
        }
    }
}

/** A covered page or a card sliding out must not receive taps, keyboard focus or TalkBack actions. */
private fun Modifier.pageInteraction(active: Boolean): Modifier {
    if (active) return this
    return clearAndSetSemantics { }
        .focusProperties { canFocus = false }
        .pointerInput(Unit) {
            awaitPointerEventScope {
                while (true) awaitPointerEvent(PointerEventPass.Initial).changes.forEach { it.consume() }
            }
        }
}

/** A failure of something the learner did, said plainly. */
@Composable
private fun ProblemDialog(state: AppState) {
    val problem by state.problem.collectAsStateWithLifecycle()
    val shown = problem ?: return

    AlertDialog(
        onDismissRequest = state::dismissProblem,
        title = { Text("${shown.action} did not work") },
        text = { Text(shown.reason) },
        confirmButton = { TextButton(onClick = state::dismissProblem) { Text("OK") } },
    )
}

/** The status and navigation bar icons follow the app's own light or dark, which may differ from the system's. */
@Composable
private fun SystemBarsFollowTheApp(isDark: Boolean) {
    val activity = LocalActivity.current as? ComponentActivity ?: return

    LaunchedEffect(activity, isDark) { activity.styleSystemBars(isDark) }
}

/** Use the same icon contrast during startup and after Compose takes over. */
internal fun ComponentActivity.styleSystemBars(isDark: Boolean) {
    val transparent = android.graphics.Color.TRANSPARENT
    val style = if (isDark) SystemBarStyle.dark(transparent) else SystemBarStyle.light(transparent, transparent)
    enableEdgeToEdge(statusBarStyle = style, navigationBarStyle = style)
}

/** Pages slide by their order in the bar; a session comes from the right and leaves to it. */
internal fun slideBetween(from: Screen, to: Screen, usesAnimations: Boolean, pageOrder: List<Page> = Page.entries): ContentTransform {
    fun position(screen: Screen): Int = when (screen) {
        is Screen.OnPage -> pageOrder.indexOf(screen.page)
        is Screen.Studying -> pageOrder.size
    }

    val movesForward = if (to is Screen.OnPage && from is Screen.OnPage && from.page == to.page) {
        to.detail != null
    } else position(to) >= position(from)
    return sideSlide(movesForward, usesAnimations, shareOfWidth = 5, slideMillis = 240, fadeInMillis = 240, fadeOutMillis = 180)
}

private val Screen.sourcePage: Screen.OnPage
    get() = when (this) {
        is Screen.OnPage -> this
        is Screen.Studying -> source
    }

/** Keep the navigation trail across recreation without serializing or reopening a study session. */
private val ScreenSaver = listSaver<Screen, String>(
    save = { screen ->
        val source = screen.sourcePage
        (source.previousPages + source.page).map { it.name } + listOfNotNull(source.detail?.name)
    },
    restore = ::restoredDestination,
)

/** Accept the old debug launch names and any pre-Profile saved task without recreating retired tabs. */
internal fun restoredDestination(names: List<String>): Screen.OnPage =
    names.fold(Screen.OnPage(Page.Learn)) { screen, name ->
        when (name) {
            "Progress" -> screen.visit(Page.Profile)
            "Settings" -> screen.openDetail(ProfileDetail.Settings)
            "Exercises" -> screen.openDetail(ProfileDetail.Exercises)
            else -> Page.entries.firstOrNull { it.name == name }?.let { screen.visit(it) } ?: screen
        }
    }
