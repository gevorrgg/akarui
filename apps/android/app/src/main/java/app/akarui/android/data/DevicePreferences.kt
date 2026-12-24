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

    /** The JLPT level Decks shows (5 for N5 … 1 for N1, 0 for Advanced). */
    var decksLevel: Int
        get() = preferences.getInt(KEY_DECKS_LEVEL, 5)
        set(value) = preferences.edit().putInt(KEY_DECKS_LEVEL, value).apply()

    private companion object {
        const val KEY_DECKS_LEVEL = "decksLevel"
        const val KEY_DEVICE_ID = "deviceId"
        const val KEY_SYNC_FOLDER = "syncFolder"
        const val KEY_LAST_SYNCED = "lastSyncedAt"
    }
}
