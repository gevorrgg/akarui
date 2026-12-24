package app.akarui.android.ui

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
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.res.painterResource
import app.akarui.android.R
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
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.StartupState
import app.akarui.android.ui.cards.CardsScreen
import app.akarui.android.ui.character.CharacterSheet
import app.akarui.android.ui.components.CenteredMessage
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
    Exercises("Exercises"),
    Progress("Progress"),
    Settings("Settings"),
}

/** What fills the window: one of the pages, or a study session over everything. */
sealed interface Screen {
    data class OnPage(val page: Page) : Screen
    data class Studying(val onlySymbols: List<String>?) : Screen
}

/** What views may ask of the app shell, the same on every platform (see INavigator). */
interface Navigator {
    fun showLearn()
    fun startSession(onlySymbols: List<String>? = null)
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
    var screen by rememberSaveable(stateSaver = ScreenSaver) { mutableStateOf<Screen>(Screen.OnPage(Page.Learn)) }
    var openCharacter by rememberSaveable { mutableStateOf<String?>(null) }

    val navigator = object : Navigator {
        override fun showLearn() {
            screen = Screen.OnPage(Page.Learn)
        }

        override fun startSession(onlySymbols: List<String>?) {
            openCharacter = null
            screen = Screen.Studying(onlySymbols)
        }

        override fun openCharacter(symbol: String) {
            openCharacter = symbol
        }
    }

    val usesAnimations = Akarui.appearance.usesAnimations

    AnimatedContent(
        targetState = screen,
        transitionSpec = { slideBetween(initialState, targetState, usesAnimations) },
        // Changing pages keeps the bar in place; only entering and leaving a session moves everything.
        contentKey = { shown -> shown is Screen.Studying },
        modifier = Modifier.fillMaxSize().background(Akarui.colors.page),
        label = "screen",
    ) { shownScreen ->
        when (shownScreen) {
            is Screen.Studying -> SessionScreen(state, navigator, shownScreen.onlySymbols)

            is Screen.OnPage -> PagesWithNavigation(state, navigator, shownScreen.page) { page ->
                screen = Screen.OnPage(page)
            }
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

    NavigationSuiteScaffold(
        navigationSuiteItems = {
            for (candidate in Page.entries) {
                item(
                    selected = candidate == page,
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
    ) {
        val usesAnimations = Akarui.appearance.usesAnimations

        AnimatedContent(
            targetState = page,
            transitionSpec = { slideBetween(Screen.OnPage(initialState), Screen.OnPage(targetState), usesAnimations) },
            modifier = Modifier
                .fillMaxSize()
                .windowInsetsPadding(WindowInsets.safeDrawing.only(WindowInsetsSides.Top + WindowInsetsSides.Horizontal)),
            label = "page",
        ) { shownPage ->
            when (shownPage) {
                Page.Learn -> LearnScreen(state, navigator)
                Page.Cards -> CardsScreen(state, navigator)
                Page.Exercises -> ExercisesScreen(state)
                Page.Progress -> ProgressScreen(state, navigator)
                Page.Settings -> SettingsScreen(state)
            }
        }
    }
}

/** The cards page has 字, "character", for its icon: clearer than any abstract symbol. */
@Composable
private fun PageIcon(page: Page) {
    when (page) {
        Page.Learn -> Icon(Icons.Outlined.School, contentDescription = null)
        Page.Cards -> Icon(painterResource(R.drawable.ic_cards), contentDescription = null)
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
