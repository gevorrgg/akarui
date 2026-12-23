package app.akarui.android.ui.theme

import android.content.res.AssetManager
import androidx.compose.ui.graphics.Color
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.double
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive

/** The colours of one palette in one mode, as spec/design-tokens.json defines them for every platform. */
data class AkaruiColors(
    val isDark: Boolean,
    val page: Color,
    val surface: Color,
    val ink: Color,
    val muted: Color,
    val ghost: Color,
    val accent: Color,
    val accentSoft: Color,
    val onAccent: Color,
    val good: Color,
    val goodSoft: Color,
    val fair: Color,
    val fairSoft: Color,
    val missed: Color,
    val missedSoft: Color,
    val activityShades: List<Color>,
) {
    fun tone(tone: String): Color = when (tone) {
        "good" -> good
        "fair" -> fair
        else -> missed
    }

    fun toneSoft(tone: String): Color = when (tone) {
        "good" -> goodSoft
        "fair" -> fairSoft
        else -> missedSoft
    }
}

/**
 * The shared design tokens, read once from the assets (copied there from spec/ by the build), so
 * Android draws from exactly the same values as Windows, Linux and the Apple apps.
 */
class DesignTokens(private val root: JsonObject) {
    val paletteNames: List<String>
        get() = root.getValue("palettes").jsonObject.keys.toList()

    fun colors(paletteName: String, isDark: Boolean): AkaruiColors {
        val mode = if (isDark) "dark" else "light"
        val palettes = root.getValue("palettes").jsonObject
        val palette = (palettes[paletteName] ?: palettes.getValue("blue")).jsonObject.getValue(mode).jsonObject
        val semantic = root.getValue("semantic").jsonObject.getValue(mode).jsonObject
        val activity = root.getValue("activity").jsonObject.getValue(mode).jsonArray
        val usesPurpleForMistakes = paletteName == "red"

        fun palette(name: String) = parseColor(palette.getValue(name).jsonPrimitive.content)
        fun semantic(name: String) = parseColor(semantic.getValue(name).jsonPrimitive.content)

        // With the red palette, mistakes are purple so that they do not look like selections.
        val missed = if (usesPurpleForMistakes) purpleMistake(isDark) else semantic("missed")
        val missedSoft = if (usesPurpleForMistakes) purpleMistakeSoft(isDark) else semantic("missedSoft")

        return AkaruiColors(
            isDark = isDark,
            page = palette("page"),
            surface = palette("surface"),
            ink = palette("ink"),
            muted = palette("muted"),
            ghost = palette("ghost"),
            accent = palette("accent"),
            accentSoft = palette("accentSoft"),
            onAccent = palette("onAccent"),
            good = semantic("good"),
            goodSoft = semantic("goodSoft"),
            fair = semantic("fair"),
            fairSoft = semantic("fairSoft"),
            missed = missed,
            missedSoft = missedSoft,
            activityShades = activity.map { parseColor(it.jsonPrimitive.content) },
        )
    }

    fun characterSize(name: String): Float =
        root.getValue("typography").jsonObject.getValue("characterSize").jsonObject[name]?.jsonPrimitive?.double?.toFloat() ?: 96f

    fun canvasSize(name: String): Float =
        root.getValue("drawing").jsonObject.getValue("canvasSize").jsonObject[name]?.jsonPrimitive?.double?.toFloat() ?: 336f

    companion object {
        fun load(assets: AssetManager): DesignTokens {
            val text = assets.open("tokens/design-tokens.json").bufferedReader().use { it.readText() }

            return DesignTokens(Json.parseToJsonElement(text).jsonObject)
        }

        /** Reads "#rrggbb" or "#rrggbbaa". */
        fun parseColor(hex: String): Color {
            val digits = hex.removePrefix("#")
            val red = digits.substring(0, 2).toInt(16)
            val green = digits.substring(2, 4).toInt(16)
            val blue = digits.substring(4, 6).toInt(16)
            val alpha = if (digits.length == 8) digits.substring(6, 8).toInt(16) else 255

            return Color(red, green, blue, alpha)
        }

        private fun purpleMistake(isDark: Boolean) = parseColor(if (isDark) "#dba6f2" else "#7d2a96")

        private fun purpleMistakeSoft(isDark: Boolean) = parseColor(if (isDark) "#402350" else "#f4e4fa")
    }
}
