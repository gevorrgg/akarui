package app.akarui.android.widget

import android.appwidget.AppWidgetManager
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.widget.RemoteViews
import android.widget.RemoteViewsService
import app.akarui.android.R

/** Android 8–11 do not yet have embedded RemoteCollectionItems. Load their pages on demand. */
@Suppress("DEPRECATION")
class DeckStackService : RemoteViewsService() {
    override fun onGetViewFactory(intent: Intent): RemoteViewsFactory {
        val id = intent.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, AppWidgetManager.INVALID_APPWIDGET_ID)
        return Pages(applicationContext, id)
    }

    private class Pages(private val context: Context, private val id: Int) : RemoteViewsFactory {
        private val store = WidgetStore(context)
        private var source: WidgetSource? = null
        private var start = 0
        private var views: DeckViews? = null

        override fun onCreate() = onDataSetChanged()

        override fun onDataSetChanged() {
            val cursor = store.readCursor(id) ?: return
            val snapshot = store.readSnapshot()
            source = snapshot?.sources?.find { it.id == cursor.sourceId }
                ?: store.catalog.sources.find { it.id == cursor.sourceId }
            start = cursor.position
            views = DeckViews(context, id, cursor, store.answers(source, snapshot))
        }

        override fun getCount() = source?.symbols?.size ?: 0

        // The adapter arrives asynchronously. Its first child must already be the saved card.
        override fun getViewAt(position: Int): RemoteViews? {
            val deck = source ?: return null
            if (position !in deck.symbols.indices) return null
            return views?.page(deck, (position + start) % deck.symbols.size)
        }

        override fun getItemId(position: Int) = position.toLong()
        override fun getLoadingView(): RemoteViews? = null
        override fun getViewTypeCount() = 1
        override fun hasStableIds() = false
        override fun onDestroy() = Unit
    }

    companion object {
        fun bind(views: RemoteViews, context: Context, widgetId: Int, revision: Long) {
            val adapter = Intent(context, DeckStackService::class.java)
                .setData(Uri.parse("akarui-widget://pages/$widgetId/$revision"))
                .putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, widgetId)
            views.setRemoteAdapter(R.id.deck_stack, adapter)
            views.setDisplayedChild(R.id.deck_stack, 0)
        }
    }
}
