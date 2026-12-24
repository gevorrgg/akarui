package app.akarui.android.ui

import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import androidx.compose.ui.unit.dp
import androidx.compose.foundation.layout.padding
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.LocalActivity
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.WindowInsetsSides
import androidx.compose.foundation.layout.only
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.NavigationRailItemDefaults
import androidx.compose.material3.TextButton
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteDefaults
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffold
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffoldDefaults
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteType
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffoldValue
import androidx.compose.material3.adaptive.navigationsuite.rememberNavigationSuiteScaffoldState
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import kotlinx.coroutines.launch
import androidx.compose.ui.res.painterResource
import app.akarui.android.R
import app.akarui.android.protocol.SessionFocus
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.ContentTransform
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.slideOutHorizontally
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.Column
import androidx.activity.compose.BackHandler
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.automirrored.outlined.MenuBook
import androidx.compose.material.icons.outlined.Layers
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.IconButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfo
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.ui.decks.DecksScreen
import app.akarui.android.ui.reading.ReadingScreen
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Checklist
import androidx.compose.material.icons.outlined.Insights
import androidx.compose.material.icons.outlined.School
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.runtime.remember
import androidx.compose.runtime.CompositionLocalProvider
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.StartupState
import app.akarui.android.ui.cards.CardsScreen
import app.akarui.android.ui.character.CharacterSheet
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.components.LocalCloseToLearn
import app.akarui.android.ui.components.LocalPeek
import app.akarui.android.ui.components.PeekOverlay
import app.akarui.android.ui.components.PeekState
import app.akarui.android.ui.exercises.ExercisesScreen
import app.akarui.android.ui.learn.LearnScreen
import app.akarui.android.ui.progress.ProgressScreen
import app.akarui.android.ui.session.SessionScreen
import app.akarui.android.ui.settings.SettingsScreen
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.AkaruiTheme

/** The pages, in the order of the navigation bar. A later page slides in from the right. */
enum class Page(val title: String) {
    Learn("Learn"),
    Cards("Cards"),
    Decks("Decks"),
    Reading("Reading"),
    Exercises("Exercises"),
    Progress("Progress"),
    Settings("Settings"),
    ;

    companion object {
        /**
         * The navigation bar of a phone holds five, as Material asks: Reading and Exercises open
         * from Learn's top bar there. The rail of a wide window has every page.
         */
        val compactPages = listOf(Learn, Cards, Decks, Progress, Settings)
    }
}

/** What fills the window: one of the pages, or a study session over everything. */
sealed interface Screen {
    data class OnPage(val page: Page) : Screen
    data class Studying(val onlySymbols: List<String>?, val focus: SessionFocus? = null) : Screen
}

/** What views may ask of the app shell, the same on every platform (see INavigator). */
interface Navigator {
    fun showLearn()
    fun startSession(onlySymbols: List<String>? = null, focus: SessionFocus? = null)
    fun openCharacter(symbol: String)
}

@Composable
fun AkaruiApp(state: AppState) {
    val startup by state.startup.collectAsStateWithLifecycle()
    val appearance by state.appearance.collectAsStateWithLifecycle()

    val currentAppearance = appearance

    if (currentAppearance == null) {
        OpeningScreen(startup)
        return
    }

    AkaruiTheme(currentAppearance) {
        SystemBarsFollowTheApp(currentAppearance.colors.isDark)
        AppShell(state)
        ProblemDialog(state)
    }
}

/** Before the theme is known: a plain, calm page with the state of the opening. */
@Composable
private fun OpeningScreen(startup: StartupState) {
    val message = when (startup) {
        is StartupState.Failed -> "Akarui could not start: ${startup.message}"
        else -> "Getting ready…"
    }

    Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
        Text(message)
    }
}

@Composable
private fun AppShell(state: AppState) {
    var screen by rememberSaveable(stateSaver = ScreenSaver) { mutableStateOf<Screen>(Screen.OnPage(Page.entries.firstOrNull { it.name == state.launchPage } ?: Page.Learn)) }
    var openCharacter by rememberSaveable { mutableStateOf<String?>(null) }

    val navigator = object : Navigator {
        override fun showLearn() {
            screen = Screen.OnPage(Page.Learn)
        }

        override fun startSession(onlySymbols: List<String>?, focus: SessionFocus?) {
            openCharacter = null
            screen = Screen.Studying(onlySymbols, focus)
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
                modifier = Modifier.fillMaxSize().background(Akarui.colors.page),
                label = "screen",
            ) { shownScreen ->
                when (shownScreen) {
                    is Screen.Studying -> SessionScreen(state, navigator, shownScreen.onlySymbols, shownScreen.focus)

                    is Screen.OnPage -> PagesWithNavigation(state, navigator, shownScreen.page) { page ->
                        screen = Screen.OnPage(page)
                    }
                }
            }

            // Over the pages, under the character sheet: a held tile shows its card here.
            PeekOverlay(peek)
        }
    }

    openCharacter?.let { symbol ->
        CharacterSheet(state, navigator, symbol, onDismiss = { openCharacter = null })
    }
}

/**
 * The pages and their navigation: a bar at the bottom on phones, a rail at the side where the
 * window is wide (tablets, unfolded foldables, landscape, desktop windows), as Material 3 asks.
 */
@Composable
private fun PagesWithNavigation(state: AppState, navigator: Navigator, page: Page, choosePage: (Page) -> Unit) {
    val colors = Akarui.colors
    val isCompact = !currentWindowAdaptiveInfo().windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    val shownPages = if (isCompact) Page.compactPages else Page.entries
    // On a phone Progress and Settings are opened from Learn, which stays chosen in the bar.
    val barPage = if (page in shownPages) page else Page.Learn
    val itemColors = NavigationSuiteDefaults.itemColors(
        navigationBarItemColors = NavigationBarItemDefaults.colors(
            selectedIconColor = colors.accent,
            selectedTextColor = colors.accent,
            indicatorColor = colors.accentSoft,
            unselectedIconColor = colors.muted,
            unselectedTextColor = colors.muted,
        ),
        navigationRailItemColors = NavigationRailItemDefaults.colors(
            selectedIconColor = colors.accent,
            selectedTextColor = colors.accent,
            indicatorColor = colors.accentSoft,
            unselectedIconColor = colors.muted,
            unselectedTextColor = colors.muted,
        ),
    )

    // Back from a page opened from Learn returns to Learn.
    BackHandler(enabled = isCompact && page !in shownPages) { choosePage(Page.Learn) }

    // On a phone the bar goes away while a page is scrolled down, and comes back when it is scrolled
    // up: the cards and decks get the whole screen.
    val suiteState = rememberNavigationSuiteScaffoldState()
    val scope = rememberCoroutineScope()
    val hidesBarOnScroll = remember(isCompact) {
        object : NestedScrollConnection {
            override fun onPreScroll(available: Offset, source: NestedScrollSource): Offset {
                if (isCompact && source == NestedScrollSource.UserInput) {
                    if (available.y < -12f && suiteState.currentValue == NavigationSuiteScaffoldValue.Visible) scope.launch { suiteState.hide() }
                    if (available.y > 12f && suiteState.currentValue == NavigationSuiteScaffoldValue.Hidden) scope.launch { suiteState.show() }
                }
                return Offset.Zero
            }
        }
    }
    // A page changed, or the window widened: the bar is shown again.
    LaunchedEffect(page, isCompact) { suiteState.show() }

    NavigationSuiteScaffold(
        state = suiteState,
        navigationSuiteItems = {
            for (candidate in shownPages) {
                item(
                    selected = candidate == barPage,
                    onClick = { choosePage(candidate) },
                    icon = { PageIcon(candidate) },
                    label = { Text(candidate.title) },
                    colors = itemColors,
                )
            }
        },
        navigationSuiteColors = NavigationSuiteDefaults.colors(
            navigationBarContainerColor = colors.page,
            navigationRailContainerColor = colors.page,
            navigationDrawerContainerColor = colors.page,
        ),
        containerColor = colors.page,
        // The reader has the whole screen, as in a reading app.
        layoutType = if (state.hidesNavigation) NavigationSuiteType.None else NavigationSuiteScaffoldDefaults.calculateFromAdaptiveInfo(currentWindowAdaptiveInfo()),
    ) {
        val usesAnimations = Akarui.appearance.usesAnimations

        AnimatedContent(
            targetState = page,
            transitionSpec = { slideBetween(Screen.OnPage(initialState), Screen.OnPage(targetState), usesAnimations) },
            modifier = Modifier
                .fillMaxSize()
                .nestedScroll(hidesBarOnScroll)
                .windowInsetsPadding(WindowInsets.safeDrawing.only(WindowInsetsSides.Top + WindowInsetsSides.Horizontal)),
            label = "page",
        ) { shownPage ->
            when (shownPage) {
                Page.Learn -> Column(Modifier.fillMaxSize()) {
                    if (isCompact) {
                        LearnTopBar(openReading = { choosePage(Page.Reading) }, openExercises = { choosePage(Page.Exercises) })
                    }
                    Box(Modifier.weight(1f)) { LearnScreen(state, navigator) }
                }
                Page.Cards -> CardsScreen(state, navigator)
                Page.Decks -> DecksScreen(state, navigator)
                // On a phone these are opened from Learn, and their title line has the way back to it.
                Page.Reading -> OpenedFromLearn(isCompact, back = { choosePage(Page.Learn) }) { ReadingScreen(state, navigator) }
                Page.Exercises -> OpenedFromLearn(isCompact, back = { choosePage(Page.Learn) }) { ExercisesScreen(state, navigator) }
                Page.Progress -> Titled("Progress") { ProgressScreen(state, navigator) }
                Page.Settings -> Titled("Settings") { SettingsScreen(state) }
            }
        }
    }
}

/** Learn's bar on a phone: the pages that are not tabs there, as actions at its end. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun LearnTopBar(openReading: () -> Unit, openExercises: () -> Unit) {
    TopAppBar(
        title = {},
        actions = {
            IconButton(onClick = openReading) { Icon(Icons.AutoMirrored.Outlined.MenuBook, contentDescription = "Reading") }
            IconButton(onClick = openExercises) { Icon(Icons.Outlined.Checklist, contentDescription = "Exercises") }
        },
        colors = TopAppBarDefaults.topAppBarColors(containerColor = Akarui.colors.page, actionIconContentColor = Akarui.colors.accent),
        windowInsets = WindowInsets(0),
    )
}

/** A page opened from Learn on a phone: its title line shows the way back to Learn. Elsewhere, the page. */
@Composable
private fun OpenedFromLearn(isCompact: Boolean, back: () -> Unit, content: @Composable () -> Unit) {
    if (!isCompact) {
        content()
        return
    }

    CompositionLocalProvider(LocalCloseToLearn provides back) { content() }
}

/** A page with its name above it, in the same large type as Cards and Decks. */
@Composable
private fun Titled(title: String, content: @Composable () -> Unit) {
    Column(Modifier.fillMaxSize()) {
        Text(
            title,
            Modifier.padding(start = 16.dp, end = 16.dp, top = 12.dp, bottom = 4.dp),
            fontSize = 28.sp,
            fontWeight = FontWeight.Bold,
            color = Akarui.colors.ink,
        )
        Box(Modifier.weight(1f)) { content() }
    }
}

/** The cards page has 字, "character", for its icon: clearer than any abstract symbol. */
@Composable
private fun PageIcon(page: Page) {
    when (page) {
        Page.Learn -> Icon(Icons.Outlined.School, contentDescription = null)
        Page.Cards -> Icon(painterResource(R.drawable.ic_cards), contentDescription = null)
        Page.Decks -> Icon(Icons.Outlined.Layers, contentDescription = null)
        Page.Reading -> Icon(Icons.AutoMirrored.Outlined.MenuBook, contentDescription = null)
        Page.Exercises -> Icon(Icons.Outlined.Checklist, contentDescription = null)
        Page.Progress -> Icon(Icons.Outlined.Insights, contentDescription = null)
        Page.Settings -> Icon(Icons.Outlined.Settings, contentDescription = null)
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

    LaunchedEffect(activity, isDark) {
        val transparent = android.graphics.Color.TRANSPARENT
        val style = if (isDark) SystemBarStyle.dark(transparent) else SystemBarStyle.light(transparent, transparent)
        activity.enableEdgeToEdge(statusBarStyle = style, navigationBarStyle = style)
    }
}

/** Pages slide by their order in the bar; a session comes from the right and leaves to it. */
private fun slideBetween(from: Screen, to: Screen, usesAnimations: Boolean): ContentTransform {
    if (!usesAnimations) {
        return EnterTransition.None togetherWith ExitTransition.None
    }

    val movesForward = position(to) >= position(from)
    val direction = if (movesForward) 1 else -1
    val duration = tween<androidx.compose.ui.unit.IntOffset>(240)

    val entering = slideInHorizontally(duration) { width -> direction * width / 5 } + fadeIn(tween(240))
    val leaving = slideOutHorizontally(duration) { width -> -direction * width / 5 } + fadeOut(tween(180))

    return entering togetherWith leaving
}

private fun position(screen: Screen): Int = when (screen) {
    is Screen.OnPage -> screen.page.ordinal
    is Screen.Studying -> Page.entries.size
}

/** Keeps the shown page across rotation; a session restarts from the engine's own state. */
private val ScreenSaver = androidx.compose.runtime.saveable.Saver<Screen, String>(
    save = { screen -> if (screen is Screen.OnPage) screen.page.name else Page.Learn.name },
    restore = { name -> Screen.OnPage(Page.valueOf(name)) },
)
