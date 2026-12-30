package app.akarui.android.ui

import android.animation.ValueAnimator
import android.content.Context
import android.content.res.Configuration
import android.graphics.drawable.Drawable
import android.os.Build
import android.view.ViewTreeObserver
import androidx.activity.ComponentActivity
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.staticCompositionLocalOf
import app.akarui.android.AppState
import app.akarui.android.R

/** Show one launch surface while the restored destination replaces loading rows with real content. */
internal class FirstFrame {
    private var pending = 0
    private var committed = false
    var revealed = false
        private set

    fun contentComposed() { committed = true }
    fun beginLoading() { pending++ }
    fun finishLoading() { pending-- }

    /** Run only at pre-draw, after the Compose tree and its subcompositions have committed. */
    fun shouldDraw(hasProblem: Boolean): Boolean {
        if (committed && (pending == 0 || hasProblem)) revealed = true
        return revealed
    }
}

internal val LocalFirstFrame = staticCompositionLocalOf<FirstFrame?> { null }

/** A pre-draw before the first composition must not admit an empty window. */
@Composable
internal fun FirstContentComposed() {
    val firstFrame = LocalFirstFrame.current ?: return
    if (!firstFrame.revealed) SideEffect { firstFrame.contentComposed() }
}

/** A discarded request cannot block the next page. Normal loading UI after launch is unaffected. */
@Composable
internal fun AwaitFirstContent() {
    val firstFrame = LocalFirstFrame.current ?: return
    if (firstFrame.revealed) return
    DisposableEffect(firstFrame) {
        firstFrame.beginLoading()
        onDispose { firstFrame.finishLoading() }
    }
}

/** Let Android present the first real frame, including an error if opening failed.
 * A one-shot draw listener avoids a clock, a minimum display time or a replay on resume.
 */
internal fun ComponentActivity.keepLaunchWindow(state: AppState, launchIsDark: Boolean): FirstFrame {
    val firstFrame = FirstFrame()
    val decor = window.decorView
    val legacyLaunch = if (Build.VERSION.SDK_INT < 31) legacyLaunchDrawable(launchIsDark) else null
    if (legacyLaunch != null) decor.overlay.add(legacyLaunch)
    decor.viewTreeObserver.addOnPreDrawListener(object : ViewTreeObserver.OnPreDrawListener {
        override fun onPreDraw(): Boolean {
            if (!firstFrame.shouldDraw(state.problem.value != null)) {
                // The system splash stays up when drawing is blocked. On older releases
                // the window itself must draw, with the launch drawable above the page.
                if (legacyLaunch == null) return false
                legacyLaunch.setBounds(0, 0, decor.width, decor.height)
                return true
            }
            if (legacyLaunch != null) decor.overlay.remove(legacyLaunch)
            decor.viewTreeObserver.removeOnPreDrawListener(this)
            return true
        }
    })
    if (Build.VERSION.SDK_INT >= 31) {
        splashScreen.setOnExitAnimationListener { splash ->
            if (state.appearance.value?.usesAnimations == true && ValueAnimator.areAnimatorsEnabled()) {
                splash.animate().alpha(0f).setDuration(150).withEndAction { splash.remove() }.start()
            } else {
                splash.remove()
            }
        }
    }
    return firstFrame
}

/** Android 8–11 always resolve their process-external preview against the device theme.
 * Resolve the same native drawable locally instead, without overriding the activity's
 * configuration: Device mode must still track system changes while the app is open.
 */
internal fun Context.legacyLaunchDrawable(isDark: Boolean): Drawable {
    val nightConfiguration = Configuration().apply {
        uiMode = if (isDark) Configuration.UI_MODE_NIGHT_YES else Configuration.UI_MODE_NIGHT_NO
    }
    return requireNotNull(createConfigurationContext(nightConfiguration).getDrawable(R.drawable.launch_window))
}
