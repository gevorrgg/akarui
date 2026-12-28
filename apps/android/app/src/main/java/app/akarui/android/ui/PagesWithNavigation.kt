package app.akarui.android.ui

import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.WindowInsetsSides
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.only
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.MenuBook
import androidx.compose.material.icons.outlined.Checklist
import androidx.compose.material.icons.outlined.Insights
import androidx.compose.material.icons.outlined.Layers
import androidx.compose.material.icons.outlined.School
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.NavigationRailItemDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfoV2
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
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.unit.sp
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.AppState
import app.akarui.android.R
import app.akarui.android.ui.cards.CardsScreen
import app.akarui.android.ui.components.LocalCloseToLearn
import app.akarui.android.ui.components.PageHeader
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
internal fun PagesWithNavigation(state: AppState, navigator: Navigator, screen: Screen.OnPage, navigate: (Screen.OnPage) -> Unit) {
    val page = screen.page
    val colors = Akarui.colors
    val window = currentWindowAdaptiveInfoV2()
    val layout = NavigationSuiteScaffoldDefaults.calculateFromAdaptiveInfo(window)
    // Landscape phones may have a wide window and still use the compact bottom bar.
    val compactBar = layout == NavigationSuiteType.NavigationBar ||
        !window.windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    val pagesInTheBar = if (compactBar) Page.compactPages else Page.sidebarPages
    // On a phone Reading and Exercises are opened from Learn, which stays chosen in the bar.
    val chosenInTheBar = if (page in pagesInTheBar) page else Page.Learn
    val itemColors = navigationItemColors()
    val suiteState = rememberNavigationSuiteScaffoldState()
    val hidesBarOnScroll = rememberHidesBarOnScroll(suiteState, compactBar, rememberCoroutineScope())
    val library = rememberLibraryCache(state)
    val tabStates = rememberSaveableStateHolder()

    // Tab selection and system Back restore the same named destinations, including library filters.
    fun openTab(destination: Screen.OnPage) {
        if (destination.page == page) return
        if (destination.opensSettings || destination.opensStudyDays) tabStates.removeState(destination.page.name)
        navigate(destination)
    }

    // A page changed, or the window widened: the bar is shown again.
    LaunchedEffect(page, compactBar) { suiteState.show() }

    NavigationSuiteScaffold(
        state = suiteState,
        navigationSuiteItems = {
            for (candidate in pagesInTheBar) {
                item(
                    selected = candidate == chosenInTheBar,
                    onClick = { openTab(screen.visit(candidate)) },
                    icon = { PageIcon(candidate) },
                    label = {
                        // Keep whole destination names on one line at large accessibility scales.
                        Text(candidate.title, maxLines = 1, autoSize = TextAutoSize.StepBased(
                            minFontSize = 7.sp, maxFontSize = 12.sp, stepSize = 0.5.sp,
                        ))
                    },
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
        layoutType = if (state.hidesNavigation) NavigationSuiteType.None else layout,
    ) {
        val usesAnimations = Akarui.appearance.usesAnimations

        AnimatedContent(
            targetState = page,
            transitionSpec = { slideBetween(Screen.OnPage(initialState), Screen.OnPage(targetState), usesAnimations) },
            modifier = Modifier
                .fillMaxSize()
                .then(if (page == Page.Learn) Modifier else Modifier.nestedScroll(hidesBarOnScroll))
                .windowInsetsPadding(WindowInsets.safeDrawing.only(WindowInsetsSides.Top + WindowInsetsSides.Horizontal)),
            label = "page",
        ) { shownPage ->
            tabStates.SaveableStateProvider(shownPage.name) {
                PageContent(state, navigator, shownPage, compactBar, library, screen, ::openTab)
            }
        }
    }
}

/** One page itself. */
@Composable
private fun PageContent(
    state: AppState,
    navigator: Navigator,
    page: Page,
    compactBar: Boolean,
    library: LibraryCache,
    screen: Screen.OnPage,
    navigate: (Screen.OnPage) -> Unit,
) {
    val backToLearn = { navigate(screen.visit(Page.Learn)) }

    when (page) {
        Page.Learn -> LearnScreen(state, navigator, library.home, openStudyDays = { navigate(screen.visit(Page.Progress, opensStudyDays = true)) }) {
            if (compactBar) {
                IconButton(onClick = { navigate(screen.visit(Page.Exercises)) }) {
                    Icon(Icons.Outlined.Checklist, contentDescription = "Exercises", tint = Akarui.colors.accent)
                }
                IconButton(onClick = { navigate(screen.visit(Page.Reading)) }) {
                    Icon(Icons.AutoMirrored.Outlined.MenuBook, contentDescription = "Reading", tint = Akarui.colors.accent)
                }
            }
        }
        Page.Cards -> CardsScreen(state, navigator, library)
        Page.Decks -> DecksScreen(state, navigator, library)
        // On a phone these are opened from Learn, and their title line has the way back to it.
        Page.Reading -> OpenedFromLearn(compactBar, backToLearn) { ReadingScreen(state, navigator, library) }
        Page.Exercises -> OpenedFromLearn(compactBar, backToLearn) { ExercisesScreen(state, navigator, library.exercises, screen.opensSettings) }
        Page.Progress -> Titled("Progress") { ProgressScreen(state, navigator, library.statistics, screen.opensStudyDays) }
        Page.Settings -> Titled("Settings") { SettingsScreen(state) }
    }
}

/**
 * On a phone the bar goes away while a page is scrolled down, and comes back when it is scrolled up:
 * the cards and decks get the whole screen. Only the learner's own scrolling counts, not flings.
 */
@Composable
private fun rememberHidesBarOnScroll(suiteState: NavigationSuiteScaffoldState, compactBar: Boolean, scope: CoroutineScope): NestedScrollConnection =
    remember(compactBar) {
        object : NestedScrollConnection {
            override fun onPreScroll(available: Offset, source: NestedScrollSource): Offset {
                if (!compactBar || source != NestedScrollSource.UserInput) {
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

/** A page opened from Learn on a phone: its title line shows the way back to Learn. Elsewhere, the page. */
@Composable
private fun OpenedFromLearn(compactBar: Boolean, back: () -> Unit, content: @Composable () -> Unit) {
    if (!compactBar) {
        content()
        return
    }

    CompositionLocalProvider(LocalCloseToLearn provides back) { content() }
}

/** A page with its name above it, in the same large type as Cards and Decks. */
@Composable
private fun Titled(title: String, content: @Composable () -> Unit) {
    Column(Modifier.fillMaxSize()) {
        PageHeader(title)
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
