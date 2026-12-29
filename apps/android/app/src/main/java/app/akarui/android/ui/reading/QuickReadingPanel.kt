package app.akarui.android.ui.reading

import android.content.SharedPreferences
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ManageSearch
import androidx.compose.material.icons.outlined.Refresh
import androidx.compose.material.icons.outlined.WarningAmber
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.reading.QuickReading
import app.akarui.android.reading.QuickReadingChoice
import app.akarui.android.reading.QuickReadingLength
import app.akarui.android.reading.QuickReadingSettings
import app.akarui.android.reading.ReadingLevel
import app.akarui.android.reading.ReadingScript
import app.akarui.android.reading.ReadingState
import app.akarui.android.ui.components.ChoiceDropdown
import app.akarui.android.ui.components.FilterCapsules
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.launch

/** Quick Reading's settings, kept between visits. "Any topic" is "", "automatic difficulty" is -1. */
private class QuickReadingPreferences(private val preferences: SharedPreferences) {
    var category: String
        get() = preferences.getString("quick.category", "") ?: ""
        set(value) = preferences.edit().putString("quick.category", value).apply()

    var level: Int
        get() = preferences.getInt("quick.level", -1)
        set(value) = preferences.edit().putInt("quick.level", value).apply()

    var length: String
        get() = preferences.getString("quick.length", "automatic") ?: "automatic"
        set(value) = preferences.edit().putString("quick.length", value).apply()

    var script: String
        get() = preferences.getString("quick.script", "any") ?: "any"
        set(value) = preferences.edit().putString("quick.script", value).apply()
}

/**
 * Quick Reading: Find a Text picks the text of the library that suits the learner best now; each further
 * press skips previous suggestions until all matching texts have been shown.
 */
@Composable
internal fun QuickReadingPanel(
    state: AppState,
    reading: ReadingState,
    suggestions: QuickReadingSession,
    open: (String, ReadingScript) -> Unit,
    modifier: Modifier = Modifier,
) {
    val context = LocalContext.current
    val preferences = remember { QuickReadingPreferences(readingPreferences(context)) }
    var category by rememberSaveable { mutableStateOf(preferences.category) }
    var level by rememberSaveable { mutableStateOf(preferences.level) }
    var length by rememberSaveable { mutableStateOf(preferences.length) }
    var script by rememberSaveable { mutableStateOf(preferences.script) }
    val scope = rememberCoroutineScope()
    val colors = Akarui.colors
    val isChoosing = suggestions.isChoosing
    val choice = suggestions.choice

    fun findText() {
        val library = reading.library ?: return
        val settings = QuickReadingSettings(
            category = category.ifEmpty { null },
            level = ReadingLevel.fromRaw(level),
            length = QuickReadingLength.fromRaw(length),
            script = ReadingScript.fromRaw(script),
        )
        scope.launch(start = CoroutineStart.UNDISPATCHED) {
            state.attempt("Choosing a text") {
                suggestions.find { skipped ->
                    reading.reloadProfile(state.engine, state.progressVersion.value)
                    QuickReading.choose(library, reading.profile, reading.historySnapshot, settings, skipped)
                }
            }
        }
    }

    Column(
        modifier = modifier.fillMaxWidth().background(colors.surface, RoundedCornerShape(Radius.card)).padding(20.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        QuickReadingHeading()
        FindTextButton(hasChoice = choice != null, isChoosing = isChoosing, enabled = reading.library != null && !isChoosing, find = ::findText)

        if (choice != null) {
            HorizontalDivider(color = colors.ghost)
            // While the next text is being chosen, the current one is veiled.
            val veil = if (isChoosing) Modifier.background(colors.surface.copy(alpha = 0.5f)) else Modifier
            QuickReadingResult(choice, reading.categoryName(choice.text.primaryCategory), veil, enabled = !isChoosing) {
                open(choice.text.uid, ReadingScript.fromRaw(script))
            }
        } else if (suggestions.foundNothing) {
            MutedText("No text matches all these filters. Try Any Topic, a different level or Automatic length.")
        }

        QuickReadingFilters(
            reading = reading,
            category = category,
            level = level,
            length = length,
            script = script,
            chooseCategory = { chosen ->
                if (category != chosen) {
                    suggestions.reset()
                    category = chosen
                    preferences.category = chosen
                }
            },
            chooseLevel = { chosen ->
                if (level != chosen) {
                    suggestions.reset()
                    level = chosen
                    preferences.level = chosen
                }
            },
            chooseLength = { chosen ->
                if (length != chosen) {
                    suggestions.reset()
                    length = chosen
                    preferences.length = chosen
                }
            },
            chooseScript = { chosen ->
                if (script != chosen) {
                    suggestions.reset()
                    script = chosen
                    preferences.script = chosen
                }
            },
        )
    }
}

@Composable
private fun QuickReadingHeading() {
    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text("Quick Reading", fontSize = 18.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
        MutedText("Picks a text from the library that suits what you know now.")
    }
}

/** Find a Text, or Another Text once one is shown; a spinner while choosing. */
@Composable
private fun FindTextButton(hasChoice: Boolean, isChoosing: Boolean, enabled: Boolean, find: () -> Unit) {
    val colors = Akarui.colors

    Button(
        onClick = find,
        enabled = enabled,
        colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent),
    ) {
        if (isChoosing) {
            CircularProgressIndicator(Modifier.size(18.dp), color = colors.onAccent, strokeWidth = 2.dp)
        } else {
            Icon(if (hasChoice) Icons.Outlined.Refresh else Icons.AutoMirrored.Outlined.ManageSearch, contentDescription = null, modifier = Modifier.size(18.dp))
        }

        Spacer(Modifier.width(8.dp))
        Text(if (hasChoice) "Another Text" else "Find a Text")
    }
}

/** Only the long list of topics warrants opening a menu. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun QuickReadingFilters(
    reading: ReadingState,
    category: String,
    level: Int,
    length: String,
    script: String,
    chooseCategory: (String) -> Unit,
    chooseLevel: (Int) -> Unit,
    chooseLength: (String) -> Unit,
    chooseScript: (String) -> Unit,
) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        ChoiceDropdown(
            label = reading.categoryName(category.ifEmpty { null }) ?: "Any Topic",
            options = listOf("" to "Any Topic") + reading.categories.map { it.id to it.name },
            chosen = category,
            choose = chooseCategory,
            dividerAfter = 1,
        )
        FilterCapsules(
            options = listOf(-1 to "Auto level") + ReadingLevel.entries.map { it.raw to it.label },
            selected = level,
            label = "Quick reading level",
            choose = chooseLevel,
        )
        FilterCapsules(
            options = QuickReadingLength.entries.map {
                it.raw to if (it == QuickReadingLength.Automatic) "Auto length" else it.label
            },
            selected = length,
            label = "Quick reading length",
            choose = chooseLength,
        )
        FilterCapsules(
            options = ReadingScript.entries.map { it.raw to it.label },
            selected = script,
            label = "Quick reading script",
            choose = chooseScript,
        )
    }
}

/**
 * The chosen text: its title and level, author and length, the start of the text, why it was chosen,
 * a warning when it is harder than wanted, and Read.
 */
@Composable
private fun QuickReadingResult(choice: QuickReadingChoice, categoryName: String?, modifier: Modifier, enabled: Boolean, read: () -> Unit) {
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont
    val text = choice.text

    Column(modifier.testTag("Quick Reading: ${text.uid}"), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                Text(text.title, fontFamily = font, fontSize = 24.sp, color = colors.ink, modifier = Modifier.weight(1f, fill = false))
                LevelBadge(text.level)
            }

            val author = text.author.takeIf { it.isNotBlank() && text.hiraganaLevel == null }
            MutedText(listOfNotNull(author, categoryName, "${text.readingMinutes} min").joinToString(" · "))
        }

        Text(text.excerpt, fontFamily = font, fontSize = 15.sp, color = colors.ink.copy(alpha = 0.85f), maxLines = 2, overflow = TextOverflow.Ellipsis)

        Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
            for (reason in choice.reasons) {
                MutedText(reason, fontSize = 13.sp)
            }
        }

        if (choice.isHarderThanWanted) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Icon(Icons.Outlined.WarningAmber, contentDescription = null, tint = colors.ink, modifier = Modifier.size(18.dp))
                Text("This may be more challenging than you prefer: it is the closest text the library has.", fontSize = 13.sp, color = colors.ink)
            }
        }

        OutlinedButton(onClick = read, enabled = enabled) { Text("Read") }
    }
}
