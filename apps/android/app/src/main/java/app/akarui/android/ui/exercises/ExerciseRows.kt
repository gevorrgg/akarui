package app.akarui.android.ui.exercises

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material.icons.filled.Favorite
import androidx.compose.material.icons.outlined.PlayArrow
import androidx.compose.material.icons.filled.PushPin
import androidx.compose.material.icons.outlined.PushPin
import androidx.compose.material.icons.filled.ThumbDown
import androidx.compose.material.icons.outlined.FavoriteBorder
import androidx.compose.material.icons.outlined.ThumbDown
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.ExerciseInfo
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui

/** Hairline between neighbours; align with the labels rather than drawing through the icons. */
@Composable
internal fun ExerciseDivider() {
    HorizontalDivider(Modifier.padding(start = 56.dp), thickness = 0.5.dp, color = Akarui.colors.ghost)
}

/** Shown instead of a description when an exercise needs speech the device cannot make. */
internal const val NEEDS_JAPANESE_VOICE = "Needs a Japanese voice on this device"

/** A row that starts something when tapped: its icon, what it is, a badge, and a play sign. */
@Composable
internal fun LaunchRow(icon: ExerciseIcon, title: String, detail: String, badge: String?, start: () -> Unit) {
    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .clip(RoundedCornerShape(12.dp))
            .clickable(role = Role.Button, onClickLabel = "Start", onClick = start)
            .padding(horizontal = 8.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        icon.Tile()
        TitleAndDetail(title, detail, Modifier.weight(1f))

        if (badge != null) {
            Badge(badge)
        }

        Icon(Icons.Outlined.PlayArrow, contentDescription = null, tint = Akarui.colors.muted.copy(alpha = 0.6f), modifier = Modifier.size(16.dp))
    }
}

/** A row that opens a page: what it is, and its current value beside the arrow. */
@Composable
internal fun LinkRow(title: String, detail: String, value: String = "", icon: ExerciseIcon? = null, open: () -> Unit) {
    // With an icon it lines up with the rows that start sessions; without, with the settings rows.
    val sidePadding = if (icon != null) 8.dp else 0.dp

    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .clip(RoundedCornerShape(12.dp))
            .clickable(role = Role.Button, onClick = open)
            .padding(horizontal = sidePadding, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        icon?.Tile()
        TitleAndDetail(title, detail, Modifier.weight(1f))

        if (value.isNotEmpty()) {
            MutedText(value)
        }

        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = null, tint = Akarui.colors.muted)
    }
}

/** One exercise: tapped, it starts a session of only it; beside it, the heart and the thumbs-down. */
@Composable
internal fun ExerciseLaunchRow(exercise: ExerciseInfo, navigator: Navigator, changePreference: ChangePreference, pins: PinActions) {
    val detail = if (exercise.canBeHeard) exercise.description.ifEmpty { exercise.trains } else NEEDS_JAPANESE_VOICE
    val titleColor = if (exercise.canBeHeard) Akarui.colors.ink else Akarui.colors.muted

    Row(
        Modifier
            .fillMaxWidth()
            .heightIn(min = Akarui.appearance.rowHeight)
            .clip(RoundedCornerShape(12.dp))
            .clickable(enabled = exercise.canBeHeard, role = Role.Button, onClickLabel = "Start") {
                navigator.startSession(focus = SessionFocus(exerciseId = exercise.id))
            }
            .padding(start = 8.dp, top = 4.dp, bottom = 4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        ExerciseIcon(exerciseGlyph(exercise.id)).Tile()
        TitleAndDetail(exercise.name, detail, Modifier.weight(1f).padding(start = 12.dp), titleColor)
        if (exercise.canBeHeard || exercise.id in pins.ids) PinButton(exercise.id, exercise.name, pins)
        LikeButton(exercise, changePreference)
        DislikeButton(exercise, changePreference)
    }
}

internal class PinActions(val ids: List<String>, val edit: (String) -> Unit)

@Composable
internal fun PinButton(id: String, name: String, pins: PinActions) {
    val pinned = id in pins.ids
    IconButton(onClick = { pins.edit(id) }) {
        Icon(
            if (pinned) Icons.Filled.PushPin else Icons.Outlined.PushPin,
            contentDescription = if (pinned) "Replace $name in Quick Practice" else "Pin $name",
            tint = if (pinned) Akarui.colors.accent else Akarui.colors.muted,
            modifier = Modifier.size(20.dp),
        )
    }
}

/** The heart: likes the exercise, or, when it is already liked, takes the like back. */
@Composable
private fun LikeButton(exercise: ExerciseInfo, changePreference: ChangePreference) {
    val isLiked = exercise.preference == "like"

    IconButton(onClick = { changePreference(exercise, if (isLiked) "neutral" else "like") }) {
        Icon(
            if (isLiked) Icons.Filled.Favorite else Icons.Outlined.FavoriteBorder,
            contentDescription = if (isLiked) "Liked ${exercise.name}. Tap to undo." else "Like ${exercise.name}",
            tint = if (isLiked) Akarui.colors.accent else Akarui.colors.muted.copy(alpha = 0.7f),
            modifier = Modifier.size(20.dp),
        )
    }
}

/** The thumbs-down: dislikes the exercise, or, when it is already disliked, takes the dislike back. */
@Composable
private fun DislikeButton(exercise: ExerciseInfo, changePreference: ChangePreference) {
    val isDisliked = exercise.preference == "dislike"

    IconButton(onClick = { changePreference(exercise, if (isDisliked) "neutral" else "dislike") }) {
        Icon(
            if (isDisliked) Icons.Filled.ThumbDown else Icons.Outlined.ThumbDown,
            contentDescription = if (isDisliked) "Disliked ${exercise.name}. Tap to undo." else "Dislike ${exercise.name}",
            tint = if (isDisliked) Akarui.colors.ink else Akarui.colors.muted.copy(alpha = 0.7f),
            modifier = Modifier.size(20.dp),
        )
    }
}

/** A row's title, with its smaller grey description below when there is one. */
@Composable
internal fun TitleAndDetail(title: String, detail: String, modifier: Modifier = Modifier, titleColor: Color = Akarui.colors.ink) {
    Column(modifier) {
        Text(title, color = titleColor)

        if (detail.isNotEmpty()) {
            MutedText(detail, fontSize = 13.sp)
        }
    }
}

/** A small grey capsule with a word in it, such as "Start Learning" beside the session type in use. */
@Composable
private fun Badge(text: String) {
    Text(
        text,
        fontSize = 12.sp,
        color = Akarui.colors.muted,
        modifier = Modifier
            .background(Akarui.colors.ghost.copy(alpha = 0.5f), RoundedCornerShape(50))
            .padding(horizontal = 8.dp, vertical = 2.dp),
    )
}
