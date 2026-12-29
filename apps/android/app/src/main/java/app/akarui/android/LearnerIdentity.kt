package app.akarui.android

import android.graphics.BitmapFactory
import android.util.Base64
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.arguments
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put

/** A person, not a training profile. Only explicit identity operations carry image bytes. */
@Serializable
internal data class LearnerIdentity(
    val name: String,
    val avatarId: String,
    val illustration: String? = null,
    val photo: String? = null,
)

/** The screen shares one decoded image. Reopening Profile and editing a name do not decode it again. */
internal class PreparedIdentity(val identity: LearnerIdentity, val avatar: ImageBitmap?)

/** Publish in engine order even if a photo decode overlaps a folder sync or an activity recreation. */
internal class LearnerIdentityStore {
    private val changes = Mutex()
    var current by mutableStateOf<PreparedIdentity?>(null)
        private set

    suspend fun refresh(engine: EngineConnection) = changes.withLock {
        publish(engine.send("identity.get", arguments(), LearnerIdentity.serializer()))
    }

    /** A suggestion is only a preview. It must not replace a custom photo or touch the database. */
    suspend fun suggest(engine: EngineConnection, previousName: String): LearnerIdentity =
        engine.send("identity.suggest", arguments("previousName" to previousName), LearnerIdentity.serializer())

    /** A sync can land between building the request and the engine's write. Never send a cached
     * value for an untouched field: the engine fills it in from its latest committed identity.
     * Once Save starts, finish publishing the committed result even if the activity rotates.
     */
    suspend fun save(engine: EngineConnection, original: LearnerIdentity, draft: LearnerIdentity) =
        withContext(NonCancellable) {
            changes.withLock {
                val request = buildJsonObject {
                    if (original.name != draft.name) put("name", draft.name)
                    if (original.avatarId != draft.avatarId) put("avatarId", draft.avatarId)
                    if (original.photo != draft.photo) put("photo", draft.photo)
                }
                if (request.isNotEmpty()) publish(engine.send("identity.save", request, LearnerIdentity.serializer()))
            }
        }

    private suspend fun publish(identity: LearnerIdentity) {
        val previous = current
        if (previous?.identity == identity) return
        val previousSource = previous?.identity?.let { it.photo ?: it.illustration }
        val source = identity.photo ?: identity.illustration
        val avatar = if (source == previousSource) previous?.avatar else decodeAvatar(source)
        current = PreparedIdentity(identity, avatar)
    }
}

/** A malformed image from another device should never prevent access to the rest of the profile. */
internal suspend fun decodeAvatar(encoded: String?): ImageBitmap? = withContext(Dispatchers.Default) {
    if (encoded == null) return@withContext null
    runCatching {
        val bytes = Base64.decode(encoded, Base64.DEFAULT)
        val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size, bounds)
        if (bounds.outWidth !in 1..1024 || bounds.outHeight !in 1..1024) return@runCatching null
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap()
    }.getOrNull()
}
