package app.akarui.android.protocol

import kotlinx.serialization.json.Json

/**
 * How the engine's JSON is read: questions and prompts are told apart by their "kind", and fields
 * an older app does not know yet are ignored, so a newer engine never breaks it.
 */
val EngineJson: Json = Json {
    classDiscriminator = "kind"
    ignoreUnknownKeys = true
    explicitNulls = false
    coerceInputValues = true
    encodeDefaults = true
}
