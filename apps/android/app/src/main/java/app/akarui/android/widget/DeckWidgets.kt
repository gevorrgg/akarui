package app.akarui.android.widget

import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.content.Context
import android.util.Log
import app.akarui.android.data.ProgressDatabase
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.EngineJson
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.JsonElement

internal data class WidgetSelection(val sources: List<WidgetSource>, val cursor: DeckCursor?)

/** Serialises edits, launcher broadcasts and committed progress without blocking the main thread. */
internal class DeckWidgets(private val context: Context) {
    private val store = WidgetStore(context)
    private val manager = AppWidgetManager.getInstance(context)
    private val provider = ComponentName(context, DeckWidgetProvider::class.java)
    private val lock = Mutex()
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val pendingSnapshots = Channel<EngineConnection>(Channel.CONFLATED)

    init {
        scope.launch {
            // Android can discard the launcher's RemoteViews while updating/stopping the app.
            // Rebind saved cursors on the first open even when the learner has not edited a deck.
            var needsRebind = true
            for (connection in pendingSnapshots) {
                try {
                    lock.withLock {
                        val ids = manager.getAppWidgetIds(provider)
                        if (ids.isNotEmpty()) {
                            publish(connection.send("widget.snapshot"), ids, rebind = needsRebind)
                            needsRebind = false
                        }
                    }
                } catch (cancelled: CancellationException) {
                    throw cancelled
                } catch (failure: Exception) {
                    // A launcher or disk failure cannot invalidate an already committed study answer.
                    Log.w("Akarui widget", "Could not update the card decks", failure)
                }
            }
        }
    }

    /** Called after a successful open and after a transaction. Rapid saves need only one fresh view. */
    fun progressSaved(connection: EngineConnection) {
        pendingSnapshots.trySend(connection)
    }

    private fun publish(result: JsonElement, ids: IntArray, rebind: Boolean = false): WidgetDecks {
        val snapshot = EngineJson.decodeFromJsonElement(WidgetDecks.serializer(), result)
        val previous = store.readSnapshot()
        if (previous != snapshot || rebind) {
            if (previous != snapshot) store.saveSnapshot(snapshot)
            for (id in ids) {
                val cursor = store.readCursor(id) ?: continue
                val old = previous?.sources?.find { it.id == cursor.sourceId }
                val new = snapshot.sources.find { it.id == cursor.sourceId }
                val changedAnswer = new?.words == true && new.symbols.any { previous?.wordCards?.get(it) != snapshot.wordCards[it] }
                if (rebind || old != new || changedAnswer) show(id, cursor, new, previous = old, snapshot = snapshot)
            }
        }
        return snapshot
    }

    /** A fresh read covers upgrades and time-based changes even if no widget was installed before. */
    suspend fun choices(id: Int): WidgetSelection = withContext(Dispatchers.IO) {
        lock.withLock {
            require(manager.getAppWidgetInfo(id)?.provider == provider)
            val database = ProgressDatabase.open(context)
            val result = try {
                EngineConnection.readWidgetSnapshot(context.assets, database.progress())
            } finally {
                database.close()
            }
            val dynamic = publish(result, manager.getAppWidgetIds(provider))
            WidgetSelection(dynamic.sources + store.catalog.sources, store.readCursor(id))
        }
    }

    suspend fun configure(id: Int, sourceId: String, showAnswer: Boolean, minutes: Int) = withContext(Dispatchers.IO) {
        lock.withLock {
            require(manager.getAppWidgetInfo(id)?.provider == provider)
            val source = requireNotNull(findSource(sourceId))
            val saved = store.readCursor(id)
            val cursor = if (saved?.sourceId == sourceId) {
                saved.copy(answerByDefault = showAnswer, answerShown = showAnswer, minutes = minutes)
            } else {
                DeckCursor(sourceId, showAnswer, minutes)
            }
            show(id, cursor, source, restart = true)
        }
    }

    suspend fun update(id: Int) = lock.withLock {
        val cursor = store.readCursor(id) ?: return@withLock
        show(id, cursor, findSource(cursor.sourceId))
    }

    suspend fun interact(id: Int, sourceId: String, symbol: String?, action: DeckAction, revision: Long) {
        lock.withLock {
            val cursor = store.readCursor(id) ?: return
            if (cursor.sourceId != sourceId) return
            val source = findSource(sourceId) ?: return
            show(id, cursor.act(source, action, symbol, revision), source, restart = true)
        }
    }

    suspend fun remove(id: Int) = lock.withLock {
        store.deleteCursor(id)
        DeckAlarm.schedule(context, id, 0)
    }

    suspend fun restore(oldId: Int, newId: Int) = lock.withLock {
        val cursor = store.readCursor(oldId) ?: return@withLock
        show(newId, cursor, findSource(cursor.sourceId))
        store.deleteCursor(oldId)
        DeckAlarm.schedule(context, oldId, 0)
    }

    private fun findSource(id: String): WidgetSource? =
        store.readSnapshot()?.sources?.find { it.id == id } ?: store.catalog.sources.find { it.id == id }

    private fun show(
        id: Int,
        cursor: DeckCursor,
        source: WidgetSource?,
        previous: WidgetSource? = null,
        restart: Boolean = false,
        snapshot: WidgetDecks? = null,
    ) {
        val next = cursor.reconcile(source, previous)
            .schedule(source, System.currentTimeMillis(), restart)
            .copy(revision = cursor.revision + 1)
        store.saveCursor(id, next)
        DeckAlarm.schedule(context, id, next.nextChange)
        val views = DeckViews(context, id, next, store.answers(source, snapshot)).render(source)
        manager.updateAppWidget(id, views)
    }
}
