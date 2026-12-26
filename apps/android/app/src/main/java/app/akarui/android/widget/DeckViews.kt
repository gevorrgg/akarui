package app.akarui.android.widget

import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.view.View
import android.widget.RemoteViews
import androidx.annotation.RequiresApi
import app.akarui.android.R

/**
 * StackView hands vertical paging to the launcher, leaving the workspace free to scroll sideways.
 * Counter and controls travel with the page: a tap always refers to the card on screen.
 */
internal class DeckViews(
    private val context: Context,
    private val widgetId: Int,
    private val cursor: DeckCursor,
    private val cards: Map<String, WidgetAnswer>,
) {
    fun render(source: WidgetSource?): RemoteViews {
        if (source == null || source.symbols.isEmpty()) return empty(source)
        val views = RemoteViews(context.packageName, R.layout.deck_widget)
        views.setPendingIntentTemplate(R.id.deck_stack, DeckWidgetProvider.template(context, widgetId, source.id))
        if (Build.VERSION.SDK_INT >= 31) {
            bindPages(views, source)
        } else {
            DeckStackService.bind(views, context, widgetId, cursor.revision)
        }
        views.setOnClickPendingIntent(R.id.deck_edit, editDeck())
        return views
    }

    @RequiresApi(31)
    private fun bindPages(views: RemoteViews, source: WidgetSource) {
        val range = swipeWindow(source.symbols.size, cursor.position)
        val pages = RemoteViews.RemoteCollectionItems.Builder().setHasStableIds(true).setViewTypeCount(1)
        for (index in range) {
            pages.addItem(index.toLong(), page(source, index))
        }
        views.setRemoteAdapter(R.id.deck_stack, pages.build())
        views.setDisplayedChild(R.id.deck_stack, cursor.position - range.first)
    }

    fun page(source: WidgetSource, index: Int): RemoteViews {
        val symbol = source.symbols[index]
        val answer = cards[symbol]?.text.orEmpty()
        val revealed = if (cursor.symbol == symbol) cursor.answerShown else cursor.answerByDefault
        val views = RemoteViews(context.packageName, R.layout.deck_page)
        views.setTextViewText(R.id.deck_title, source.name)
        views.setTextViewText(R.id.deck_number, "${index + 1}/${source.symbols.size}")
        views.setTextViewText(R.id.deck_character, symbol)
        views.setTextViewText(R.id.deck_answer, if (revealed) answer else "")
        views.setViewVisibility(R.id.deck_answer, if (revealed && answer.isNotEmpty()) View.VISIBLE else View.GONE)
        views.setContentDescription(R.id.deck_face, when {
            answer.isEmpty() -> symbol
            revealed -> "$symbol, $answer. Hide answer"
            else -> "$symbol. Show answer"
        })
        if (answer.isNotEmpty()) {
            views.setOnClickFillInIntent(R.id.deck_face, DeckWidgetProvider.onPage(DeckAction.REVEAL, symbol, cursor.revision))
        }
        val many = source.symbols.size > 1
        views.setViewVisibility(R.id.deck_controls, if (many) View.VISIBLE else View.GONE)
        if (many) {
            views.setOnClickFillInIntent(R.id.deck_back, DeckWidgetProvider.onPage(DeckAction.BACK, symbol, cursor.revision))
            views.setOnClickFillInIntent(R.id.deck_next, DeckWidgetProvider.onPage(DeckAction.NEXT, symbol, cursor.revision))
        }
        return views
    }

    private fun empty(source: WidgetSource?): RemoteViews =
        RemoteViews(context.packageName, R.layout.deck_empty).apply {
            setTextViewText(R.id.deck_title, source?.name ?: "Deck unavailable")
            setTextViewText(R.id.deck_message, if (source == null) "Choose another deck" else "No cards yet")
            setOnClickPendingIntent(R.id.deck_message, editDeck())
            setOnClickPendingIntent(R.id.deck_title, editDeck())
        }

    /** The header also allows reconfiguration on launchers without an Edit command. */
    private fun editDeck(): PendingIntent {
        val intent = Intent(context, DeckConfigurationActivity::class.java)
            .putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, widgetId)
        return PendingIntent.getActivity(context, widgetId, intent, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
    }
}
