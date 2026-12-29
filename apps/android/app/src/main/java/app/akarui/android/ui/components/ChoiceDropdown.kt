package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material.icons.outlined.KeyboardArrowDown
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp

/** A native anchored menu for settings and long catalogues, not an action menu or a filter strip. */
@Composable
internal fun <Value> ChoiceDropdown(
    label: String,
    options: List<Pair<Value, String>>,
    chosen: Value,
    choose: (Value) -> Unit,
    title: String = "",
    dividerAfter: Int = 0,
    leadingIcon: (@Composable (Value) -> Unit)? = null,
    description: (Value) -> String = { "" },
) {
    var expanded by remember { mutableStateOf(false) }
    Box {
        TextButton(
            onClick = { expanded = true },
            enabled = options.isNotEmpty(),
            contentPadding = PaddingValues(start = 10.dp, end = 4.dp),
            modifier = Modifier.widthIn(max = 200.dp).semantics {
                role = Role.DropdownList
                if (title.isNotBlank()) contentDescription = "$title, $label"
            },
        ) {
            Text(label, Modifier.weight(1f, fill = false))
            Icon(Icons.Outlined.KeyboardArrowDown, null, Modifier.size(20.dp))
        }
        DropdownMenu(
            expanded = expanded, onDismissRequest = { expanded = false },
            shape = MaterialTheme.shapes.medium,
        ) {
            options.forEachIndexed { index, (value, name) ->
                if (index > 0 && index == dividerAfter) HorizontalDivider()
                val current = value == chosen
                DropdownMenuItem(
                    modifier = Modifier.semantics { selected = current },
                    text = {
                        Column {
                            Text(name)
                            val details = description(value)
                            if (details.isNotBlank()) {
                                Text(details, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                        }
                    },
                    leadingIcon = if (leadingIcon == null) null else ({ leadingIcon(value) }),
                    trailingIcon = if (!current) null else ({
                        Icon(Icons.Outlined.Check, null, Modifier.size(20.dp), tint = MaterialTheme.colorScheme.primary)
                    }),
                    onClick = {
                        expanded = false
                        if (!current) choose(value)
                    },
                )
            }
        }
    }
}
