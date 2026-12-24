package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.ArrowDropDown
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.akarui.android.ui.theme.Akarui

/** A filter as Material shows one: a chip naming what is chosen, with a menu below it. The first option (all, any) is set apart. */
@Composable
fun <Value> MenuChip(label: String, isActive: Boolean, options: List<Pair<Value, String>>, chosen: Value, choose: (Value) -> Unit) {
    var isOpen by remember { mutableStateOf(false) }
    val colors = Akarui.colors

    Box {
        FilterChip(
            selected = isActive,
            onClick = { isOpen = true },
            label = { Text(label, maxLines = 1, overflow = TextOverflow.Ellipsis) },
            trailingIcon = { Icon(Icons.Outlined.ArrowDropDown, contentDescription = null, modifier = Modifier.size(18.dp)) },
            colors = FilterChipDefaults.filterChipColors(selectedContainerColor = colors.accentSoft, selectedLabelColor = colors.accent, selectedTrailingIconColor = colors.accent),
            modifier = Modifier.widthIn(max = 260.dp),
        )
        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            options.forEachIndexed { index, (value, name) ->
                DropdownMenuItem(
                    text = { Text(name, fontWeight = if (value == chosen) FontWeight.SemiBold else FontWeight.Normal) },
                    trailingIcon = if (value == chosen) ({ Icon(Icons.Outlined.CheckCircle, contentDescription = "Chosen", tint = colors.accent) }) else null,
                    onClick = {
                        isOpen = false
                        choose(value)
                    },
                )
                if (index == 0 && options.size > 1) HorizontalDivider()
            }
        }
    }
}

