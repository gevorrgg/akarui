package app.akarui.android

import android.content.res.Configuration
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.lifecycle.lifecycleScope
import app.akarui.android.ui.AkaruiApp
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    private val state: AppState
        get() = (application as AkaruiApplication).state

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()

        lifecycleScope.launch {
            state.start(isSystemDark(resources.configuration))
            state.syncInBackground()
        }

        setContent {
            AkaruiApp(state)
        }
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        state.useDeviceDarkMode(isSystemDark(newConfig))
    }

    override fun onStop() {
        super.onStop()
        // Leaving the app is a natural moment to hand progress to other devices.
        lifecycleScope.launch { state.syncInBackground() }
    }

    private fun isSystemDark(configuration: Configuration): Boolean {
        val nightMode = configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK

        return nightMode == Configuration.UI_MODE_NIGHT_YES
    }
}
