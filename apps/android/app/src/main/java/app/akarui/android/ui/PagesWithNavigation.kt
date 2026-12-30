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
import androidx.compose.material.icons.automirrored.filled.MenuBook
import androidx.compose.material.icons.automirrored.outlined.MenuBook
import androidx.compose.material.icons.filled.Person
import androidx.compose.material.icons.filled.Layers
import androidx.compose.material.icons.filled.School
import androidx.compose.material.icons.outlined.Person
import androidx.compose.material.icons.outlined.Layers
import androidx.compose.material.icons.outlined.School
import androidx.compose.material3.Icon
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
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.AppState
import app.akarui.android.R
import app.akarui.android.ui.cards.CardsScreen
import app.akarui.android.ui.components.BackToProfileButton
import app.akarui.android.ui.components.PageHeader
import app.akarui.android.ui.decks.DecksScreen
import app.akarui.android.ui.exercises.ExercisesScreen
import app.akarui.android.ui.learn.LearnScreen
import app.akarui.android.ui.profile.ProfileScreen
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
    val current = rememberUpdatedState(screen)
    val colors = Akarui.colors
    val window = currentWindowAdaptiveInfoV2()
    val layout = NavigationSuiteScaffoldDefaults.calculateFromAdaptiveInfo(window)
    // Landscape phones may have a wide window and still use the compact bottom bar.
    val compactBar = layout == NavigationSuiteType.NavigationBar ||
        !window.windowSizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    val pagesInTheBar = if (compactBar) Page.compactPages else Page.sidebarPages
    val itemColors = navigationItemColors()
    val suiteState = rememberNavigationSuiteScaffoldState()
    val hidesBarOnScroll = rememberHidesBarOnScroll(suiteState, compactBar, rememberCoroutineScope())
    val library = rememberLibraryCache(state)
    val tabStates = rememberSaveableStateHolder()

    // The Exercises row is at the bottom of Profile. If the user had scrolled the bar away,
    // forcing it back on return would cover that row despite restoring the exact scroll offset.
    val returnWithoutBar = rememberSaveable { mutableStateOf(false) }
    LaunchedEffect(screen.destinationId, compactBar) {
        val returningToProfile = screen.page == Page.Profile && screen.detail == null
        val restoreHidden = returningToProfile && compactBar && returnWithoutBar.value
        if (screen.detail == null || !compactBar) returnWithoutBar.value = false
        if (restoreHidden) suiteState.snapTo(NavigationSuiteScaffoldValue.Hidden) else suiteState.show()
    }

    NavigationSuiteScaffold(
        state = suiteState,
        navigationSuiteItems = {
            for (candidate in pagesInTheBar) {
                val selected = candidate == page
                item(
                    selected = selected,
                    onClick = { if (!selected || screen.detail != null) navigate(screen.visit(candidate)) },
                    icon = { PageIcon(candidate, selected) },
                    label = {
                        // Keep whole destination names on one line at large accessibility scales.
                        Text(
                            candidate.title,
                            maxLines = 1,
                            fontWeight = if (selected) FontWeight.SemiBold else FontWeight.Normal,
                            autoSize = TextAutoSize.StepBased(
                                minFontSize = 6.sp, maxFontSize = 12.sp, stepSize = 0.5.sp,
                            ),
                        )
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
            targetState = screen,
            contentKey = { it.destinationId },
            transitionSpec = { slideBetween(initialState, targetState, usesAnimations) },
            modifier = Modifier
                .fillMaxSize()
                .then(if (page == Page.Learn) Modifier else Modifier.nestedScroll(hidesBarOnScroll))
                .windowInsetsPadding(WindowInsets.safeDrawing.only(WindowInsetsSides.Top + WindowInsetsSides.Horizontal)),
            label = "page",
        ) { shown ->
            tabStates.SaveableStateProvider(shown.destinationId) {
                PageContent(state, navigator, library, shown) { destination ->
                    if (shown != current.value) return@PageContent
                    if (shown.page == Page.Profile && shown.detail == null && destination.detail != null) {
                        returnWithoutBar.value = compactBar && suiteState.targetValue == NavigationSuiteScaffoldValue.Hidden
                    }
                    navigate(destination)
                }
            }
        }
    }
}

/** The destination's saved state belongs to its name, never its position in a particular layout. */
@Composable
private fun PageContent(
    state: AppState,
    navigator: Navigator,
    library: LibraryCache,
    screen: Screen.OnPage,
    navigate: (Screen.OnPage) -> Unit,
) {
    val back: () -> Unit = { screen.back()?.let(navigate) }
    when (screen.page) {
        Page.Learn -> LearnScreen(state, navigator, library.home) {
            navigate(screen.visit(Page.Profile, opensStudyDays = true))
        }
        Page.Cards -> CardsScreen(state, navigator, library)
        Page.Decks -> DecksScreen(state, navigator, library)
        Page.Reading -> ReadingScreen(state, navigator, library)
        Page.Profile -> when (screen.detail) {
            null -> ProfileScreen(
                state, navigator, library.statistics, screen.opensStudyDays,
                onCalendarShown = { navigate(screen.copy(opensStudyDays = false)) },
                open = { navigate(screen.openDetail(it)) },
            )
            ProfileDetail.Settings -> Column(Modifier.fillMaxSize()) {
                PageHeader("Settings", leading = { BackToProfileButton(back) })
                Box(Modifier.weight(1f)) { SettingsScreen(state) }
            }
            ProfileDetail.Exercises -> ExercisesScreen(
                state, navigator, library.exercises, back,
                opensSettings = screen.opensSettings,
                onSettingsShown = { navigate(screen.copy(opensSettings = false)) },
            )
        }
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

/** Use icon weight and tint instead of a background pill in the bar and rail. */
@Composable
private fun navigationItemColors(): NavigationSuiteItemColors {
    val colors = Akarui.colors

    return NavigationSuiteDefaults.itemColors(
        navigationBarItemColors = NavigationBarItemDefaults.colors(
            selectedIconColor = colors.accent,
            selectedTextColor = colors.accent,
            indicatorColor = Color.Transparent,
            unselectedIconColor = colors.muted,
            unselectedTextColor = colors.muted,
        ),
        navigationRailItemColors = NavigationRailItemDefaults.colors(
            selectedIconColor = colors.accent,
            selectedTextColor = colors.accent,
            indicatorColor = Color.Transparent,
            unselectedIconColor = colors.muted,
            unselectedTextColor = colors.muted,
        ),
    )
}

/** The cards page has 字, "character", for its icon: clearer than any abstract symbol. */
@Composable
private fun PageIcon(page: Page, selected: Boolean) {
    when (page) {
        Page.Learn -> Icon(if (selected) Icons.Filled.School else Icons.Outlined.School, contentDescription = null)
        Page.Cards -> Icon(painterResource(R.drawable.ic_cards), contentDescription = null)
        Page.Decks -> Icon(if (selected) Icons.Filled.Layers else Icons.Outlined.Layers, contentDescription = null)
        Page.Reading -> Icon(if (selected) Icons.AutoMirrored.Filled.MenuBook else Icons.AutoMirrored.Outlined.MenuBook, contentDescription = null)
        Page.Profile -> Icon(if (selected) Icons.Filled.Person else Icons.Outlined.Person, contentDescription = null)
    }
}
