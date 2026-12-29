package app.akarui.android.ui.profile

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts.PickVisualMedia
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Casino
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.PreparedIdentity
import app.akarui.android.decodeAvatar
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/** The draft is local to this dialog. Picking a new face, rolling dice and typing never persist it. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun ProfileEditor(state: AppState, person: PreparedIdentity, close: () -> Unit) {
    val original = person.identity
    val scope = rememberCoroutineScope()
    val resolver = LocalContext.current.contentResolver
    // Save only edits, not a second copy of the previous identity. A sync during an activity
    // recreation must still supply the latest untouched fields. A null photo can mean removal.
    var editedName by rememberSaveable { mutableStateOf<String?>(null) }
    var suggestedAvatarId by rememberSaveable { mutableStateOf<String?>(null) }
    var suggestedIllustration by rememberSaveable { mutableStateOf<String?>(null) }
    var editedPhoto by rememberSaveable { mutableStateOf<String?>(null) }
    var changedPhoto by rememberSaveable { mutableStateOf(false) }
    val name = editedName ?: original.name
    val avatarId = suggestedAvatarId ?: original.avatarId
    val illustration = suggestedIllustration ?: original.illustration
    val photo = if (changedPhoto) editedPhoto else original.photo
    var busy by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf<String?>(null) }
    val source = photo ?: illustration
    val preview by produceState(person.avatar, source) {
        value = if (source == (person.identity.photo ?: person.identity.illustration)) person.avatar else decodeAvatar(source)
    }
    val valid = name.isNotBlank() && name.codePointCount(0, name.length) <= 80

    fun perform(action: suspend () -> Unit) {
        if (busy) return
        busy = true
        problem = null
        scope.launch {
            try {
                action()
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (failure: Exception) {
                problem = failure.message ?: "Please try again."
            } finally {
                busy = false
            }
        }
    }

    val picker = rememberLauncherForActivityResult(PickVisualMedia()) { address ->
        if (address != null) perform {
            editedPhoto = profilePhoto(resolver, address)
            changedPhoto = true
        }
    }

    fun suggest() = perform {
        val next = state.identity.suggest(state.engine, name)
        editedName = next.name
        suggestedAvatarId = next.avatarId
        suggestedIllustration = next.illustration
    }

    fun save() = perform {
        val draft = original.copy(name = name.trim(), avatarId = avatarId, illustration = illustration, photo = photo)
        state.identity.save(state.engine, original, draft)
        close()
    }

    AlertDialog(
        onDismissRequest = { if (!busy) close() },
        containerColor = Akarui.colors.page,
        title = { Text("Edit Profile") },
        text = {
            Column(
                Modifier.fillMaxWidth().verticalScroll(rememberScrollState()),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(8.dp),
            ) {
                Avatar(name, preview)
                FlowRow(horizontalArrangement = Arrangement.Center) {
                    TextButton(
                        enabled = !busy,
                        onClick = { picker.launch(PickVisualMediaRequest(PickVisualMedia.ImageOnly)) },
                    ) { Text("Change Photo") }
                    if (photo != null) {
                        TextButton(enabled = !busy, onClick = {
                            editedPhoto = null
                            changedPhoto = true
                        }) { Text("Remove Photo") }
                    }
                }
                OutlinedTextField(
                    name,
                    { editedName = it.takeUnless { typed -> typed == original.name } },
                    modifier = Modifier.fillMaxWidth().testTag("Profile name"),
                    enabled = !busy,
                    label = { Text("Name") },
                    trailingIcon = {
                        IconButton(enabled = !busy, onClick = ::suggest) {
                            Icon(Icons.Outlined.Casino, "Suggest a name", tint = Akarui.colors.accent)
                        }
                    },
                    singleLine = true,
                    isError = !valid,
                )
                if (!valid) Text("Enter a name of up to 80 characters.", color = Akarui.colors.missed)
                problem?.let { Text(it, color = Akarui.colors.missed) }
            }
        },
        dismissButton = { TextButton(onClick = close, enabled = !busy) { Text("Cancel") } },
        confirmButton = { TextButton(onClick = ::save, enabled = !busy && valid) { Text("Save") } },
    )
}
