package app.akarui.android.ui

import android.app.UiModeManager
import app.akarui.android.ui.theme.ThemeMode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ThemeModeTest {
    @Test fun explicitChoiceOverridesTheDeviceForLaunchAndCompose() {
        val light = ThemeMode.fromSetting("light")
        val dark = ThemeMode.fromSetting("dark")
        assertEquals(UiModeManager.MODE_NIGHT_NO, light.applicationNightMode)
        assertFalse(light.isDark(deviceIsDark = true))
        assertEquals(UiModeManager.MODE_NIGHT_YES, dark.applicationNightMode)
        assertTrue(dark.isDark(deviceIsDark = false))
    }

    @Test fun deviceAndMissingChoicesFollowTheSystemRatherThanPinningItsLastColour() {
        for (setting in listOf("device", null, "unknown")) {
            val mode = ThemeMode.fromSetting(setting)
            assertEquals(UiModeManager.MODE_NIGHT_AUTO, mode.applicationNightMode)
            assertFalse(mode.isDark(deviceIsDark = false))
            assertTrue(mode.isDark(deviceIsDark = true))
        }
    }
}
