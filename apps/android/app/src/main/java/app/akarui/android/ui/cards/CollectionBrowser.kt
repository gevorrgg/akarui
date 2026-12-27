package app.akarui.android.ui.cards

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.*
import app.akarui.android.ui.theme.Akarui
import kotlinx.coroutines.delay
import kotlinx.serialization.json.JsonPrimitive

private val Kinds = listOf(
    Choice(JsonPrimitive("character"), "Characters"),
    Choice(JsonPrimitive("word"), "Words"),
)

private val Filters = listOf(
    "all" to "All",
    "saved" to "Saved",
    "difficult" to "Difficult",
    "marked" to "Marked by you",
    "missed" to "Frequently missed",
)

/** Both collections and Difficult cards use the same switch; neither changes the study script. */
@Composable
internal fun CollectionKind(kind: String, choose: (String) -> Unit) {
    SegmentedChoice(Kinds, kind, choose)
}

/** A separate shelf, so "Start Exam" can never use an old character filter on a list of words. */
@Composable
internal fun CollectionBrowser(state: AppState, navigator: Navigator, back: () -> Unit) {
    BackHandler(onBack = back)
    var kind by rememberSaveable { mutableStateOf("character") }
    var filter by rememberSaveable { mutableStateOf("saved") }
    var typed by rememberSaveable { mutableStateOf("") }
    var search by rememberSaveable { mutableStateOf(typed.trim()) }
    LaunchedEffect(typed) {
        if (typed.isNotBlank()) delay(200)
        search = typed.trim()
    }
    Column(Modifier.fillMaxSize().imePadding(), horizontalAlignment = Alignment.CenterHorizontally) {
        PageHeader("Collections", HeaderSearch(typed, { typed = it }, "Meaning, reading or spelling"), leading = {
            IconButton(onClick = back) {
                Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back to Cards", tint = Akarui.colors.ink)
            }
        })
        FlowRow(
            Modifier.padding(horizontal = 12.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.CenterHorizontally),
        ) {
            Box(Modifier.align(Alignment.CenterVertically)) { CollectionKind(kind) { kind = it } }
            MenuChip(Filters.first { it.first == filter }.second, filter != "all", Filters, filter) { filter = it }
        }
        key(kind, filter, search) {
            var page by rememberSaveable { mutableIntStateOf(0) }
            var wordId by rememberSaveable { mutableStateOf<String?>(null) }
            val results = collectionPage(state, kind, filter, search, page) { page = it }
            ShowLoaded(results) { collection ->
                if (collection.total == 0) {
                    CenteredMessage(collection.emptyText)
                    return@ShowLoaded
                }
                FlowRow(
                    Modifier.widthIn(max = 680.dp).fillMaxWidth().padding(horizontal = 12.dp),
                    horizontalArrangement = Arrangement.SpaceBetween,
                ) {
                    Box(Modifier.align(Alignment.CenterVertically)) { CollectionPaging(page, collection, choose = { page = it }) }
                    if (typed.trim() == search) PractiseCollection(collection, navigator, search)
                }
                key(page) {
                    LazyColumn(
                        Modifier.widthIn(max = 680.dp).fillMaxWidth(),
                        contentPadding = PaddingValues(horizontal = 16.dp, vertical = 8.dp),
                    ) {
                        items(collection.entries, key = { it.mark.id }) { entry ->
                            CollectionRow(state, entry) {
                                if (kind == "word") wordId = entry.mark.id else navigator.openCharacter(entry.text)
                            }
                        }
                    }
                }
            }
            wordId?.let { WordDetailSheet(state, navigator, it) { wordId = null } }
        }
    }
}
