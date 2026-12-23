package app.akarui.android.ui

import androidx.activity.compose.BackHandler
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
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Insights
import androidx.compose.material.icons.outlined.School
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.StartupState
import app.akarui.android.ui.cards.CardsScreen
import app.akarui.android.ui.character.CharacterSheet
import app.akarui.android.ui.components.CenteredMessage
import app.akarui.android.ui.learn.LearnScreen
import app.akarui.android.ui.progress.ProgressScreen
import app.akarui.android.ui.session.SessionScreen
import app.akarui.android.ui.settings.SettingsScreen
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.AkaruiTheme

/** The four pages, in the order of the navigation bar. A later page slides in from the right. */
enum class Page(val title: String) {
    Learn("Learn"),
    Cards("Cards"),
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
        AppShell(state)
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
            is Screen.Studying -> {
                BackHandler { screen = Screen.OnPage(Page.Learn) }
                SessionScreen(state, navigator, shownScreen.onlySymbols)
            }

            is Screen.OnPage -> PagesWithNavigation(state, navigator, shownScreen.page) { page ->
                screen = Screen.OnPage(page)
            }
        }
    }

    openCharacter?.let { symbol ->
        CharacterSheet(state, navigator, symbol, onDismiss = { openCharacter = null })
    }
}

@Composable
private fun PagesWithNavigation(state: AppState, navigator: Navigator, page: Page, choosePage: (Page) -> Unit) {
    Scaffold(
        containerColor = Akarui.colors.page,
        bottomBar = { PageBar(page, choosePage) },
    ) { padding ->
        val usesAnimations = Akarui.appearance.usesAnimations

        AnimatedContent(
            targetState = page,
            transitionSpec = { slideBetween(Screen.OnPage(initialState), Screen.OnPage(targetState), usesAnimations) },
            modifier = Modifier.padding(padding).fillMaxSize(),
            label = "page",
        ) { shownPage ->
            when (shownPage) {
                Page.Learn -> LearnScreen(state, navigator)
                Page.Cards -> CardsScreen(state, navigator)
                Page.Progress -> ProgressScreen(state, navigator)
                Page.Settings -> SettingsScreen(state)
            }
        }
    }
}

@Composable
private fun PageBar(page: Page, choosePage: (Page) -> Unit) {
    NavigationBar(containerColor = Akarui.colors.page, tonalElevation = androidx.compose.ui.unit.Dp.Hairline) {
        for (candidate in Page.entries) {
            NavigationBarItem(
                selected = candidate == page,
                onClick = { choosePage(candidate) },
                icon = { PageIcon(candidate) },
                label = { Text(candidate.title) },
                colors = NavigationBarItemDefaults.colors(
                    selectedIconColor = Akarui.colors.accent,
                    selectedTextColor = Akarui.colors.accent,
                    indicatorColor = Akarui.colors.accentSoft,
                    unselectedIconColor = Akarui.colors.muted,
                    unselectedTextColor = Akarui.colors.muted,
                ),
            )
        }
    }
}

/** The cards page has 字, "character", for its icon: clearer than any abstract symbol. */
@Composable
private fun PageIcon(page: Page) {
    when (page) {
        Page.Learn -> Icon(Icons.Outlined.School, contentDescription = null)
        Page.Cards -> Text("字", fontSize = 20.sp, fontFamily = Akarui.appearance.characterFont)
        Page.Progress -> Icon(Icons.Outlined.Insights, contentDescription = null)
        Page.Settings -> Icon(Icons.Outlined.Settings, contentDescription = null)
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
