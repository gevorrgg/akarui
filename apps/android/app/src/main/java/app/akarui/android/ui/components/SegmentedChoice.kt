package app.akarui.android.ui.components

import androidx.compose.foundation.background
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/**
 * A row of joined buttons of which exactly one is chosen, as for Kanji · Hiragana · Katakana. As on
 * the web: a faint neutral track, and the chosen one raised, in the accent colour.
 */
@Composable
fun SegmentedChoice(choices: List<Choice>, chosenValue: String, onChoose: (String) -> Unit, modifier: Modifier = Modifier) {
    SegmentedTrack(choices, chosenValue, onChoose, modifier.horizontalScroll(rememberScrollState()))
}

/** The track without a scrolling viewport, so a library can measure its natural width first. */
@Composable
internal fun SegmentedTrack(
    choices: List<Choice>,
    chosenValue: String,
    onChoose: (String) -> Unit,
    modifier: Modifier = Modifier,
    enabled: Boolean = true,
) {
    Row(
        modifier = modifier
            .background(Akarui.colors.ink.copy(alpha = 0.06f), RoundedCornerShape(Radius.control + 3.dp))
            .padding(3.dp),
        horizontalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        for (choice in choices) {
            val isChosen = choice.valueText == chosenValue
            val chosenFill = if (Akarui.colors.isDark) Akarui.colors.accentSoft else Akarui.colors.surface
            val shape = RoundedCornerShape(Radius.control)

            Box(
                modifier = Modifier
                    .then(if (isChosen) Modifier.shadow(2.dp, shape).background(chosenFill, shape) else Modifier)
                    .selectable(selected = isChosen, enabled = enabled, role = Role.RadioButton) { onChoose(choice.valueText) }
                    .padding(horizontal = 14.dp, vertical = 7.dp),
            ) {
                Text(
                    choice.label,
                    fontSize = 14.sp,
                    color = if (isChosen) Akarui.colors.accent else Akarui.colors.muted,
                    fontWeight = if (isChosen) FontWeight.SemiBold else FontWeight.Normal,
                )
            }
        }
    }
}
