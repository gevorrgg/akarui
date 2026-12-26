package app.akarui.android

import androidx.room.Room
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.data.ProgressDatabase
import app.akarui.android.reading.ReadingHistory
import kotlinx.coroutines.runBlocking

/** Isolated course and reading history. Never open or delete the activity's actual database. */
internal class TestLearner : AutoCloseable {
    private val context = InstrumentationRegistry.getInstrumentation().targetContext
    private val database = Room.inMemoryDatabaseBuilder(context, ProgressDatabase::class.java).build()
    private val history = ReadingHistory(context, name = null)
    val state = AppState(context, history) { database }

    init {
        runBlocking { state.start(deviceIsDark = false) }
        check(state.startup.value == StartupState.Ready) { "Could not start: ${state.startup.value}" }
    }

    override fun close() {
        state.speech.close()
        runBlocking {
            state.engine.close()
            state.reading.library?.close()
        }
        database.close()
        history.close()
    }
}
