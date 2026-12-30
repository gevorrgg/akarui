package app.akarui.android.ui.theme

import android.app.UiModeManager

/** The same preference drives Compose and the next launch. For an application (not
 * a system setting), Android's AUTO clears the package's night-mode override.
 */
internal enum class ThemeMode(val applicationNightMode: Int) {
    Device(UiModeManager.MODE_NIGHT_AUTO),
    Light(UiModeManager.MODE_NIGHT_NO),
    Dark(UiModeManager.MODE_NIGHT_YES);

    fun isDark(deviceIsDark: Boolean): Boolean = when (this) {
        Device -> deviceIsDark
        Light -> false
        Dark -> true
    }

    companion object {
        fun fromSetting(colorMode: String?): ThemeMode = when (colorMode) {
            "light" -> Light
            "dark" -> Dark
            else -> Device
        }
    }
}
