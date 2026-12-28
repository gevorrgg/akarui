package app.akarui.android.ui.cards

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowLeft
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import kotlinx.serialization.json.JsonPrimitive
import app.akarui.android.protocol.CollectionEntry
import app.akarui.android.protocol.CollectionPage
import app.akarui.android.protocol.SessionFocus
import app.akarui.android.protocol.arguments
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui

private const val PageSize = 24

private val Kinds = listOf(Choice(JsonPrimitive("character"), "Characters"), Choice(JsonPrimitive("word"), "Words"))

@Composable
internal fun CollectionKind(kind: String, choose: (String) -> Unit) {
    LibraryPicker(Kinds, kind, "Collection", choose)
}

/** The search and pagination belong to the engine. Removing the last card on a later page
 * returns to the last non-empty page instead of telling the learner their collection is empty. */
@Composable
internal fun collectionPage(
    state: AppState,
    kind: String,
    filter: String,
    search: String,
    page: Int,
    choose: (Int) -> Unit,
): Loaded<CollectionPage> {
    val progress by state.progressVersion.collectAsStateWithLifecycle()
    // The full dictionary is independent of membership. The live toggles update themselves;
    // don't sort the entire vocabulary again after marking one search result.
    val membership = if (filter == "all") 0 else state.marks.version
    val results by rememberLoaded(kind, filter, search, page, membership, progress) {
        val request = arguments(
            "kind" to kind, "filter" to filter, "search" to search,
            "offset" to page * PageSize, "limit" to PageSize,
        )
        state.engine.send("collections", request, CollectionPage.serializer())
    }
    val count = (results as? Loaded.Ready<CollectionPage>)?.value?.total
    LaunchedEffect(count) {
        if (count != null && page > 0 && page * PageSize >= count) choose((count - 1).coerceAtLeast(0) / PageSize)
    }
    return results
}

@Composable
internal fun CollectionPaging(page: Int, results: CollectionPage, choose: (Int) -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        if (results.total > PageSize) {
            IconButton(onClick = { choose(page - 1) }, enabled = page > 0) {
                Icon(Icons.AutoMirrored.Outlined.KeyboardArrowLeft, contentDescription = "Previous cards")
            }
        }
        val start = page * PageSize
        val range = if (results.total > PageSize) "${start + 1}–${start + results.entries.size} / " else ""
        MutedText("$range${results.total}")
        if (results.total > PageSize) {
            IconButton(onClick = { choose(page + 1) }, enabled = start + PageSize < results.total) {
                Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = "Next cards")
            }
        }
    }
}

/** The optional quick id refers to the entire search result, even if the user is on page two. */
@Composable
internal fun PractiseCollection(results: CollectionPage, navigator: Navigator, search: String = "") {
    val id = results.quickId ?: return
    if (results.total == 0) return
    LinkButton("Practise", onClick = {
        navigator.startSession(focus = SessionFocus(quickId = id, search = search.takeIf { it.isNotEmpty() }))
    })
}

@Composable
internal fun CollectionRow(state: AppState, entry: CollectionEntry, open: () -> Unit) {
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Column(
            Modifier.weight(1f).heightIn(min = 48.dp).clickable(role = Role.Button, onClickLabel = "Open card", onClick = open)
                .padding(vertical = 8.dp, horizontal = 4.dp),
            verticalArrangement = Arrangement.Center,
        ) {
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(entry.text, fontFamily = Akarui.appearance.characterFont, fontSize = 22.sp, color = Akarui.colors.ink)
                if (entry.reading.isNotBlank() && entry.reading != entry.text) {
                    MutedText(entry.reading, Modifier.align(Alignment.CenterVertically))
                }
            }
            if (entry.meaning.isNotBlank()) MutedText(entry.meaning)
            if (entry.missText.isNotBlank()) MutedText(entry.missText, fontSize = 13.sp)
        }
        MarkButtons(state, entry.mark, visibleName = entry.text)
    }
}
