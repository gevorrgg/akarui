package app.akarui.android.ui.exercises

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.SavedSessionType
import app.akarui.android.protocol.SessionType
import app.akarui.android.protocol.SessionTypeDetail
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.components.ShowLoaded
import app.akarui.android.ui.components.rememberLoaded
import kotlinx.coroutines.launch

/**
 * One session type as the pages edit it: what the engine said about it, the type as it now is, and
 * saving a change. Every change is saved at once; the engine refuses anything a session could not
 * follow, and the page then shows what is really saved.
 */
internal class SessionTypeEditing(
    val detail: SessionTypeDetail,
    val sessionType: SessionType,
    /** Saves the changed session type; the text names the change in an error message. */
    val save: (changed: SessionType, action: String) -> Unit,
)

/**
 * Loads one session type from the engine and shows [content] with it. A change shows at once; if
 * the engine refuses it, the page goes back to what was saved before.
 */
@Composable
internal fun WithSessionType(state: AppState, sessionTypeId: String, content: @Composable (SessionTypeEditing) -> Unit) {
    val sessionTypesVersion by state.sessionTypesVersion.collectAsStateWithLifecycle()
    val loaded = rememberLoaded(sessionTypeId, sessionTypesVersion) {
        state.engine.send("profile.get", arguments("id" to sessionTypeId), SessionTypeDetail.serializer())
    }

    ShowLoaded(loaded.value) { detail ->
        val scope = rememberCoroutineScope()
        var sessionType by remember(detail) { mutableStateOf(SessionType(detail.profile)) }

        fun save(changed: SessionType, action: String) {
            val previous = sessionType
            sessionType = changed

            scope.launch {
                val saved = state.attempt(action) {
                    state.engine.send("profile.save", arguments("profile" to changed.json), SavedSessionType.serializer())
                }

                if (saved == null) {
                    sessionType = previous
                    return@launch
                }

                sessionType = SessionType(saved.profile)
                state.sessionTypesChanged()
            }
        }

        content(SessionTypeEditing(detail, sessionType, ::save))
    }
}
