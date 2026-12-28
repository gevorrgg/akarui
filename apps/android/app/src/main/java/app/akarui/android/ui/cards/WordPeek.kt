package app.akarui.android.ui.cards

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.theme.Akarui

/** Already on the row: no engine request or second window is needed while a word is held. */
@Composable
internal fun WordPeek(text: String, reading: String, meaning: String) {
    Column(
        Modifier.fillMaxWidth().testTag("Word peek"),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        BoxWithConstraints(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            val size = with(LocalDensity.current) {
                (maxWidth.toPx() / text.codePointCount(0, text.length).coerceAtLeast(1))
                    .coerceIn(21.sp.toPx(), 54.sp.toPx()).toSp()
            }
            JapaneseText(text, size)
        }
        if (reading.isNotBlank() && reading != text) JapaneseText(reading, 22.sp, color = Akarui.colors.muted)
        if (meaning.isNotBlank()) {
            Text(meaning, textAlign = TextAlign.Center, fontSize = 19.sp, fontWeight = FontWeight.Medium,
                color = Akarui.colors.ink, maxLines = 4, overflow = androidx.compose.ui.text.style.TextOverflow.Ellipsis)
        }
    }
}
