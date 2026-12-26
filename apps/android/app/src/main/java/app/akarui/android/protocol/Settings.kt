package app.akarui.android.protocol

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

// The learner's settings as the engine keeps them. See engine/core/settings.ts.

@Serializable
data class StudySettings(
    val script: String,
    /** A manual choice can end the course without changing the current script. */
    val followsKanaCourse: Boolean = false,
    val levels: List<Int> = emptyList(),
    val kanaGroups: List<String> = emptyList(),
    val newPerDay: Int,
    val questionsPerDay: Int,
    val desiredRetention: Double,
    val relearningMinutes: Int,
    val longestIntervalDays: Int,
    val questionsBeforeRetry: Int,
)

@Serializable
data class AppearanceSettings(
    val colorMode: String,
    val palette: String,
    val characterFont: String,
    val characterSize: String,
    val layout: String,
    val usesAnimations: Boolean,
)

@Serializable
data class SoundSettings(
    val playsAutomatically: Boolean,
    val speed: Double,
    val repetitions: Int,
    val voiceName: String = "",
    val playsEffects: Boolean,
)

@Serializable
data class CardSettings(
    val showsMeaning: Boolean,
    val showsReadings: Boolean,
    val showsRomaji: Boolean,
    val readingOrder: String,
)

@Serializable
data class DrawingSettings(
    val showsGrid: Boolean,
    val helpsWithOrder: Boolean,
    val showsDirection: Boolean,
    val judging: String,
    val strictness: String,
    val canvasSize: String,
    val clearsAutomatically: Boolean,
)

@Serializable
data class Settings(
    val study: StudySettings,
    val appearance: AppearanceSettings,
    val sound: SoundSettings,
    val card: CardSettings,
    val drawing: DrawingSettings,
)

/** The settings page: the typed values, the same values as raw JSON for the controls, and the sections. */
@Serializable
data class SettingsState(val values: JsonObject, val sections: List<SettingsSection>)

@Serializable
data class SettingsValues(val values: JsonObject)
