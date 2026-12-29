package app.akarui.android.sync

import android.content.Context
import android.net.Uri
import androidx.documentfile.provider.DocumentFile
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.SyncResult
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.io.IOException

/**
 * Sync without an account, as on the desktop: every device keeps one file, <device>.akarui-sync.json,
 * in a folder that a sync service (Google Drive, Syncthing, Nextcloud…) shares between devices.
 * Akarui reads the others' files, lets the engine merge them, and writes its own file back.
 */
class FolderSync(private val context: Context) {
    private val syncLock = Mutex()

    /** The foreground and background must not publish to the same staging file concurrently. */
    suspend fun sync(
        engine: EngineConnection,
        folderAddress: String,
        deviceId: String,
        onProgressChanged: suspend () -> Unit,
    ): SyncResult = syncLock.withLock {
        val folder = withContext(Dispatchers.IO) { openFolder(folderAddress) }
        val ownFileName = "$deviceId$FILE_SUFFIX"
        val otherDeviceTexts = withContext(Dispatchers.IO) { readOtherDeviceFiles(folder, ownFileName) }

        val result = engine.send("sync.merge", arguments("texts" to otherDeviceTexts), SyncResult.serializer())

        // The local merge is saved even if the provider cannot publish this device's file.
        if (result.hasChanges) {
            onProgressChanged()
        }

        withContext(Dispatchers.IO) { writeOwnFile(folder, ownFileName, result.deviceFileText) }

        result
    }

    private fun openFolder(folderAddress: String): DocumentFile {
        val folder = DocumentFile.fromTreeUri(context, Uri.parse(folderAddress))
        val isUsable = folder != null && folder.isDirectory && folder.canWrite()

        if (!isUsable) {
            throw IOException("The sync folder cannot be opened. Choose it again in Profile → Data.")
        }

        return folder
    }

    private fun readOtherDeviceFiles(folder: DocumentFile, ownFileName: String): List<String> {
        val texts = mutableListOf<String>()

        for (file in folder.listFiles()) {
            val name = file.name ?: continue
            val isDeviceFile = name.endsWith(FILE_SUFFIX)
            val isOwnFile = name.equals(ownFileName, ignoreCase = true)

            if (!isDeviceFile || isOwnFile) {
                continue
            }

            // A file still being copied by the sync service is merged next time.
            runCatching { readText(file.uri) }.onSuccess { texts.add(it) }
        }

        return texts
    }

    private fun readText(address: Uri): String {
        val stream = context.contentResolver.openInputStream(address) ?: throw IOException("Unreadable")

        return stream.bufferedReader().use { it.readText() }
    }

    private fun writeOwnFile(folder: DocumentFile, ownFileName: String, text: String) {
        publishSyncFile(ownFileName, find = { name -> folder.findFile(name)?.let(::ProviderDocument) }) { name ->
            val temporaryFile = folder.createFile("application/json", name)
                ?: throw IOException("Akarui cannot create a file in the sync folder.")

            context.contentResolver.openOutputStream(temporaryFile.uri, "wt")?.bufferedWriter()?.use { it.write(text) }
                ?: throw IOException("Akarui cannot write to the sync folder.")

            ProviderDocument(temporaryFile)
        }
    }

    private class ProviderDocument(private val file: DocumentFile) : SyncDocument {
        override val name: String? get() = file.name
        override fun renameTo(name: String) = file.renameTo(name)
        override fun delete() = file.delete()
    }

    companion object {
        const val FILE_SUFFIX = ".akarui-sync.json"
    }
}
