package app.akarui.android.ui.profile

import androidx.compose.foundation.Image
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Checklist
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.StatisticsState
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.PageProjection
import app.akarui.android.ui.ProfileDetail
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.Page
import app.akarui.android.ui.components.PageHeader
import app.akarui.android.ui.exercises.ExerciseIcon
import app.akarui.android.ui.exercises.LinkRow
import app.akarui.android.ui.progress.ProgressSection
import app.akarui.android.ui.settings.YourDataSection
import app.akarui.android.ui.theme.Akarui

/** One scroll surface for the learner and their statistics. The exercise library stays lazy. */
@Composable
internal fun ProfileScreen(
    state: AppState,
    navigator: Navigator,
    projection: PageProjection<StatisticsState>,
    opensStudyDays: Boolean,
    onCalendarShown: () -> Unit,
    open: (ProfileDetail) -> Unit,
) {
    var editing by rememberSaveable { mutableStateOf(false) }
    val scroll = rememberScrollState()
    val placeholderScroll = remember { ScrollState(0) }
    Column(Modifier.fillMaxSize()) {
        PageHeader("Profile") {
            IconButton(onClick = { open(ProfileDetail.Settings) }) {
                Icon(Icons.Outlined.Settings, contentDescription = "Settings", tint = Akarui.colors.ink)
            }
        }
        ProgressSection(state, navigator, projection, opensStudyDays, onCalendarShown) { loading, statistics ->
            // Keep the same clickable header while statistics arrive. A short loading layout
            // must not clamp a restored scroll offset belonging to the full-height page.
            val position = if (loading && scroll.value > 0) placeholderScroll else scroll
            Page(scrollState = position) {
                ProfileHeader(state) { editing = true }
                Heading("Progress", Modifier.padding(top = 8.dp))
                statistics()
                if (!loading) {
                    YourDataSection(state)
                    Heading("Exercises", Modifier.padding(top = 12.dp))
                    LinkRow("Exercises", detail = "", icon = ExerciseIcon(Icons.Outlined.Checklist)) {
                        open(ProfileDetail.Exercises)
                    }
                }
            }
        }
    }
    if (editing) state.identity.current?.let { person -> ProfileEditor(state, person) { editing = false } }
}

/** Both halves of the row open the same editor; long names have all remaining space to wrap. */
@Composable
private fun ProfileHeader(state: AppState, edit: () -> Unit) {
    val person = state.identity.current ?: return
    Row(
        Modifier.fillMaxWidth().testTag("Edit Profile")
            .clickable(role = Role.Button, onClickLabel = "Edit Profile", onClick = edit)
            .padding(vertical = 4.dp),
        horizontalArrangement = Arrangement.spacedBy(16.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Avatar(person.identity.name, person.avatar)
        Text(person.identity.name, Modifier.weight(1f), fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
    }
}

@Composable
internal fun Avatar(name: String, image: ImageBitmap?) {
    Box(
        Modifier.size(72.dp).clip(CircleShape).background(Akarui.colors.accentSoft),
        contentAlignment = Alignment.Center,
    ) {
        if (image != null) {
            Image(image, contentDescription = null, modifier = Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        } else {
            val initial = name.trim().let { if (it.isBlank()) "" else it.substring(0, it.offsetByCodePoints(0, 1)) }
            Text(initial, color = Akarui.colors.accent, fontSize = 26.sp, fontWeight = FontWeight.SemiBold)
        }
    }
}
