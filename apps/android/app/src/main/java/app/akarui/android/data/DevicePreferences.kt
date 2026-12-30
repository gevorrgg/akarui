package app.akarui.android.data

import android.content.Context
import android.content.SharedPreferences
import java.util.UUID

/**
 * What belongs to this phone rather than to the learner's progress: its name in the sync folder,
 * the sync folder itself and when it last synced. Progress and settings live in the database.
 */
class DevicePreferences(context: Context) {
    private val preferences: SharedPreferences = context.getSharedPreferences("device", Context.MODE_PRIVATE)

    val deviceId: String
        get() {
            val savedId = preferences.getString(KEY_DEVICE_ID, null)

            if (savedId != null) {
                return savedId
            }

            val newId = "android-" + UUID.randomUUID().toString().take(8)
            preferences.edit().putString(KEY_DEVICE_ID, newId).apply()

            return newId
        }

    /** A folder chosen through the system picker, kept as a document tree address. */
    var syncFolder: String?
        get() = preferences.getString(KEY_SYNC_FOLDER, null)
        set(value) = preferences.edit().putString(KEY_SYNC_FOLDER, value).apply()

    var lastSyncedAt: Long?
        get() = if (preferences.contains(KEY_LAST_SYNCED)) preferences.getLong(KEY_LAST_SYNCED, 0) else null
        set(value) {
            val editor = preferences.edit()

            if (value == null) {
                editor.remove(KEY_LAST_SYNCED)
            } else {
                editor.putLong(KEY_LAST_SYNCED, value)
            }

            editor.apply()
        }

    val hasSyncFolder: Boolean
        get() = !syncFolder.isNullOrEmpty()

    /** Before Android 12 only: mirror the engine preference for the window shown before the database opens. */
    var launchColorMode: String?
        get() = preferences.getString(KEY_LAUNCH_COLOR_MODE, null)
        set(value) {
            if (value != launchColorMode) preferences.edit().putString(KEY_LAUNCH_COLOR_MODE, value).apply()
        }

    /** A missing choice follows the current section; manual folds belong to this device, not a backup. */
    fun pathSectionChoice(section: Int): Boolean? {
        val key = "path.expanded.$section"
        return if (preferences.contains(key)) preferences.getBoolean(key, false) else null
    }

    fun setPathSectionChoice(section: Int, expanded: Boolean?) {
        val key = "path.expanded.$section"
        val editor = preferences.edit()
        if (expanded == null) editor.remove(key) else editor.putBoolean(key, expanded)
        editor.apply()
    }

    private companion object {
        const val KEY_DEVICE_ID = "deviceId"
        const val KEY_SYNC_FOLDER = "syncFolder"
        const val KEY_LAST_SYNCED = "lastSyncedAt"
        const val KEY_LAUNCH_COLOR_MODE = "launchColorMode"
    }
}
