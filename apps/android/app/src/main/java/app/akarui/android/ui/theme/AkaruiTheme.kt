package app.akarui.android.ui.theme

import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.AnimationSpec
import androidx.compose.animation.core.snap
import androidx.compose.animation.core.tween
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.State
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp

/** Everything about how Akarui looks, from the learner's appearance settings and the design tokens. */
@Immutable
data class AkaruiAppearance(
    val colors: AkaruiColors,
    val characterFont: FontFamily,
    val characterSize: Float,
    val canvasSize: Float,
    val isCompact: Boolean,
    val usesAnimations: Boolean,
) {
    val gap: Dp get() = if (isCompact) 10.dp else 16.dp
    val rowHeight: Dp get() = if (isCompact) 42.dp else 52.dp
}

object Radius {
    val control = 12.dp
    val option = 19.dp
    val card = 28.dp
}

object Drawing {
    const val MODEL_BOX = 109f
    const val INK_WIDTH = 4.2f
    const val MODEL_STROKE_WIDTH = 3.6f
    const val GHOST_OPACITY = 0.28f
    const val STROKE_MILLISECONDS_PER_UNIT = 6
}

val LocalAkarui = staticCompositionLocalOf<AkaruiAppearance> { error("AkaruiTheme is missing.") }

/** Quick access in composables: `Akarui.colors.accent`. */
object Akarui {
    val appearance: AkaruiAppearance
        @Composable get() = LocalAkarui.current

    val colors: AkaruiColors
        @Composable get() = LocalAkarui.current.colors
}

/**
 * Applies the appearance to Material 3 and to Akarui's own components. A change of colours, such as
 * light to dark, glides over a third of a second instead of jumping.
 */
@Composable
fun AkaruiTheme(appearance: AkaruiAppearance, content: @Composable () -> Unit) {
    val animation: AnimationSpec<Color> = if (appearance.usesAnimations) tween(320) else snap()
    val target = appearance.colors

    val colors = target.copy(
        page = animated(target.page, animation).value,
        surface = animated(target.surface, animation).value,
        ink = animated(target.ink, animation).value,
        muted = animated(target.muted, animation).value,
        ghost = animated(target.ghost, animation).value,
        accent = animated(target.accent, animation).value,
        accentFill = animated(target.accentFill, animation).value,
        accentSoft = animated(target.accentSoft, animation).value,
        onAccent = animated(target.onAccent, animation).value,
    )

    val scheme = if (colors.isDark) darkScheme(colors) else lightScheme(colors)
    val shapes = Shapes(
        small = RoundedCornerShape(Radius.control),
        medium = RoundedCornerShape(Radius.option),
        large = RoundedCornerShape(Radius.card),
    )

    CompositionLocalProvider(LocalAkarui provides appearance.copy(colors = colors)) {
        MaterialTheme(colorScheme = scheme, shapes = shapes, content = content)
    }
}

@Composable
private fun animated(color: Color, animation: AnimationSpec<Color>): State<Color> =
    animateColorAsState(targetValue = color, animationSpec = animation, label = "theme colour")

private fun lightScheme(colors: AkaruiColors) = lightColorScheme(
    primary = colors.accent,
    onPrimary = colors.onAccent,
    primaryContainer = colors.accentSoft,
    onPrimaryContainer = colors.ink,
    secondary = colors.accent,
    onSecondary = colors.onAccent,
    secondaryContainer = colors.accentSoft,
    onSecondaryContainer = colors.ink,
    background = colors.page,
    onBackground = colors.ink,
    surface = colors.page,
    onSurface = colors.ink,
    surfaceVariant = colors.surface,
    onSurfaceVariant = colors.muted,
    surfaceContainer = colors.surface,
    surfaceContainerLow = colors.surface,
    surfaceContainerHigh = colors.surface,
    outline = colors.ghost,
    outlineVariant = colors.ghost,
    error = colors.missed,
    errorContainer = colors.missedSoft,
)

private fun darkScheme(colors: AkaruiColors) = darkColorScheme(
    primary = colors.accent,
    onPrimary = colors.onAccent,
    primaryContainer = colors.accentSoft,
    onPrimaryContainer = colors.ink,
    secondary = colors.accent,
    onSecondary = colors.onAccent,
    secondaryContainer = colors.accentSoft,
    onSecondaryContainer = colors.ink,
    background = colors.page,
    onBackground = colors.ink,
    surface = colors.page,
    onSurface = colors.ink,
    surfaceVariant = colors.surface,
    onSurfaceVariant = colors.muted,
    surfaceContainer = colors.surface,
    surfaceContainerLow = colors.surface,
    surfaceContainerHigh = colors.surface,
    outline = colors.ghost,
    outlineVariant = colors.ghost,
    error = colors.missed,
    errorContainer = colors.missedSoft,
)
