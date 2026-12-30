package app.akarui.android.ui.settings

import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.FileDownload
import androidx.compose.material.icons.outlined.FileUpload
import androidx.compose.material.icons.outlined.Sync
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.BackupExport
import app.akarui.android.protocol.BackupInspection
import app.akarui.android.protocol.SyncResult
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.Heading
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.QuietButton
import app.akarui.android.ui.exercises.ExerciseIcon
import app.akarui.android.ui.exercises.LinkRow
import app.akarui.android.ui.exercises.ExerciseDivider
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.text.DateFormat
import java.util.Date
import java.io.IOException

/** A backup file the learner picked, read and checked by the engine, waiting for them to confirm the restore. */
private data class PendingRestore(val backupText: String, val inspection: BackupInspection)

/**
 * Backups as files the learner keeps; sync through a shared folder; and erasing everything. Files and
 * folders are chosen in the system's own pickers. What happened shows as a line under the buttons.
 */
@Composable
internal fun YourDataSection(state: AppState) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val syncIssue by state.syncProblem.collectAsStateWithLifecycle()
    var folder by remember { mutableStateOf(state.preferences.syncFolder) }
    var message by remember { mutableStateOf<String?>(null) }
    var pendingRestore by remember { mutableStateOf<PendingRestore?>(null) }
    var isConfirmingErase by remember { mutableStateOf(false) }
    /** The backup made by the engine, kept until the learner has chosen where to save it. */
    var backupToSave by remember { mutableStateOf("") }

    val saveBackupFile = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/json")) { address: Uri? ->
        if (address == null) {
            backupToSave = ""
            return@rememberLauncherForActivityResult
        }
        scope.launch {
            message = if (backupToSave.isNotEmpty()) {
                withContext(Dispatchers.IO) { saveBackup(context, address, backupToSave) }
            } else "The backup was interrupted. Choose Backup to try again."
            backupToSave = ""
        }
    }

    val openBackupFile = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { address: Uri? ->
        address ?: return@rememberLauncherForActivityResult

        scope.launch {
            try {
                val backupText = withContext(Dispatchers.IO) { readTextFile(context, address) }
                val inspection = state.engine.send("backup.inspect", arguments("text" to backupText), BackupInspection.serializer())
                pendingRestore = PendingRestore(backupText, inspection)
            } catch (error: Exception) {
                message = "This file cannot be restored: ${error.message}"
            }
        }
    }

    val chooseSyncFolder = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocumentTree()) { address: Uri? ->
        address ?: return@rememberLauncherForActivityResult
        scope.launch {
            state.attempt("Selecting a sync folder") {
                withContext(Dispatchers.IO) { startSyncingWith(context, state, address) }
                folder = address.toString()
                message = syncNow(state)
            }
        }
    }

    fun exportBackup() {
        scope.launch {
            try {
                state.marks.awaitWrites()
                val backup = state.engine.send("backup.export", arguments(), BackupExport.serializer())
                backupToSave = backup.text
                saveBackupFile.launch(backup.fileName)
            } catch (error: Exception) {
                message = "The backup could not be made: ${error.message}"
            }
        }
    }

    Column(Modifier.padding(top = 12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Heading("Data")
        LinkRow("Backup", "Export your profile and study progress", icon = ExerciseIcon(Icons.Outlined.FileUpload), open = ::exportBackup)
        ExerciseDivider()
        LinkRow("Restore", "Choose a backup file", icon = ExerciseIcon(Icons.Outlined.FileDownload)) {
            openBackupFile.launch(arrayOf("application/json", "*/*"))
        }
        ExerciseDivider()
        val lastSync = state.lastSyncedAt?.let { DateFormat.getDateTimeInstance(DateFormat.SHORT, DateFormat.SHORT).format(Date(it)) }
        val syncStatus = when {
            folder == null -> "Choose a shared folder"
            syncIssue != null -> "Sync failed: $syncIssue"
            lastSync != null -> "Last synced $lastSync"
            else -> "Sync now"
        }
        LinkRow("Sync", syncStatus, icon = ExerciseIcon(Icons.Outlined.Sync)) {
            if (folder == null) chooseSyncFolder.launch(null) else scope.launch { message = syncNow(state) }
        }
        if (folder != null) {
            QuietButton("Choose another sync folder", onClick = { chooseSyncFolder.launch(null) })
            QuietButton("Stop syncing", onClick = {
                state.preferences.syncFolder = null
                folder = null
                message = "This device no longer syncs."
            })
        }
        MutedText("Reading history stays on this device.", fontSize = 13.sp)
        QuietButton("Erase all progress", onClick = { isConfirmingErase = true })

        message?.let { MutedText(it, fontSize = 13.sp) }
    }

    pendingRestore?.let { restore ->
        ConfirmationDialog(
            title = "Restore this backup?",
            text = restore.inspection.question,
            confirmLabel = "Restore",
            confirm = {
                pendingRestore = null
                scope.launch { message = restoreBackup(state, restore.backupText) }
            },
            cancel = { pendingRestore = null },
        )
    }

    if (isConfirmingErase) {
        ConfirmationDialog(
            title = "Erase all progress?",
            text = "This removes all study progress on this device and restarts the course with hiragana, then katakana and kanji. Export a backup first if you might want your progress back.",
            confirmLabel = "Erase",
            confirm = {
                isConfirmingErase = false
                scope.launch { message = eraseProgress(state) }
            },
            cancel = { isConfirmingErase = false },
        )
    }
}

@Composable
private fun ConfirmationDialog(title: String, text: String, confirmLabel: String, confirm: () -> Unit, cancel: () -> Unit) {
    AlertDialog(
        onDismissRequest = cancel,
        title = { Text(title) },
        text = { Text(text) },
        confirmButton = { QuietButton(confirmLabel, onClick = confirm) },
        dismissButton = { QuietButton("Cancel", onClick = cancel) },
    )
}

// Files, folders and engine requests. Each returns the line to show the learner.

/** Writes the backup to the file the learner chose, replacing what was there. */
private fun saveBackup(context: Context, address: Uri, backupText: String): String = try {
    val stream = context.contentResolver.openOutputStream(address, "wt") ?: throw IOException("The file could not be opened.")
    stream.bufferedWriter().use { it.write(backupText) }
    "Backup saved."
} catch (error: Exception) {
    "The backup could not be saved: ${error.message}"
}

private fun readTextFile(context: Context, address: Uri): String {
    val stream = context.contentResolver.openInputStream(address) ?: throw IOException("The file could not be opened.")
    return stream.bufferedReader().use { it.readText() }
}

/**
 * Remembers the folder as the sync folder, keeping access to it after the app restarts, and forgets
 * when the phone last synced so that the next sync starts afresh.
 */
private fun startSyncingWith(context: Context, state: AppState, folder: Uri) {
    val keepsAccess = Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_GRANT_WRITE_URI_PERMISSION
    context.contentResolver.takePersistableUriPermission(folder, keepsAccess)
    state.preferences.syncFolder = folder.toString()
    state.preferences.lastSyncedAt = null
}

private suspend fun syncNow(state: AppState): String = try {
    describeSync(state.syncIfConfigured())
} catch (error: Exception) {
    "Sync failed: ${error.message}"
}

private suspend fun restoreBackup(state: AppState, backupText: String): String = try {
    state.marks.awaitWrites()
    state.engine.send("backup.import", arguments("text" to backupText))
    state.reloadAfterImport()
    "Backup restored."
} catch (error: Exception) {
    "The backup was not restored: ${error.message}"
}

private suspend fun eraseProgress(state: AppState): String = try {
    state.marks.awaitWrites()
    state.engine.send("progress.erase")
    state.reloadAfterImport()
    "Progress erased."
} catch (error: Exception) {
    "Progress was not erased: ${error.message}"
}

/** What a finished sync tells the learner: what came from the other devices, if anything. */
private fun describeSync(result: SyncResult?): String {
    if (result == null || !result.hasChanges) {
        return "Synced. Nothing new from other devices."
    }

    return "Synced: ${result.addedReviewCount} reviews and ${result.updatedCharacterCount} characters from other devices."
}
