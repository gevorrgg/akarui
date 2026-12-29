package app.akarui.android.ui.exercises

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import app.akarui.android.AppState
import app.akarui.android.protocol.ExerciseInfo
import app.akarui.android.protocol.PracticeLibrary
import app.akarui.android.ui.learn.PracticeEditorSheet
import app.akarui.android.protocol.NamedChoice
import app.akarui.android.protocol.ProfilesState
import app.akarui.android.protocol.RepeatsState
import app.akarui.android.protocol.SessionTypeDetail
import app.akarui.android.protocol.SettingsSection
import app.akarui.android.protocol.SettingsState
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.components.PageHeader
import app.akarui.android.ui.components.sideSlide
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.PageProjection
import app.akarui.android.ui.rememberProjection
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.launch
import kotlinx.serialization.builtins.ListSerializer

/** Everything the Exercises pages show, read from the engine in one go. */
internal data class ExercisesState(
    val profiles: ProfilesState,
    val exercises: List<ExerciseInfo>,
    val settings: SettingsState,
    /** The kinds of exercise, in the engine's order, with what each trains. */
    val categories: List<NamedChoice>,
    /** The cards marked "Repeat more often", and those often missed. */
    val repeats: RepeatsState,
    val practice: PracticeLibrary,
) {
    /** The settings sections that shape every session, shown at the end of Exercise Settings. */
    val learningSections: List<SettingsSection>
        get() = settings.sections.filter { it.isForLearning }

    /** The name of the session type Start Learning uses. */
    val activeSessionTypeName: String
        get() = profiles.profiles.firstOrNull { it.id == profiles.activeProfileId }?.name ?: "the session type in use"

    /** The exercises that can be asked with the chosen script. */
    val exercisesForTheScript: List<ExerciseInfo>
        get() = exercises.filter { it.suitsScript }

    /** The exercises of one kind that can be asked with the chosen script, in the engine's order. */
    fun exercises(category: String): List<ExerciseInfo> = exercises.filter { it.category == category && it.suitsScript }

    /** As [exercises], liked ones first and disliked ones last. */
    fun exercisesLikedFirst(category: String): List<ExerciseInfo> = exercises(category).sortedBy(::likingOrder)

    private fun likingOrder(exercise: ExerciseInfo): Int = when (exercise.preference) {
        "like" -> 0
        "dislike" -> 2
        else -> 1
    }
}

/**
 * A page opened below the Exercises list. Pages are remembered by their saved name, so the learner
 * comes back to the same page after the screen turns.
 */
internal sealed interface ExercisesSubpage {
    val savedName: String

    /** One kind of exercise, with every exercise of it. */
    data class Category(val category: String) : ExercisesSubpage {
        override val savedName = "category:$category"
    }

    /** Everything that shapes automatic sessions. */
    data object Settings : ExercisesSubpage {
        override val savedName = "settings"
    }

    /** The cards repeated more often, and those often missed. */
    data object DifficultCards : ExercisesSubpage {
        override val savedName = "difficult-cards"
    }

    /** Which characters the session type takes, in which order, and which skills. */
    data object Characters : ExercisesSubpage {
        override val savedName = "characters"
    }

    /** Every exercise of the session type, each on or off. */
    data object ExerciseList : ExercisesSubpage {
        override val savedName = "exercises"
    }

    companion object {
        fun fromSavedName(savedName: String): ExercisesSubpage = when {
            savedName.startsWith("category:") -> Category(savedName.substringAfter(':'))
            savedName == Settings.savedName -> Settings
            savedName == DifficultCards.savedName -> DifficultCards
            savedName == Characters.savedName -> Characters
            else -> ExerciseList
        }
    }
}

/**
 * What can be practised, as on the Mac: a list of sessions and exercises, each started with a tap,
 * and beside the title a gear that opens every setting of automatic sessions.
 */
@Composable
internal fun ExercisesScreen(
    state: AppState,
    navigator: Navigator,
    projection: PageProjection<ExercisesState>,
    close: () -> Unit,
    opensSettings: Boolean,
    onSettingsShown: () -> Unit,
) {
    val settings = state.settingsPage ?: return
    val loaded = rememberProjection(projection, state.marks.version) { loadExercisesState(state, settings) }
    ShowLoaded(loaded) { shown ->
        ExercisesPages(state, navigator, shown.copy(settings = settings), close, opensSettings, onSettingsShown)
    }
}

private suspend fun loadExercisesState(state: AppState, settings: SettingsState): ExercisesState {
    val profiles = state.engine.send("profiles", arguments(), ProfilesState.serializer())
    val exercises = state.engine.send("exercises", arguments(), ListSerializer(ExerciseInfo.serializer()))
    val activeSessionType = state.engine.send("profile.get", arguments("id" to profiles.activeProfileId), SessionTypeDetail.serializer())
    val repeats = state.engine.send("repeats", arguments(), RepeatsState.serializer())

    val practice = state.engine.send("quick.list", arguments(), PracticeLibrary.serializer())
    return ExercisesState(profiles, exercises, settings, activeSessionType.categories, repeats, practice)
}

/**
 * The Exercises list and the pages opened from it, one above the other: the system back gesture
 * returns to the page below. A like or dislike shows at once and is then replaced by what the engine saved.
 */
@Composable
private fun ExercisesPages(
    state: AppState, navigator: Navigator, loaded: ExercisesState, close: () -> Unit,
    opensSettings: Boolean, onSettingsShown: () -> Unit,
) {
    var openSubpageNames by rememberSaveable {
        mutableStateOf(if (opensSettings) listOf(ExercisesSubpage.Settings.savedName) else emptyList())
    }
    LaunchedEffect(opensSettings) {
        if (opensSettings) {
            openSubpageNames = listOf(ExercisesSubpage.Settings.savedName)
            onSettingsShown()
        }
    }
    var exercises by remember(loaded) { mutableStateOf(loaded.exercises) }
    val shown = loaded.copy(exercises = exercises)
    val scope = rememberCoroutineScope()

    fun open(subpage: ExercisesSubpage) {
        if (openSubpageNames.lastOrNull() == subpage.savedName) return
        openSubpageNames = openSubpageNames + subpage.savedName
    }

    fun back() {
        openSubpageNames = openSubpageNames.dropLast(1)
    }

    fun changePreference(exercise: ExerciseInfo, preference: String) {
        val previous = exercises
        exercises = exercises.map { if (it.id == exercise.id) it.copy(preference = preference) else it }

        scope.launch {
            val saved = state.attempt("Saving how you like “${exercise.name}”") {
                state.engine.send("exercise.prefer", arguments("id" to exercise.id, "preference" to preference), ListSerializer(ExerciseInfo.serializer()))
            }

            exercises = saved ?: previous
            if (saved != null) state.sessionTypesChanged()
        }
    }

    BackHandler(enabled = openSubpageNames.isNotEmpty()) { back() }

    val activeSessionTypeId = shown.profiles.activeProfileId
    var editingPractice by rememberSaveable { mutableStateOf<String?>(null) }
    val pins = PinActions(shown.practice.pinned.map { it.id }) { editingPractice = it }
    editingPractice?.let { requested ->
        PracticeEditorSheet(state, shown.practice, requested) { editingPractice = null }
    }

    val pages = rememberSaveableStateHolder()
    val motion = Akarui.appearance.usesAnimations
    AnimatedContent(
        targetState = openSubpageNames,
        transitionSpec = { sideSlide(targetState.size > initialState.size, motion, 5, 200, 180) },
        label = "exercise details",
    ) { path ->
        pages.SaveableStateProvider(path.lastOrNull() ?: "library") {
            when (val subpage = path.lastOrNull()?.let(ExercisesSubpage::fromSavedName)) {
                null -> ExercisesHome(shown, navigator, pins, close, open = ::open, changePreference = ::changePreference)
                is ExercisesSubpage.Category -> {
                    val category = shown.categories.firstOrNull { it.value == subpage.category }
                        ?: NamedChoice(subpage.category, subpage.category)
                    Subpage(category.label, ::back) { ExerciseCategoryPage(shown, category, navigator, ::changePreference, pins) }
                }
                ExercisesSubpage.DifficultCards -> Subpage("Difficult cards", ::back) {
                    DifficultCardsPage(state, shown.repeats, navigator, pins)
                }
                ExercisesSubpage.Settings -> Subpage("Exercise Settings", ::back) {
                    ExerciseSettingsPage(state, shown, open = ::open)
                }
                ExercisesSubpage.Characters -> Subpage("Characters", ::back) {
                    WithSessionType(state, activeSessionTypeId) { editing -> SessionCharactersPage(editing) }
                }
                ExercisesSubpage.ExerciseList -> Subpage("Exercises", ::back) {
                    WithSessionType(state, activeSessionTypeId) { editing -> SessionExercisesPage(shown, editing) }
                }
            }
        }
    }
}

/** The Back button stays visible even at the bottom of a long settings list. */
@Composable
private fun Subpage(title: String, back: () -> Unit, content: @Composable () -> Unit) {
    Column(Modifier.fillMaxSize()) {
        PageHeader(title, leading = {
            IconButton(onClick = back) {
                Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back", tint = Akarui.colors.ink)
            }
        })
        Page { content() }
    }
}
