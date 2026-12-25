package app.akarui.android.ui.exercises

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Chat
import androidx.compose.material.icons.automirrored.filled.MenuBook
import androidx.compose.material.icons.filled.AutoAwesome
import androidx.compose.material.icons.filled.Draw
import androidx.compose.material.icons.filled.GpsFixed
import androidx.compose.material.icons.filled.GridView
import androidx.compose.material.icons.filled.Hearing
import androidx.compose.material.icons.filled.Psychology
import androidx.compose.material.icons.filled.Shuffle
import androidx.compose.material.icons.filled.Sync
import androidx.compose.material.icons.filled.Tune
import androidx.compose.material.icons.filled.Visibility
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/**
 * The small coloured square before a row, as in the Mac's System Settings: a white symbol, or a
 * short white text such as a JLPT level, on a colour of its own.
 */
internal class ExerciseIcon(val symbol: ImageVector? = null, val text: String = "", val color: Color) {
    @Composable
    fun Tile() {
        Box(
            // Empty semantics: the tile is decoration, the row's title already says what it is.
            Modifier.size(28.dp).background(color, RoundedCornerShape(7.dp)).semantics { },
            contentAlignment = Alignment.Center,
        ) {
            if (symbol != null) {
                Icon(symbol, contentDescription = null, tint = Color.White, modifier = Modifier.size(17.dp))
            } else {
                Text(text, color = Color.White, fontSize = 14.sp, fontWeight = FontWeight.Bold)
            }
        }
    }
}

private val Blue = Color(0xFF1F74F0)
private val Sky = Color(0xFF2D9CDB)
private val Teal = Color(0xFF1FA8B0)
private val Pink = Color(0xFFEC3C6C)
private val Purple = Color(0xFF9A4FD8)
private val Red = Color(0xFFE9372A)
private val Indigo = Color(0xFF5856D6)
private val Green = Color(0xFF2FB452)
private val Brown = Color(0xFF9C7A56)
private val Gray = Color(0xFF82828A)

/** The JLPT levels from the easiest, N5, to the hardest, N1. */
internal val JLPT_LEVELS_EASIEST_FIRST = listOf(5, 4, 3, 2, 1)

/** A JLPT level's number on its colour, from green for N5 to purple for N1. */
internal fun jlptLevelIcon(level: Int): ExerciseIcon {
    val color = when (level) {
        5 -> Green
        4 -> Teal
        3 -> Blue
        2 -> Indigo
        else -> Purple
    }

    return ExerciseIcon(text = "$level", color = color)
}

/** What the kanji of a JLPT level are used for. */
internal fun jlptLevelDescription(level: Int): String = when (level) {
    5 -> "The first kanji, for everyday basics"
    4 -> "Kanji of daily life and simple texts"
    3 -> "Kanji for everyday reading and conversation"
    2 -> "Kanji of newspapers, work and general writing"
    else -> "The full set for advanced reading"
}

/** The icon of a built-in session type; session types the learner made get the sliders icon. */
internal fun sessionTypeIcon(sessionTypeId: String): ExerciseIcon = when (sessionTypeId) {
    "smart" -> ExerciseIcon(Icons.Filled.AutoAwesome, color = Blue)
    "writer" -> ExerciseIcon(Icons.Filled.Draw, color = Sky)
    "reader" -> ExerciseIcon(Icons.AutoMirrored.Filled.MenuBook, color = Teal)
    "listener" -> ExerciseIcon(Icons.Filled.Hearing, color = Pink)
    "five-way" -> ExerciseIcon(Icons.Filled.Shuffle, color = Purple)
    "rescue" -> ExerciseIcon(Icons.Filled.GpsFixed, color = Red)
    else -> ExerciseIcon(Icons.Filled.Tune, color = Gray)
}

/** The icon of the cards marked "Repeat more often". */
internal fun difficultCardsIcon(): ExerciseIcon = ExerciseIcon(Icons.Filled.Sync, color = Blue)

/** The icon of a kind of exercise. */
internal fun categoryIcon(category: String): ExerciseIcon = when (category) {
    "recognition" -> ExerciseIcon(Icons.Filled.Visibility, color = Indigo)
    "reading" -> ExerciseIcon(Icons.AutoMirrored.Filled.MenuBook, color = Teal)
    "writing" -> ExerciseIcon(Icons.Filled.Draw, color = Sky)
    "listening" -> ExerciseIcon(Icons.Filled.Hearing, color = Pink)
    "vocabulary" -> ExerciseIcon(Icons.AutoMirrored.Filled.Chat, color = Green)
    "structure" -> ExerciseIcon(Icons.Filled.GridView, color = Brown)
    "recall" -> ExerciseIcon(Icons.Filled.Psychology, color = Purple)
    else -> ExerciseIcon(Icons.Filled.Tune, color = Gray)
}
