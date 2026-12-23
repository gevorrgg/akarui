package app.akarui.android.ui.components

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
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
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** A row of joined buttons of which exactly one is chosen, as for Kanji · Hiragana · Katakana. */
@Composable
fun SegmentedChoice(choices: List<Choice>, chosenValue: String, onChoose: (String) -> Unit, modifier: Modifier = Modifier) {
    Row(
        modifier = modifier
            .horizontalScroll(rememberScrollState())
            .background(Akarui.colors.accentSoft, RoundedCornerShape(Radius.control + 3.dp))
            .padding(3.dp),
        horizontalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        for (choice in choices) {
            val isChosen = choice.valueText == chosenValue
            val background = if (isChosen) Akarui.colors.surface else androidx.compose.ui.graphics.Color.Transparent

            Box(
                modifier = Modifier
                    .background(background, RoundedCornerShape(Radius.control))
                    .clickable(role = Role.RadioButton) { onChoose(choice.valueText) }
                    .padding(horizontal = 14.dp, vertical = 7.dp),
            ) {
                Text(
                    choice.label,
                    fontSize = 14.sp,
                    color = if (isChosen) Akarui.colors.ink else Akarui.colors.muted,
                    fontWeight = if (isChosen) FontWeight.SemiBold else FontWeight.Normal,
                )
            }
        }
    }
}
