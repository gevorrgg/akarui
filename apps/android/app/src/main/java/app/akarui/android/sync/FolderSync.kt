package app.akarui.android.sync

import android.content.Context
import android.net.Uri
import androidx.documentfile.provider.DocumentFile
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.SyncResult
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.IOException

/**
 * Sync without an account, as on the desktop: every device keeps one file, <device>.akarui-sync.json,
 * in a folder that a sync service (Google Drive, Syncthing, Nextcloud…) shares between devices.
 * Akarui reads the others' files, lets the engine merge them, and writes its own file back.
 */
class FolderSync(private val context: Context) {
    suspend fun sync(engine: EngineConnection, folderAddress: String, deviceId: String): SyncResult {
        val folder = openFolder(folderAddress)
        val ownFileName = "$deviceId$FILE_SUFFIX"
        val otherDeviceTexts = withContext(Dispatchers.IO) { readOtherDeviceFiles(folder, ownFileName) }

        val result = engine.send("sync.merge", arguments("texts" to otherDeviceTexts), SyncResult.serializer())

        withContext(Dispatchers.IO) { writeOwnFile(folder, ownFileName, result.deviceFileText) }

        return result
    }

    private fun openFolder(folderAddress: String): DocumentFile {
        val folder = DocumentFile.fromTreeUri(context, Uri.parse(folderAddress))
        val isUsable = folder != null && folder.isDirectory && folder.canWrite()

        if (!isUsable) {
            throw IOException("The sync folder cannot be opened. Choose it again in the settings.")
        }

        return folder!!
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

    /** Writes a new file and only then removes the old one, so a cut-off write never loses the last copy. */
    private fun writeOwnFile(folder: DocumentFile, ownFileName: String, text: String) {
        val temporaryName = "$ownFileName.writing"
        folder.findFile(temporaryName)?.delete()

        val temporaryFile = folder.createFile("application/json", temporaryName)
            ?: throw IOException("Akarui cannot write to the sync folder.")

        context.contentResolver.openOutputStream(temporaryFile.uri, "wt")?.bufferedWriter()?.use { it.write(text) }
            ?: throw IOException("Akarui cannot write to the sync folder.")

        folder.findFile(ownFileName)?.delete()
        temporaryFile.renameTo(ownFileName)
    }

    companion object {
        const val FILE_SUFFIX = ".akarui-sync.json"
    }
}
