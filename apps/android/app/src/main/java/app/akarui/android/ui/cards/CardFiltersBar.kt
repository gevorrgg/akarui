package app.akarui.android.ui.cards

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.LibraryBooks
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.components.CapsuleFace
import app.akarui.android.ui.components.LibraryPicker
import app.akarui.android.ui.theme.Akarui

/** Wrap whole filter groups on narrow screens. Saved stays fixed beside the status strip. */
@Composable
internal fun CardFiltersBar(
    scripts: List<Choice>,
    script: String,
    query: CardQuery,
    shown: BrowseState?,
    chooseScript: (String) -> Unit,
    chooseLevel: (String) -> Unit,
    chooseFilter: (String) -> Unit,
    toggleSaved: () -> Unit,
) {
    FlowRow(
        Modifier.fillMaxWidth().padding(horizontal = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp, Alignment.CenterHorizontally),
    ) {
        LibraryPicker(scripts, script, "Script", chooseScript)
        if (script == "kanji" && shown != null && shown.levels.isNotEmpty()) {
            LibraryPicker(shown.levels, query.level.toString(), "Level", chooseLevel)
        }
        if (shown != null && shown.filters.isNotEmpty()) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                LibraryPicker(shown.filters, query.filter, "Show", chooseFilter, Modifier.weight(1f, fill = false))
                SavedButton(query.savedOnly, toggleSaved)
            }
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun SavedButton(active: Boolean, toggle: () -> Unit) {
    val colors = Akarui.colors
    TooltipBox(
        positionProvider = TooltipDefaults.rememberTooltipPositionProvider(TooltipAnchorPosition.Above),
        tooltip = { PlainTooltip { Text("Show Saved") } },
        state = rememberTooltipState(),
    ) {
        Box(
            Modifier.testTag("Saved filter").clip(CircleShape)
                .toggleable(active, role = Role.Checkbox) { toggle() }
                .sizeIn(minWidth = 48.dp, minHeight = 48.dp),
            contentAlignment = Alignment.Center,
        ) {
            CapsuleFace(active, square = true) {
                Icon(
                    Icons.AutoMirrored.Outlined.LibraryBooks, contentDescription = "Show Saved", modifier = Modifier.size(20.dp),
                    tint = if (active) colors.onAccent else colors.accent,
                )
            }
        }
    }
}
