package app.akarui.android.sync

import java.io.IOException

/** The document provider may refuse an operation or silently choose a different display name. */
internal interface SyncDocument {
    val name: String?
    fun renameTo(name: String): Boolean
    fun delete(): Boolean
}

/**
 * Android's document providers do not promise atomic replacement. Keep the last complete copy
 * until the new name is confirmed, and recover an interrupted swap on the next attempt.
 * Neither intermediate name matches the suffix that other devices read.
 */
internal fun publishSyncFile(
    fileName: String,
    find: (String) -> SyncDocument?,
    write: (String) -> SyncDocument,
) {
    val previousName = "$fileName.previous.json"
    val temporaryName = "$fileName.writing.json"

    val previous = find(previousName)
    var current = find(fileName)
    if (previous != null && current == null) {
        previous.renameOrThrow(fileName)
        current = previous
    } else {
        previous?.deleteOrThrow()
    }

    find(temporaryName)?.deleteOrThrow()
    val temporary = write(temporaryName)

    try {
        current?.renameOrThrow(previousName)
        temporary.renameOrThrow(fileName)
    } catch (failure: Exception) {
        try {
            if (current != null && current.name != fileName) {
                current.renameOrThrow(fileName)
            }
        } catch (restoreFailure: Exception) {
            failure.addSuppressed(restoreFailure)
        }
        throw failure
    }

    current?.deleteOrThrow()
}

private fun SyncDocument.renameOrThrow(target: String) {
    if (!renameTo(target) || name != target) {
        throw IOException("The sync folder could not rename the file to $target.")
    }
}

private fun SyncDocument.deleteOrThrow() {
    if (!delete()) {
        throw IOException("The sync folder could not remove an old file.")
    }
}
