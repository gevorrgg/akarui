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
    private val wide by lazy {
        val options = AppWidgetManager.getInstance(context).getAppWidgetOptions(widgetId)
        val width = options.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH)
        width >= 235 * context.resources.configuration.fontScale
    }

    fun render(source: WidgetSource?): RemoteViews {
        if (source == null || source.symbols.isEmpty()) return empty(source)
        val views = RemoteViews(context.packageName, R.layout.deck_widget)
        views.setPendingIntentTemplate(R.id.deck_stack, DeckWidgetProvider.template(context, widgetId, source.id))
        if (Build.VERSION.SDK_INT >= 31) {
            bindPages(views, source)
        } else {
            DeckStackService.bind(views, context, widgetId, cursor.revision)
        }
        views.setContentDescription(R.id.deck_edit, "${source.name}, choose a deck")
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
        val entry = cards[symbol]
        val hasAnswer = entry != null && (entry.below(symbol).isNotEmpty() || entry.on.isNotEmpty() || entry.kun.isNotEmpty())
        val revealed = if (cursor.symbol == symbol) cursor.answerShown else cursor.answerByDefault
        val answer = entry?.presentation(symbol, source.words, wide, revealed) ?: WidgetPresentation()
        val views = RemoteViews(context.packageName, R.layout.deck_page)
        views.setTextViewText(R.id.deck_title, source.name)
        views.setTextViewText(R.id.deck_number, " · ${index + 1}/${source.symbols.size}")
        views.setTextViewText(R.id.deck_character, symbol)
        views.setTextViewText(R.id.deck_answer, answer.meaning)
        views.setTextViewText(R.id.deck_readings, answer.readings)
        views.setViewVisibility(R.id.deck_answer, if (answer.meaning.isBlank()) View.GONE else View.VISIBLE)
        views.setViewVisibility(R.id.deck_readings, if (answer.readings.isBlank()) View.GONE else View.VISIBLE)
        val position = "${index + 1} of ${source.symbols.size}"
        views.setContentDescription(R.id.deck_face, when {
            !hasAnswer -> "$symbol, $position"
            revealed -> "$symbol, $position. ${answer.spoken}. Hide answer"
            else -> "$symbol, $position. Show answer"
        })
        if (hasAnswer) {
            views.setOnClickFillInIntent(R.id.deck_face, DeckWidgetProvider.onPage(DeckAction.REVEAL, symbol, cursor.revision))
        }
        val many = source.symbols.size > 1
        val inset = if (many) (20 * context.resources.displayMetrics.density).toInt() else 0
        views.setViewPadding(R.id.deck_character, inset, 0, inset, 0)
        views.setViewVisibility(R.id.deck_back, if (many) View.VISIBLE else View.GONE)
        views.setViewVisibility(R.id.deck_next, if (many) View.VISIBLE else View.GONE)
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
