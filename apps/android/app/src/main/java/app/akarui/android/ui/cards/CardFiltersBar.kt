package app.akarui.android.ui.cards

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.LibraryBooks
import androidx.compose.material3.*
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfoV2
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.window.core.layout.WindowSizeClass
import app.akarui.android.protocol.BrowseState
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.components.LibraryPicker
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** Saved narrows the selected shelf in place; it has no navigation or separate search state. */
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
    val width = currentWindowAdaptiveInfoV2().windowSizeClass
    val compact = !width.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_MEDIUM_LOWER_BOUND)
    FlowRow(
        Modifier.fillMaxWidth().padding(horizontal = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(if (compact) 8.dp else 14.dp, Alignment.CenterHorizontally),
        verticalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        LibraryPicker(scripts, script, "Script", chooseScript, compact = compact)
        if (script == "kanji" && shown != null && shown.levels.isNotEmpty()) {
            LibraryPicker(shown.levels, query.level.toString(), "Level", chooseLevel, compact = compact)
        }
        if (shown != null && shown.filters.isNotEmpty()) {
            LibraryPicker(shown.filters, query.filter, "Show", chooseFilter, compact = compact) { height, usesMenu ->
                SavedButton(query.savedOnly, height, usesMenu, toggleSaved)
            }
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun SavedButton(active: Boolean, height: Dp, compact: Boolean, toggle: () -> Unit) {
    val colors = Akarui.colors
    val shape = if (compact) CircleShape else RoundedCornerShape(Radius.control + 3.dp)
    val inactive = if (compact) colors.accentSoft else colors.ink.copy(alpha = 0.06f)
    TooltipBox(
        positionProvider = TooltipDefaults.rememberTooltipPositionProvider(TooltipAnchorPosition.Above),
        tooltip = { PlainTooltip { Text("Show Saved") } },
        state = rememberTooltipState(),
    ) {
        Box(Modifier.sizeIn(minWidth = 48.dp, minHeight = 48.dp), contentAlignment = Alignment.Center) {
            Box(
                Modifier.size(height).clip(shape).background(if (active) colors.accent else inactive)
                    .testTag("Saved filter").toggleable(active, role = Role.Checkbox) { toggle() },
                contentAlignment = Alignment.Center,
            ) {
                Icon(
                    Icons.AutoMirrored.Outlined.LibraryBooks, contentDescription = "Show Saved", modifier = Modifier.size(20.dp),
                    tint = if (active) colors.onAccent else colors.accent,
                )
            }
        }
    }
}
