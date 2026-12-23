package app.akarui.android

import android.app.Application

/** Holds the one [AppState] of the app, so it outlives screen rotations and activity restarts. */
class AkaruiApplication : Application() {
    val state: AppState by lazy { AppState(this) }
}
