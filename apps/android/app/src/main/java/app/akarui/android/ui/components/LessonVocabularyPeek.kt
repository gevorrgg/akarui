package app.akarui.android.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.Placeable
import androidx.compose.ui.layout.SubcomposeLayout
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.WordPresentation
import app.akarui.android.ui.theme.Akarui

/** A held preview cannot be scrolled. Stop at the last complete spelling–meaning
 * pair that fits between the heading and the progress line, even at large type.
 */
@Composable
internal fun LessonVocabularyPeek(words: List<WordPresentation>, modifier: Modifier) {
    SubcomposeLayout(modifier.fillMaxWidth().testTag("Lesson vocabulary peek")) { constraints ->
        val natural = constraints.copy(minHeight = 0, maxHeight = Constraints.Infinity)
        val gap = 10.dp.roundToPx()
        val rows = mutableListOf<Placeable>()
        var height = 0
        for ((index, word) in words.withIndex()) {
            val row = subcompose(index) { VocabularyPair(word) }.single().measure(natural)
            val nextHeight = height + row.height + if (rows.isEmpty()) 0 else gap
            if (nextHeight > constraints.maxHeight) break
            rows.add(row)
            height = nextHeight
        }
        if (rows.size < words.size) {
            while (rows.isNotEmpty()) {
                val remaining = words.size - rows.size
                val note = subcompose("more:$remaining") { MutedText("+$remaining more") }.single().measure(natural)
                if (height + gap + note.height <= constraints.maxHeight) {
                    rows.add(note)
                    height += gap + note.height
                    break
                }
                if (rows.size == 1) break
                height -= rows.removeAt(rows.lastIndex).height + gap
            }
        }
        layout(constraints.maxWidth, height) {
            var top = 0
            for (row in rows) {
                row.placeRelative(0, top)
                top += row.height + gap
            }
        }
    }
}

/** Keep the dictionary order and use the same real readings and glosses as the word card. */
@Composable
private fun VocabularyPair(word: WordPresentation) {
    Row(
        Modifier.fillMaxWidth().semantics(mergeDescendants = true) {},
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Column(Modifier.weight(0.48f)) {
            JapaneseText(word.text, 18.sp)
            if (word.reading.isNotBlank() && word.reading != word.text) MutedText(word.reading, fontSize = 13.sp)
        }
        Text(word.meaning, Modifier.weight(0.52f), color = Akarui.colors.ink, fontSize = 14.sp)
    }
}
