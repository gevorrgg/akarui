package app.akarui.android.reading

import android.content.ContentValues
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.database.sqlite.SQLiteOpenHelper
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.withContext

/**
 * What the learner has read: when each text was opened, how far they got, and whether they finished it.
 * Kept beside the progress but in a file of its own (reading-history.db), so that the progress tables
 * every platform shares stay as they are. Texts are named by their uid, which stays the same when the
 * library is rebuilt. The same table as the Mac's and iPhone's.
 */
class ReadingHistory(context: Context, name: String? = "reading-history.db") {
    data class Entry(
        val uid: String,
        val title: String,
        val firstOpenedAt: Long,
        val lastOpenedAt: Long,
        val openCount: Int,
        /** The paragraph the learner last had in view. */
        val paragraph: Int,
        val finishedAt: Long?,
    )

    /** Continue Reading uses the newest entries; badges and recommendations need every text. */
    class Snapshot(val newestFirst: List<Entry> = emptyList()) {
        val byUid = newestFirst.associateBy { it.uid }
        val finishedCount = newestFirst.count { it.finishedAt != null }
        val inProgressCount = newestFirst.size - finishedCount
        val countText get() = "$inProgressCount in progress · $finishedCount finished"
    }

    private val helper = object : SQLiteOpenHelper(context.applicationContext, name, null, 1) {
        override fun onConfigure(db: SQLiteDatabase) {
            if (!db.isReadOnly && db.path != ":memory:") db.enableWriteAheadLogging()
        }

        override fun onCreate(db: SQLiteDatabase) {
            db.execSQL(
                """
                CREATE TABLE IF NOT EXISTS history (
                    uid TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    first_opened_at REAL NOT NULL,
                    last_opened_at REAL NOT NULL,
                    open_count INTEGER NOT NULL,
                    paragraph INTEGER NOT NULL DEFAULT 0,
                    finished_at REAL
                )
                """.trimIndent(),
            )
            db.execSQL("CREATE INDEX IF NOT EXISTS history_by_time ON history (last_opened_at)")
        }

        override fun onUpgrade(db: SQLiteDatabase, oldVersion: Int, newVersion: Int) = Unit
    }

    @OptIn(ExperimentalCoroutinesApi::class)
    private val thread = Dispatchers.IO.limitedParallelism(1)

    fun close() = helper.close()

    /** Seconds since 1970, as the Apple apps store them. */
    private fun now(): Double = System.currentTimeMillis() / 1000.0

    suspend fun recordOpening(uid: String, title: String) = withContext(thread) {
        val time = now()
        // Without UPSERT, which the SQLite of Android 8 to 10 does not have.
        val database = helper.writableDatabase
        database.beginTransaction()
        try {
            database.execSQL(
                "INSERT OR IGNORE INTO history (uid, title, first_opened_at, last_opened_at, open_count) VALUES (?, ?, ?, ?, 0)",
                arrayOf<Any>(uid, title, time, time),
            )
            database.execSQL("UPDATE history SET last_opened_at = ?, open_count = open_count + 1, title = ? WHERE uid = ?", arrayOf<Any>(time, title, uid))
            database.setTransactionSuccessful()
        } finally {
            database.endTransaction()
        }
    }

    suspend fun recordPosition(uid: String, paragraph: Int) = withContext(thread) {
        helper.writableDatabase.update("history", ContentValues().apply { put("paragraph", paragraph) }, "uid = ?", arrayOf(uid))
        Unit
    }

    suspend fun setFinished(uid: String, isFinished: Boolean) = withContext(thread) {
        val values = ContentValues().apply { if (isFinished) put("finished_at", now()) else putNull("finished_at") }
        helper.writableDatabase.update("history", values, "uid = ?", arrayOf(uid))
        Unit
    }

    suspend fun snapshot(): Snapshot = withContext(thread) {
        val entries = mutableListOf<Entry>()
        helper.readableDatabase.rawQuery(
            "SELECT uid, title, first_opened_at, last_opened_at, open_count, paragraph, finished_at FROM history ORDER BY last_opened_at DESC, uid",
            null,
        ).use { row ->
            while (row.moveToNext()) {
                entries += Entry(
                    uid = row.getString(0),
                    title = row.getString(1),
                    firstOpenedAt = (row.getDouble(2) * 1000).toLong(),
                    lastOpenedAt = (row.getDouble(3) * 1000).toLong(),
                    openCount = row.getInt(4),
                    paragraph = row.getInt(5),
                    finishedAt = if (row.isNull(6)) null else (row.getDouble(6) * 1000).toLong(),
                )
            }
        }
        Snapshot(entries)
    }
}
