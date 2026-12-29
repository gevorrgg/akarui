package app.akarui.android.ui.exercises

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.LibraryBooks
import androidx.compose.material.icons.automirrored.outlined.MenuBook
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.unit.dp
import app.akarui.android.ui.theme.Akarui

/** The same glyph on a quiet palette circle in lists, or bare on a Quick Practice tile. */
internal class ExerciseIcon(val symbol: ImageVector) {
    @Composable
    fun Tile() {
        val accent = Akarui.colors.accent
        Box(
            Modifier.size(36.dp).background(accent.copy(alpha = 0.09f), CircleShape),
            contentAlignment = Alignment.Center,
        ) {
            Icon(symbol, contentDescription = null, tint = accent, modifier = Modifier.size(18.dp))
        }
    }
}

/** Icons describe the task, never its availability, score or training preferences. */
internal fun exerciseGlyph(id: String): ImageVector = when (id) {
    "smart" -> Icons.Outlined.AutoAwesome
    "writer", "handwriting", "trace", "delayed-copy", "missing-strokes", "stroke-order", "stroke-count" -> Icons.Outlined.Draw
    "reader", "reading", "on-choice", "kun-choice", "type-reading", "reading-kanji", "reading-in-word", "okurigana", "phonetic",
    "read-kana-word", "compound-reading", "read-sentence", "passage-hunt" -> Icons.AutoMirrored.Outlined.MenuBook
    "listener", "listening", "listen-kanji", "listen-meaning", "minimal-pair", "listen-type",
    "listen-sentence", "listen-kana", "listen-kana-word" -> Icons.Outlined.Headphones
    "five-way" -> Icons.Outlined.Shuffle
    "rescue" -> Icons.Outlined.GpsFixed
    "difficult", "difficult-characters", "difficult-words" -> Icons.Outlined.Flag
    "saved-characters", "saved-words" -> Icons.Outlined.Bookmark
    "recognition", "kanji-meaning", "meaning-kanji", "true-false", "spot-kanji", "flash", "spot-lie",
    "kana-romaji", "romaji-kana", "spot-kana" -> Icons.Outlined.Visibility
    "writing", "write-meaning", "write-sound", "write-kana-sound", "kakitori", "write-in-japanese" -> Icons.Outlined.Edit
    "words", "vocabulary", "word-meaning", "everyday-word-meaning", "loanword-meaning",
    "missing-kanji", "build-word", "sentence-cloze", "word-sprint" -> Icons.AutoMirrored.Outlined.LibraryBooks
    "structure", "characters", "radical", "missing-part", "assemble", "find-part" -> Icons.Outlined.GridView
    "recall", "card-recall", "everyday-word-recall", "complete-sentence" -> Icons.Outlined.Psychology
    "match-pairs", "kana-pairs" -> Icons.Outlined.Link
    "translate" -> Icons.Outlined.Translate
    "type-romaji", "type-word", "type-meaning" -> Icons.Outlined.Keyboard
    else -> Icons.Outlined.Tune
}

internal fun sessionTypeIcon(sessionTypeId: String) = ExerciseIcon(exerciseGlyph(sessionTypeId))
internal fun categoryIcon(category: String) = ExerciseIcon(exerciseGlyph(category))
