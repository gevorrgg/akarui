package app.akarui.android.sync

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test
import java.io.IOException

class SyncPublicationTest {
    private val fileName = "phone.akarui-sync.json"
    private val previousName = "$fileName.previous.json"
    private val files = mutableMapOf<String, Document>()
    private var refusedRename: (String, String) -> Boolean = { _, _ -> false }
    private var assignedName: (String) -> String = { it }
    private var refusesDeletion = false

    @Test
    fun firstSyncAndReplacementLeaveOnlyThePublishedDocument() {
        publish("first")
        publish("next")

        assertEquals(mapOf(fileName to "next"), files.mapValues { it.value.text })
    }

    @Test
    fun aProviderWithoutRenameCannotRemoveTheExistingFileOrReportSuccess() {
        publish("first")
        refusedRename = { _, _ -> true }

        assertThrows(IOException::class.java) { publish("next") }
        assertEquals("first", files[fileName]?.text)
    }

    @Test
    fun aFailedPublicationRestoresThePreviousFile() {
        publish("first")
        refusedRename = { from, to -> from.endsWith(".writing.json") && to == fileName }

        assertThrows(IOException::class.java) { publish("next") }
        assertEquals("first", files[fileName]?.text)
    }

    @Test
    fun aProviderChoosingAnotherNameDoesNotStrandThePreviousFile() {
        publish("first")
        assignedName = { if (it == previousName) "duplicate.json" else it }

        assertThrows(IOException::class.java) { publish("next") }
        assertEquals("first", files[fileName]?.text)
    }

    @Test
    fun anInterruptedRestoreIsRetriedBeforeWritingAgain() {
        publish("first")
        refusedRename = { _, to -> to == fileName }
        assertThrows(IOException::class.java) { publish("next") }
        assertEquals("first", files[previousName]?.text)

        refusedRename = { _, _ -> false }
        assertThrows(IOException::class.java) {
            publishSyncFile(fileName, files::get) { throw IOException("Cannot write") }
        }
        assertEquals("first", files[fileName]?.text)
    }

    @Test
    fun aCleanupFailureKeepsBothCopiesAndCanBeRetried() {
        publish("first")
        refusesDeletion = true
        assertThrows(IOException::class.java) { publish("next") }
        assertEquals("first", files[previousName]?.text)
        assertEquals("next", files[fileName]?.text)

        refusesDeletion = false
        publish("latest")
        assertEquals(mapOf(fileName to "latest"), files.mapValues { it.value.text })
    }

    private fun publish(text: String) {
        publishSyncFile(fileName, files::get) { name -> Document(name, text).also { files[name] = it } }
    }

    private inner class Document(override var name: String, val text: String) : SyncDocument {
        override fun renameTo(name: String): Boolean {
            if (refusedRename(this.name, name) || files.containsKey(name)) return false
            files.remove(this.name)
            this.name = assignedName(name)
            files[this.name] = this
            return true
        }

        override fun delete(): Boolean = !refusesDeletion && files.remove(name) != null
    }
}
