package app.akarui.android.ui.exercises

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import app.akarui.android.protocol.ExerciseInfo
import app.akarui.android.protocol.NamedChoice
import app.akarui.android.protocol.ProfilesState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.BackToProfileButton
import app.akarui.android.ui.components.PageHeader
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.theme.Akarui

/** Changes whether an exercise is liked, disliked or neither ("like", "dislike", "neutral"). */
internal typealias ChangePreference = (ExerciseInfo, String) -> Unit

/**
 * What can be started, as on the Mac: the session types, liked exercises, then the
 * library of exercises by kind; every row starts its session at once. The gear opens Exercise Settings.
 */
@Composable
internal fun ExercisesHome(loaded: ExercisesState, navigator: Navigator, pins: PinActions, back: () -> Unit, open: (ExercisesSubpage) -> Unit, changePreference: ChangePreference) {
    Column(Modifier.fillMaxSize()) {
        PageHeader("Exercises", leading = { BackToProfileButton(back) }) {
            IconButton(onClick = { open(ExercisesSubpage.Settings) }) {
                Icon(Icons.Outlined.Settings, contentDescription = "Exercise Settings", tint = Akarui.colors.ink)
            }
        }
        Page {
            SessionTypesSection(loaded.profiles, loaded.activeSessionTypeName, navigator)
            DifficultCardsRow(open = { open(ExercisesSubpage.DifficultCards) })
            FavoritesSection(loaded.exercisesForTheScript.filter { it.preference == "like" }, navigator, changePreference, pins)
            LibrarySection(loaded, openCategory = { category -> open(ExercisesSubpage.Category(category)) })
        }
    }
}

/** Every session type; the one Start Learning uses carries a badge. */
@Composable
private fun SessionTypesSection(profiles: ProfilesState, activeSessionTypeName: String, navigator: Navigator) {
    SettingsGroup("Sessions", "Start Learning uses $activeSessionTypeName. Change it in Exercise Settings.") {
        for ((index, profile) in profiles.profiles.withIndex()) {
            if (index > 0) ExerciseDivider()
            val badge = if (profile.id == profiles.activeProfileId) "Start Learning" else null

            LaunchRow(sessionTypeIcon(profile.id), profile.name, profile.description, badge) {
                navigator.startSession(focus = SessionFocus(profileId = profile.id))
            }
        }
    }
}

/** The liked exercises, shown only when there are some. */
@Composable
private fun FavoritesSection(likedExercises: List<ExerciseInfo>, navigator: Navigator, changePreference: ChangePreference, pins: PinActions) {
    if (likedExercises.isEmpty()) {
        return
    }

    SettingsGroup("Favorites", "Liked exercises come up more often in mixed sessions.") {
        for ((index, exercise) in likedExercises.withIndex()) {
            if (index > 0) ExerciseDivider()
            ExerciseLaunchRow(exercise, navigator, changePreference, pins)
        }
    }
}

/** Every kind of exercise that has exercises for the chosen script, with how many it has. */
@Composable
private fun LibrarySection(loaded: ExercisesState, openCategory: (String) -> Unit) {
    SettingsGroup("Library") {
        var first = true
        for (category in loaded.categories) {
            val count = loaded.exercisesLikedFirst(category.value).size

            if (count > 0) {
                if (!first) ExerciseDivider()
                first = false
                LinkRow(category.label, category.description, value = "$count", icon = categoryIcon(category.value)) { openCategory(category.value) }
            }
        }
    }
}

/** One kind of exercise: a row that starts a session of all of them, then the exercises of the learning plan and the extra ones. */
@Composable
internal fun ExerciseCategoryPage(loaded: ExercisesState, category: NamedChoice, navigator: Navigator, changePreference: ChangePreference, pins: PinActions) {
    SettingsGroup("") {
        LaunchRow(categoryIcon(category.value), "Practice ${category.label}", category.description, badge = null) {
            navigator.startSession(focus = SessionFocus(category = category.value))
        }
    }

    val (coreExercises, extraExercises) = loaded.exercisesLikedFirst(category.value).partition { it.isCore }

    ExerciseGroup("Main exercises", "Your sessions are made of these. A heart brings one up more often, a thumbs-down less often.", coreExercises, navigator, changePreference, pins)
    ExerciseGroup("Extra exercises", "Tap one to practise only it. A heart brings it into your sessions too.", extraExercises, navigator, changePreference, pins)
}

/** Exercises under a heading, each started with a tap. Nothing when there are none. */
@Composable
private fun ExerciseGroup(title: String, note: String, exercises: List<ExerciseInfo>, navigator: Navigator, changePreference: ChangePreference, pins: PinActions) {
    if (exercises.isEmpty()) {
        return
    }

    SettingsGroup(title, note) {
        for ((index, exercise) in exercises.withIndex()) {
            if (index > 0) ExerciseDivider()
            ExerciseLaunchRow(exercise, navigator, changePreference, pins)
        }
    }
}
