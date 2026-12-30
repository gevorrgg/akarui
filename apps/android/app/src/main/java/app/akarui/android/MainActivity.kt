package app.akarui.android

import android.app.UiModeManager
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.res.Configuration
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.runtime.CompositionLocalProvider
import androidx.lifecycle.lifecycleScope
import app.akarui.android.ui.AkaruiApp
import app.akarui.android.ui.LocalFirstFrame
import app.akarui.android.ui.keepLaunchWindow
import app.akarui.android.ui.styleSystemBars
import app.akarui.android.ui.theme.ThemeMode
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.mapNotNull
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    private val state: AppState
        get() = (application as AkaruiApplication).state

    override fun onCreate(savedInstanceState: Bundle?) {
        // The brush belongs only to the launch surface, never to the page behind it.
        setTheme(R.style.Theme_Akarui)
        super.onCreate(savedInstanceState)
        val windowIsDark = isSystemDark(resources.configuration)
        // The process can outlive the activity and miss a system change while no window exists.
        state.useDeviceDarkMode(windowIsDark)
        val launchIsDark = state.appearance.value?.colors?.isDark ?: if (Build.VERSION.SDK_INT >= 31) {
            windowIsDark
        } else {
            ThemeMode.fromSetting(state.preferences.launchColorMode).isDark(windowIsDark)
        }
        styleSystemBars(launchIsDark)
        val firstFrame = if (state.startup.value == StartupState.Opening) keepLaunchWindow(state, launchIsDark) else null
        followLaunchTheme()

        // In debug builds, `--es AkaruiStartPage Reading` and `--es AkaruiOpenReadingText <uid>` open a
        // page or a text at launch, so that they can be looked at in checks (as on the Mac and iPhone).
        readCheckExtras(intent)

        lifecycleScope.launch {
            state.start(isSystemDark(resources.configuration))
            state.syncInBackground()
        }

        setContent {
            CompositionLocalProvider(LocalFirstFrame provides firstFrame) { AkaruiApp(state) }
        }
    }

    /** Observe the authoritative setting, including imports and sync. Android 12+ persists
     * this for the system splash before our process starts. Never change the device theme.
     */
    private fun followLaunchTheme() {
        lifecycleScope.launch {
            state.settings.mapNotNull { it?.appearance?.colorMode }.distinctUntilChanged().collect { colorMode ->
                if (Build.VERSION.SDK_INT >= 31) {
                    val mode = ThemeMode.fromSetting(colorMode)
                    getSystemService(UiModeManager::class.java)?.setApplicationNightMode(mode.applicationNightMode)
                } else {
                    state.preferences.launchColorMode = colorMode
                }
            }
        }
    }

    private fun readCheckExtras(intent: Intent) {
        if (!BuildConfig.DEBUG) return
        state.launchPage = intent.getStringExtra("AkaruiStartPage")
        state.reading.pendingText = intent.getStringExtra("AkaruiOpenReadingText")
        if (state.reading.pendingText != null && state.launchPage == null) state.launchPage = "Reading"
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        readCheckExtras(intent)
        if (BuildConfig.DEBUG && state.launchPage != null) recreate()
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        state.useDeviceDarkMode(isSystemDark(newConfig))
    }

    private val clockChanges = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) = state.refreshStudyDay()
    }

    override fun onStart() {
        super.onStart()
        registerReceiver(clockChanges, IntentFilter().apply {
            addAction(Intent.ACTION_DATE_CHANGED)
            addAction(Intent.ACTION_TIME_CHANGED)
            addAction(Intent.ACTION_TIMEZONE_CHANGED)
        })
    }

    override fun onResume() {
        super.onResume()
        state.refreshStudyDay()
        lifecycleScope.launch(Dispatchers.IO) { state.speech.refreshVoices() }
    }

    override fun onStop() {
        unregisterReceiver(clockChanges)
        super.onStop()
        // Leaving the app is a natural moment to hand progress to other devices.
        lifecycleScope.launch { state.syncInBackground() }
    }

    private fun isSystemDark(configuration: Configuration): Boolean {
        val nightMode = configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK

        return nightMode == Configuration.UI_MODE_NIGHT_YES
    }
}
