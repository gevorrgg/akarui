package app.akarui.android

import android.app.Application
import app.akarui.android.widget.DeckWidgets

/** Holds the one [AppState] of the app, so it outlives screen rotations and activity restarts. */
class AkaruiApplication : Application() {
    internal val deckWidgets by lazy { DeckWidgets(this) }
    val state: AppState by lazy { AppState(this, onProgressSaved = deckWidgets::progressSaved) }
}
