package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.FuriganaSegment
import app.akarui.android.ui.theme.Akarui

/**
 * Japanese text with small readings above its kanji. A word stays together; a sentence wraps
 * between segments. The target of a question is in the accent colour.
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun Furigana(
    segments: List<FuriganaSegment>,
    fontSize: TextUnit,
    modifier: Modifier = Modifier,
    showsReadings: Boolean = true,
    hidesTargetReading: Boolean = false,
    wraps: Boolean = false,
) {
    val content: @Composable () -> Unit = {
        for (segment in segments) {
            Segment(segment, fontSize, showsReadings, hidesTargetReading)
        }
    }

    if (wraps) {
        FlowRow(modifier = modifier, horizontalArrangement = Arrangement.Center, verticalArrangement = Arrangement.Bottom) { content() }
    } else {
        Row(modifier = modifier, verticalAlignment = Alignment.Bottom) { content() }
    }
}

@Composable
private fun Segment(segment: FuriganaSegment, fontSize: TextUnit, showsReadings: Boolean, hidesTargetReading: Boolean) {
    val color = if (segment.isTarget) Akarui.colors.accent else Akarui.colors.ink
    val readingIsHidden = hidesTargetReading && segment.isTarget
    val reading = if (showsReadings && !readingIsHidden) segment.reading.orEmpty() else ""
    val readingSize = (fontSize.value * 0.45f).sp

    Column(horizontalAlignment = Alignment.CenterHorizontally) {
        Text(reading, style = TextStyle(fontSize = readingSize, color = Akarui.colors.muted, fontFamily = Akarui.appearance.characterFont))
        Text(
            segment.text,
            style = TextStyle(
                fontSize = fontSize,
                color = color,
                fontFamily = Akarui.appearance.characterFont,
                fontWeight = if (segment.isTarget) FontWeight.SemiBold else FontWeight.Normal,
            ),
        )
    }
}

/** Reads the furigana markup the engine uses in a few places: {漢字|かんじ} and [target]. */
object FuriganaMarkup {
    private val pattern = Regex("""\{([^|]+)\|([^}]+)\}|[\[\]]|[^{}\[\]]+""")

    fun parse(markup: String): List<FuriganaSegment> {
        val segments = mutableListOf<FuriganaSegment>()
        var isInsideTarget = false

        for (match in pattern.findAll(markup)) {
            val text = match.value

            when {
                text == "[" -> isInsideTarget = true
                text == "]" -> isInsideTarget = false
                match.groups[1] != null -> segments.add(FuriganaSegment(match.groupValues[1], match.groupValues[2], isInsideTarget))
                else -> segments.add(FuriganaSegment(text, null, isInsideTarget))
            }
        }

        return segments
    }
}
