package app.akarui.android.ui.exercises

import androidx.compose.foundation.layout.Row
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.ExerciseInfo
import app.akarui.android.protocol.NamedChoice
import app.akarui.android.protocol.ProfilesState
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.BackToLearnButton
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.theme.Akarui

/** Changes whether an exercise is liked, disliked or neither ("like", "dislike", "neutral"). */
internal typealias ChangePreference = (ExerciseInfo, String) -> Unit

/**
 * What can be started, as on the Mac: the session types, the JLPT levels, liked exercises, then the
 * library of exercises by kind; every row starts its session at once. The gear opens Exercise Settings.
 */
@Composable
internal fun ExercisesHome(loaded: ExercisesState, navigator: Navigator, open: (ExercisesSubpage) -> Unit, changePreference: ChangePreference) {
    Page {
        ExercisesTitleBar(openSettings = { open(ExercisesSubpage.Settings) })
        SessionTypesSection(loaded.profiles, loaded.activeSessionTypeName, navigator)
        DifficultCardsRow(loaded.repeats, open = { open(ExercisesSubpage.DifficultCards) })
        JLPTLevelsSection(loaded.activeSessionTypeName, navigator)
        FavoritesSection(loaded.exercisesForTheScript.filter { it.preference == "like" }, navigator, changePreference)
        LibrarySection(loaded, openCategory = { category -> open(ExercisesSubpage.Category(category)) })
    }
}

/** The back button to Learn, the page title, and the gear that opens Exercise Settings. */
@Composable
private fun ExercisesTitleBar(openSettings: () -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        BackToLearnButton()
        Text("Exercises", Modifier.weight(1f), fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)

        IconButton(onClick = openSettings) {
            Icon(Icons.Outlined.Settings, contentDescription = "Exercise Settings", tint = Akarui.colors.ink)
        }
    }
}

/** Every session type; the one Start Learning uses carries a badge. */
@Composable
private fun SessionTypesSection(profiles: ProfilesState, activeSessionTypeName: String, navigator: Navigator) {
    SettingsGroup("Sessions", "Start Learning uses $activeSessionTypeName. Change it in Exercise Settings.") {
        for (profile in profiles.profiles) {
            val badge = if (profile.id == profiles.activeProfileId) "Start Learning" else null

            LaunchRow(sessionTypeIcon(profile.id), profile.name, profile.description, badge) {
                navigator.startSession(focus = SessionFocus(profileId = profile.id))
            }
        }
    }
}

/** A session of only one JLPT level's kanji, from N5 (easiest) to N1. */
@Composable
private fun JLPTLevelsSection(activeSessionTypeName: String, navigator: Navigator) {
    SettingsGroup("JLPT", "Only the kanji of that level, new and known, in the mix of $activeSessionTypeName.") {
        for (level in JLPT_LEVELS_EASIEST_FIRST) {
            LaunchRow(jlptLevelIcon(level), "JLPT N$level", jlptLevelDescription(level), badge = null) {
                navigator.startSession(focus = SessionFocus(level = level))
            }
        }
    }
}

/** The liked exercises, shown only when there are some. */
@Composable
private fun FavoritesSection(likedExercises: List<ExerciseInfo>, navigator: Navigator, changePreference: ChangePreference) {
    if (likedExercises.isEmpty()) {
        return
    }

    SettingsGroup("Favorites", "Liked exercises come up more often in mixed sessions.") {
        for (exercise in likedExercises) {
            ExerciseLaunchRow(exercise, navigator, changePreference)
        }
    }
}

/** Every kind of exercise that has exercises for the chosen script, with how many it has. */
@Composable
private fun LibrarySection(loaded: ExercisesState, openCategory: (String) -> Unit) {
    SettingsGroup("Library") {
        for (category in loaded.categories) {
            val count = loaded.exercisesLikedFirst(category.value).size

            if (count > 0) {
                LinkRow(category.label, category.description, value = "$count", icon = categoryIcon(category.value)) { openCategory(category.value) }
            }
        }
    }
}

/** One kind of exercise: a row that starts a session of all of them, then the exercises of the learning plan and the extra ones. */
@Composable
internal fun ExerciseCategoryPage(loaded: ExercisesState, category: NamedChoice, navigator: Navigator, changePreference: ChangePreference) {
    SettingsGroup("") {
        LaunchRow(categoryIcon(category.value), "Practice ${category.label}", category.description, badge = null) {
            navigator.startSession(focus = SessionFocus(category = category.value))
        }
    }

    val (coreExercises, extraExercises) = loaded.exercisesLikedFirst(category.value).partition { it.isCore }

    ExerciseGroup("Main exercises", "Your sessions are made of these. A heart brings one up more often, a thumbs-down less often.", coreExercises, navigator, changePreference)
    ExerciseGroup("Extra exercises", "Tap one to practise only it. A heart brings it into your sessions too.", extraExercises, navigator, changePreference)
}

/** Exercises under a heading, each started with a tap. Nothing when there are none. */
@Composable
private fun ExerciseGroup(title: String, note: String, exercises: List<ExerciseInfo>, navigator: Navigator, changePreference: ChangePreference) {
    if (exercises.isEmpty()) {
        return
    }

    SettingsGroup(title, note) {
        for (exercise in exercises) {
            ExerciseLaunchRow(exercise, navigator, changePreference)
        }
    }
}
