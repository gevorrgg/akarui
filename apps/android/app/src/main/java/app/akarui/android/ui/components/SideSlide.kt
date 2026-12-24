package app.akarui.android.ui.components

import androidx.compose.animation.ContentTransform
import androidx.compose.animation.EnterTransition
import androidx.compose.animation.ExitTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.slideOutHorizontally
import androidx.compose.animation.togetherWith

/**
 * The new content slides in from one side by a part of the width while it fades in, and the old one
 * slides out to the other side while it fades out. Forward comes from the right, back from the left.
 *
 * - Parameter shareOfWidth: the slide covers the width divided by this, so a larger number is a shorter slide.
 * - Parameter usesAnimations: false when the learner asked for less motion; the content then changes at once.
 */
fun sideSlide(
    movesForward: Boolean,
    usesAnimations: Boolean,
    shareOfWidth: Int,
    slideMillis: Int,
    fadeInMillis: Int,
    fadeOutMillis: Int = 160,
): ContentTransform {
    if (!usesAnimations) {
        return EnterTransition.None togetherWith ExitTransition.None
    }

    val direction = if (movesForward) 1 else -1
    val entering = slideInHorizontally(tween(slideMillis)) { width -> direction * width / shareOfWidth } + fadeIn(tween(fadeInMillis))
    val leaving = slideOutHorizontally(tween(slideMillis)) { width -> -direction * width / shareOfWidth } + fadeOut(tween(fadeOutMillis))

    return entering togetherWith leaving
}
