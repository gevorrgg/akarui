package app.akarui.android.protocol

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.put
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.intOrNull
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive

// Session types ("profiles" in the engine): what a session asks, how hard, and which exercises.
// See engine/core/profiles.ts and the profile commands in spec/ENGINE-PROTOCOL.md.

/**
 * One session type, kept as the JSON the engine sent so that fields a newer engine adds survive an
 * edit here. Each change gives a new value; the engine checks it when it is saved.
 */
data class SessionType(val json: JsonObject) {
    val id: String get() = text("id", "")
    val name: String get() = text("name", "")
    val description: String get() = text("description", "")
    val questionCount: Int get() = number("questionCount", 20)
    val difficulty: String get() = text("difficulty", "adaptive")
    val recallShare: Int get() = number("recallShare", 50)
    val adaptsToWeakSkills: Boolean get() = json["adaptsToWeakSkills"]?.jsonPrimitive?.booleanOrNull ?: false
    val source: String get() = text("source", "new-and-known")
    val customSymbols: String get() = text("customSymbols", "")
    val order: String get() = text("order", "recommended")
    val maximumStrokes: Int get() = number("maximumStrokes", 0)
    val skipsMastered: Boolean get() = json["skipsMastered"]?.jsonPrimitive?.booleanOrNull ?: false
    val enabledSkills: List<String> get() = texts("enabledSkills")

    fun with(key: String, value: JsonElement): SessionType = SessionType(JsonObject(json + (key to value)))
    fun with(key: String, value: String): SessionType = with(key, JsonPrimitive(value))
    fun with(key: String, value: Int): SessionType = with(key, JsonPrimitive(value))
    fun with(key: String, value: Boolean): SessionType = with(key, JsonPrimitive(value))

    fun withSkills(skills: List<String>): SessionType = with("enabledSkills", JsonArray(skills.map(::JsonPrimitive)))

    fun share(category: String): Int = entry("categoryShares", category)?.jsonPrimitive?.intOrNull ?: 0

    val totalShare: Int
        get() = (json["categoryShares"] as? JsonObject)?.values?.sumOf { it.jsonPrimitive.intOrNull ?: 0 } ?: 0

    fun withShare(category: String, share: Int): SessionType = withEntry("categoryShares", category, JsonPrimitive(share))

    fun isEnabled(exerciseId: String): Boolean = exerciseId !in texts("disabledExerciseIds")

    fun withEnabled(exerciseId: String, isEnabled: Boolean): SessionType {
        val others = texts("disabledExerciseIds").filter { it != exerciseId }
        val disabled = if (isEnabled) others else others + exerciseId

        return with("disabledExerciseIds", JsonArray(disabled.map(::JsonPrimitive)))
    }

    fun frequency(exerciseId: String): String = entry("exerciseFrequencies", exerciseId)?.jsonPrimitive?.contentOrNull ?: "normal"

    fun withFrequency(exerciseId: String, frequency: String): SessionType =
        withEntry("exerciseFrequencies", exerciseId, JsonPrimitive(frequency))

    fun exactCount(exerciseId: String): Int = entry("exactQuestionCounts", exerciseId)?.jsonPrimitive?.intOrNull ?: 0

    fun withExactCount(exerciseId: String, count: Int): SessionType =
        withEntry("exactQuestionCounts", exerciseId, JsonPrimitive(count))

    private fun text(key: String, fallback: String): String = json[key]?.jsonPrimitive?.contentOrNull ?: fallback

    private fun number(key: String, fallback: Int): Int = json[key]?.jsonPrimitive?.intOrNull ?: fallback

    private fun texts(key: String): List<String> =
        (json[key] as? JsonArray)?.mapNotNull { it.jsonPrimitive.contentOrNull }.orEmpty()

    private fun entry(objectKey: String, key: String): JsonElement? = (json[objectKey] as? JsonObject)?.get(key)

    private fun withEntry(objectKey: String, key: String, value: JsonElement): SessionType {
        val entries = (json[objectKey] as? JsonObject).orEmpty()

        return with(objectKey, JsonObject(entries + (key to value)))
    }

    companion object {
        fun from(element: JsonElement): SessionType = SessionType(element.jsonObject)
    }
}

/** A labelled engine choice: a category of exercises with what it trains, a skill, a difficulty… */
@Serializable
data class NamedChoice(val value: String, val label: String, val description: String = "")

/** The labelled choices of a session type, as the engine names them. */
@Serializable
data class SessionTypeChoices(
    val difficulty: List<NamedChoice>,
    val source: List<NamedChoice>,
    val order: List<NamedChoice>,
    val frequency: List<NamedChoice>,
)

/** Original slider positions for this type, separate from the editable profile sent back on save. */
@Serializable
data class SessionTypeRecommendations(val recallShare: Int, val categoryShares: Map<String, Int>)

/** The answer to profile.get. */
@Serializable
data class SessionTypeDetail(
    val profile: JsonObject,
    val recommended: SessionTypeRecommendations,
    val isBuiltIn: Boolean,
    val categories: List<NamedChoice>,
    val skills: List<NamedChoice>,
    val choices: SessionTypeChoices,
)

/** The answer to profile.save. */
@Serializable
data class SavedSessionType(val profile: JsonObject)

/** Extra arguments for practice and assessment. The engine owns the selection and scheduling. */
data class SessionFocus(
    val profileId: String? = null,
    val category: String? = null,
    val exerciseId: String? = null,
    val level: Int? = null,
    val quickId: String? = null,
    val words: List<String>? = null,
    val wordId: String? = null,
    val wordDeckId: String? = null,
    val difficultOnly: Boolean = false,
    val compare: List<String>? = null,
    val exam: JsonObject? = null,
    val retake: Boolean = false,
    val examMistakes: Boolean = false,
    val extraPractice: Boolean = false,
    val search: String? = null,
) {
    /** The request of "session.start": only the fields that are given. */
    fun request(onlySymbols: List<String>?): JsonObject = buildJsonObject {
        put("symbols", onlySymbols?.let { symbols -> JsonArray(symbols.map(::JsonPrimitive)) } ?: JsonNull)
        level?.let { put("level", it) }
        profileId?.let { put("profileId", it) }
        category?.let { put("category", it) }
        exerciseId?.let { put("exerciseId", it) }
        quickId?.let { put("quickId", it) }
        search?.let { put("search", it) }
        wordId?.let { put("wordId", it) }
        wordDeckId?.let { put("wordDeckId", it) }
        if (difficultOnly) put("difficultOnly", true)
        words?.let { put("words", JsonArray(it.map(::JsonPrimitive))) }
        compare?.let { put("compare", JsonArray(it.map(::JsonPrimitive))) }
        exam?.let { put("exam", it) }
        if (retake) put("retake", true)
        if (extraPractice) put("extraPractice", true)
        if (examMistakes) put("examMistakes", true)
    }
}
