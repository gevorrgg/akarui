package app.akarui.android.widget

import android.content.Context
import android.util.AtomicFile
import android.util.Log
import app.akarui.android.protocol.EngineJson
import java.io.File
import java.io.FileNotFoundException
import kotlinx.serialization.encodeToString

/**
 * Private, local presentation files, deliberately outside Room and cloud/folder backups.
 * Only the provider and the configuration screen access them, serialised by DeckWidgets.
 */
internal class WidgetStore(private val context: Context) {
    private val folder get() = context.noBackupFilesDir
    private fun cursorFile(id: Int) = AtomicFile(File(folder, "deck-widget-$id.json"))
    private val sourcesFile get() = AtomicFile(File(folder, "deck-widget-sources.json"))

    val catalog: WidgetDecks
        get() {
            cachedCatalog?.let { return it }
            val text = context.assets.open("content/widget-cards.json").bufferedReader().use { it.readText() }
            return EngineJson.decodeFromString<WidgetDecks>(text).also { cachedCatalog = it }
        }

    fun readCursor(id: Int): DeckCursor? = read(cursorFile(id))
    fun saveCursor(id: Int, cursor: DeckCursor) = write(cursorFile(id), EngineJson.encodeToString(cursor))
    fun deleteCursor(id: Int) = cursorFile(id).delete()
    fun readSnapshot(): WidgetDecks? = read(sourcesFile)
    fun saveSnapshot(snapshot: WidgetDecks) = write(sourcesFile, EngineJson.encodeToString(snapshot))

    /** Do not open the character catalog when only the selected words are needed. */
    fun answers(source: WidgetSource?, snapshot: WidgetDecks? = null): Map<String, WidgetAnswer> {
        if (source == null) return emptyMap()
        val table = if (source.words) snapshot ?: readSnapshot() else catalog
        return table?.answersFor(source).orEmpty()
    }

    private inline fun <reified Value> read(file: AtomicFile): Value? = try {
        EngineJson.decodeFromString<Value>(file.readFully().decodeToString())
    } catch (_: FileNotFoundException) {
        null
    } catch (invalid: IllegalArgumentException) {
        // A corrupt or incompatible cache must not result in showing an unrelated lesson.
        Log.w("Akarui widget", "Discarding unreadable presentation cache", invalid)
        null
    }

    private fun write(file: AtomicFile, text: String) {
        val stream = file.startWrite()
        try {
            stream.write(text.encodeToByteArray())
            file.finishWrite(stream)
        } catch (failure: Exception) {
            file.failWrite(stream)
            throw failure
        }
    }

    companion object {
        // One table for the process, not one copy per widget.
        @Volatile private var cachedCatalog: WidgetDecks? = null
    }
}
