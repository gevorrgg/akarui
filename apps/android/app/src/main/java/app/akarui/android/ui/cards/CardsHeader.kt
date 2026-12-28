package app.akarui.android.ui.cards

import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.unit.dp
import app.akarui.android.AppState
import app.akarui.android.protocol.CardShelf
import app.akarui.android.ui.Navigator
import app.akarui.android.ui.components.HeaderSearch
import app.akarui.android.ui.components.PageHeader

/** Keep the exam action anchored to the leading edge, only dropping the label when it cannot fit. */
@Composable
internal fun CardsHeader(
    state: AppState,
    navigator: Navigator,
    shelf: CardShelf,
    hasCards: Boolean,
    search: String,
    changeSearch: (String) -> Unit,
) {
    val measurer = rememberTextMeasurer()
    val density = LocalDensity.current
    val label = measurer.measure("Start Exam", MaterialTheme.typography.labelLarge)
    val buttonWidth = with(density) { label.size.width.toDp() } + 32.dp + 18.dp + 8.dp
    PageHeader("Cards", HeaderSearch(search, changeSearch, "Meaning, reading or spelling"), leading = { space ->
        ExamLauncher(state, navigator, shelf, hasCards, compact = buttonWidth > space)
    })
}
