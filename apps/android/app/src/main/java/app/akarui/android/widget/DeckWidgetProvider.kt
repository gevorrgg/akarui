package app.akarui.android.widget

import android.app.AlarmManager
import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.util.Log
import app.akarui.android.AkaruiApplication
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch

/** Explicit broadcasts work with the app closed. Never start the study activity for a card action. */
class DeckWidgetProvider : AppWidgetProvider() {
    override fun onReceive(context: Context, intent: Intent) {
        val widgets = (context.applicationContext as AkaruiApplication).deckWidgets
        val widgetId = intent.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, AppWidgetManager.INVALID_APPWIDGET_ID)
        val ids = intent.getIntArrayExtra(AppWidgetManager.EXTRA_APPWIDGET_IDS) ?: intArrayOf()
        val operation: suspend () -> Unit = when (intent.action) {
            AppWidgetManager.ACTION_APPWIDGET_OPTIONS_CHANGED -> suspend { widgets.update(widgetId) }
            AppWidgetManager.ACTION_APPWIDGET_UPDATE -> { -> ids.forEach { widgets.update(it) } }
            AppWidgetManager.ACTION_APPWIDGET_DELETED -> { -> widgets.remove(widgetId) }
            AppWidgetManager.ACTION_APPWIDGET_RESTORED -> {
                val oldIds = intent.getIntArrayExtra(AppWidgetManager.EXTRA_APPWIDGET_OLD_IDS) ?: return
                suspend { oldIds.zip(ids).forEach { (old, new) -> widgets.restore(old, new) } }
            }
            DeckAlarm.ADVANCE -> { -> widgets.update(widgetId) }
            INTERACT -> {
                val command = DeckAction.entries.find { it.name == intent.getStringExtra(COMMAND) } ?: return
                val sourceId = intent.data?.lastPathSegment ?: return
                val revision = intent.getLongExtra(REVISION, -1)
                val symbol = intent.getStringExtra(SYMBOL)
                suspend { widgets.interact(widgetId, sourceId, symbol, command, revision) }
            }
            else -> return
        }

        val pending = goAsync()
        broadcasts.launch {
            try {
                operation()
            } catch (failure: Exception) {
                Log.w("Akarui widget", "Could not refresh the widget", failure)
            } finally {
                pending.finish()
            }
        }
    }

    internal companion object {
        private const val INTERACT = "app.akarui.android.widget.INTERACT"
        private const val SYMBOL = "symbol"
        private const val COMMAND = "command"
        private const val REVISION = "revision"
        private val broadcasts = CoroutineScope(SupervisorJob() + Dispatchers.IO.limitedParallelism(1))

        /** Only a collection template needs fill-in data. Its destination, widget and deck are fixed. */
        fun template(context: Context, widgetId: Int, sourceId: String): PendingIntent {
            val address = Uri.Builder().scheme("akarui-widget").authority("deck")
                .appendPath(widgetId.toString()).appendPath(sourceId).build()
            val intent = Intent(context, DeckWidgetProvider::class.java).setAction(INTERACT)
                .setData(address).putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, widgetId)
            val mutable = if (Build.VERSION.SDK_INT >= 31) PendingIntent.FLAG_MUTABLE else 0
            return PendingIntent.getBroadcast(context, widgetId, intent, PendingIntent.FLAG_UPDATE_CURRENT or mutable)
        }

        fun onPage(action: DeckAction, symbol: String, revision: Long): Intent =
            Intent().putExtra(COMMAND, action.name).putExtra(SYMBOL, symbol).putExtra(REVISION, revision)
    }
}

/** Inexact, non-waking, one-shot alarm. Android may defer a change while the phone is asleep. */
internal object DeckAlarm {
    const val ADVANCE = "app.akarui.android.widget.ADVANCE"

    fun schedule(context: Context, widgetId: Int, nextChange: Long) {
        val intent = Intent(context, DeckWidgetProvider::class.java).setAction(ADVANCE)
            .putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, widgetId)
        val alarm = context.getSystemService(AlarmManager::class.java) ?: return
        val flags = if (nextChange == 0L) PendingIntent.FLAG_NO_CREATE else PendingIntent.FLAG_UPDATE_CURRENT
        val request = PendingIntent.getBroadcast(context, widgetId, intent, flags or PendingIntent.FLAG_IMMUTABLE)
            ?: return
        if (nextChange == 0L) alarm.cancel(request)
        else alarm.set(AlarmManager.RTC, nextChange, request)
    }
}
