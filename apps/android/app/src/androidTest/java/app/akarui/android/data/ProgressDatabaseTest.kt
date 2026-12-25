package app.akarui.android.data

import android.content.Context
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.protocol.EngineJson
import kotlinx.serialization.json.jsonArray
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith

/** Saving words, and opening the progress of an app from before words were remembered. */
@RunWith(AndroidJUnit4::class)
class ProgressDatabaseTest {
    private val context: Context = InstrumentationRegistry.getInstrumentation().targetContext

    @Before
    @After
    fun deleteTestDatabase() {
        context.deleteDatabase(FILE_NAME)
    }

    @Test
    fun aDatabaseFromBeforeWordsWereRememberedOpensWithEverythingInIt() {
        createDatabaseOfVersion1()

        val database = ProgressDatabase.open(context, FILE_NAME)
        val progress = database.progress()

        assertEquals(listOf("日"), progress.allCharacters().map { it.symbol })
        assertEquals("""{"version":3}""", progress.general()?.data)
        assertEquals(1, progress.reviewCount())
        assertTrue(progress.allWords().isEmpty())
        database.close()
    }

    @Test
    fun wordsAreSavedDeletedAndReplacedByABackup() {
        val database = ProgressDatabase.open(context, FILE_NAME)
        val progress = database.progress()

        progress.applyTogether(readChanges("""[
            {"kind":"save-word","progress":{"text":"日本","introducedAt":1}},
            {"kind":"save-word","progress":{"text":"一日","introducedAt":1}},
            {"kind":"delete-word","text":"一日"}
        ]"""))
        assertEquals(listOf("日本"), progress.allWords().map { it.text })

        progress.applyTogether(readChanges("""[
            {"kind":"replace-everything","file":{"characters":[],"words":[{"text":"山"}],"general":{},"reviews":[]}}
        ]"""))
        assertEquals(listOf("山"), progress.allWords().map { it.text })
        database.close()
    }

    private fun readChanges(json: String) = ProgressChange.readAll(EngineJson.parseToJsonElement(json).jsonArray)

    /** The tables exactly as the app created them before version 2 (schemas/…/1.json). */
    private fun createDatabaseOfVersion1() {
        context.openOrCreateDatabase(FILE_NAME, Context.MODE_PRIVATE, null).use { database ->
            database.execSQL("CREATE TABLE `characters` (`symbol` TEXT NOT NULL, `progress` TEXT NOT NULL, PRIMARY KEY(`symbol`))")
            database.execSQL("CREATE TABLE `general` (`id` INTEGER NOT NULL, `data` TEXT NOT NULL, PRIMARY KEY(`id`))")
            database.execSQL(
                "CREATE TABLE `reviews` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `symbol` TEXT NOT NULL, `skill` TEXT NOT NULL, " +
                    "`exercise_id` TEXT NOT NULL, `score` REAL NOT NULL, `reviewed_at` INTEGER NOT NULL)",
            )
            database.execSQL("CREATE INDEX `reviews_by_time` ON `reviews` (`reviewed_at`)")
            database.execSQL("""INSERT INTO characters VALUES ('日', '{"symbol":"日"}')""")
            database.execSQL("""INSERT INTO general VALUES (1, '{"version":3}')""")
            database.execSQL("INSERT INTO reviews (symbol, skill, exercise_id, score, reviewed_at) VALUES ('日', 'meaning', 'kanji-meaning', 1, 5)")
            database.version = 1
        }
    }

    private companion object {
        const val FILE_NAME = "progress-test.db"
    }
}
