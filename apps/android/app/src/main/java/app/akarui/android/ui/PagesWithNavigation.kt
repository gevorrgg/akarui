package app.akarui.android.ui

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.WindowInsetsSides
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.only
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.MenuBook
import androidx.compose.material.icons.outlined.Checklist
import androidx.compose.material.icons.outlined.Insights
import androidx.compose.material.icons.outlined.Layers
import androidx.compose.material.icons.outlined.School
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.NavigationRailItemDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfo
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteDefaults
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteItemColors
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffold
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffoldDefaults
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffoldState
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffoldValue
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteType
import androidx.compose.material3.adaptive.navigationsuite.rememberNavigationSuiteScaffoldState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.AppState
import app.akarui.android.R
import app.akarui.android.ui.cards.CardsScreen
import app.akarui.android.ui.components.LocalCloseToLearn
import app.akarui.android.ui.decks.DecksScreen
import app.akarui.android.ui.exercises.ExercisesScreen
import app.akarui.android.ui.learn.LearnScreen
import app.akarui.android.ui.progress.ProgressScreen
import app.akarui.android.ui.reading.ReadingScreen
import app.akarui.android.ui.settings.SettingsScreen
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch

/** How far a finger must scroll in one step before the bar hides or comes back, in pixels. */
private const val BAR_SCROLL_THRESHOLD = 12f

/**
 * The pages and their navigation: a bar at the bottom on phones, a rail at the side where the
 * window is wide (tablets, unfolded foldables, landscape, desktop windows), as Material 3 asks.
 */
@Composable
internal fun PagesWithNavigation(state: AppState, navigator: Navigator, page: Page, choosePage: (Page) -> Unit) {
    val colors = Akarui.colors
    val isPhoneWidth = !currentWindowAdaptiveInfo().windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    val pagesInTheBar = if (isPhoneWidth) Page.compactPages else Page.entries
    // On a phone Reading and Exercises are opened from Learn, which stays chosen in the bar.
    val chosenInTheBar = if (page in pagesInTheBar) page else Page.Learn
    val itemColors = navigationItemColors()
    val suiteState = rememberNavigationSuiteScaffoldState()
    val hidesBarOnScroll = rememberHidesBarOnScroll(suiteState, isPhoneWidth, rememberCoroutineScope())

    // Back from a page opened from Learn returns to Learn.
    BackHandler(enabled = isPhoneWidth && page !in pagesInTheBar) { choosePage(Page.Learn) }

    // A page changed, or the window widened: the bar is shown again.
    LaunchedEffect(page, isPhoneWidth) { suiteState.show() }

    NavigationSuiteScaffold(
        state = suiteState,
        navigationSuiteItems = {
            for (candidate in pagesInTheBar) {
                item(
                    selected = candidate == chosenInTheBar,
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
            PageContent(state, navigator, shownPage, isPhoneWidth, choosePage)
        }
    }
}

/** One page itself. */
@Composable
private fun PageContent(state: AppState, navigator: Navigator, page: Page, isPhoneWidth: Boolean, choosePage: (Page) -> Unit) {
    val backToLearn = { choosePage(Page.Learn) }

    when (page) {
        Page.Learn -> LearnPageWithMorePages(state, navigator, isPhoneWidth, choosePage)
        Page.Cards -> CardsScreen(state, navigator)
        Page.Decks -> DecksScreen(state, navigator)
        // On a phone these are opened from Learn, and their title line has the way back to it.
        Page.Reading -> OpenedFromLearn(isPhoneWidth, backToLearn) { ReadingScreen(state, navigator) }
        Page.Exercises -> OpenedFromLearn(isPhoneWidth, backToLearn) { ExercisesScreen(state, navigator) }
        Page.Progress -> Titled("Progress") { ProgressScreen(state, navigator) }
        Page.Settings -> Titled("Settings") { SettingsScreen(state) }
    }
}

/** Learn; on a phone, with a top bar that opens the pages the navigation bar has no room for. */
@Composable
private fun LearnPageWithMorePages(state: AppState, navigator: Navigator, isPhoneWidth: Boolean, choosePage: (Page) -> Unit) {
    Column(Modifier.fillMaxSize()) {
        if (isPhoneWidth) {
            LearnTopBar(openReading = { choosePage(Page.Reading) }, openExercises = { choosePage(Page.Exercises) })
        }

        Box(Modifier.weight(1f)) { LearnScreen(state, navigator) }
    }
}

/**
 * On a phone the bar goes away while a page is scrolled down, and comes back when it is scrolled up:
 * the cards and decks get the whole screen. Only the learner's own scrolling counts, not flings.
 */
@Composable
private fun rememberHidesBarOnScroll(suiteState: NavigationSuiteScaffoldState, isPhoneWidth: Boolean, scope: CoroutineScope): NestedScrollConnection =
    remember(isPhoneWidth) {
        object : NestedScrollConnection {
            override fun onPreScroll(available: Offset, source: NestedScrollSource): Offset {
                if (!isPhoneWidth || source != NestedScrollSource.UserInput) {
                    return Offset.Zero
                }

                val isScrollingDown = available.y < -BAR_SCROLL_THRESHOLD
                val isScrollingUp = available.y > BAR_SCROLL_THRESHOLD

                if (isScrollingDown && suiteState.currentValue == NavigationSuiteScaffoldValue.Visible) {
                    scope.launch { suiteState.hide() }
                }

                if (isScrollingUp && suiteState.currentValue == NavigationSuiteScaffoldValue.Hidden) {
                    scope.launch { suiteState.show() }
                }

                return Offset.Zero
            }
        }
    }

/** The chosen page in the accent colour on a soft accent pill, the others muted; alike in the bar and the rail. */
@Composable
private fun navigationItemColors(): NavigationSuiteItemColors {
    val colors = Akarui.colors

    return NavigationSuiteDefaults.itemColors(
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
private fun OpenedFromLearn(isPhoneWidth: Boolean, back: () -> Unit, content: @Composable () -> Unit) {
    if (!isPhoneWidth) {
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
