package app.akarui.android.widget

import android.app.Activity
import android.appwidget.AppWidgetManager
import android.content.Intent
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.dynamicDarkColorScheme
import androidx.compose.material3.dynamicLightColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import app.akarui.android.AkaruiApplication
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/** The launcher supplies an appWidgetId for both the initial choice and later edits. */
class DeckConfigurationActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val id = intent.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, AppWidgetManager.INVALID_APPWIDGET_ID)
        val result = Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, id)
        setResult(Activity.RESULT_CANCELED, result)
        if (id == AppWidgetManager.INVALID_APPWIDGET_ID) {
            finish()
            return
        }
        val widgets = (application as AkaruiApplication).deckWidgets
        setContent {
            val dark = isSystemInDarkTheme()
            val scheme = when {
                Build.VERSION.SDK_INT >= 31 && dark -> dynamicDarkColorScheme(this)
                Build.VERSION.SDK_INT >= 31 -> dynamicLightColorScheme(this)
                dark -> darkColorScheme()
                else -> lightColorScheme()
            }
            MaterialTheme(colorScheme = scheme) {
                Surface(Modifier.fillMaxSize()) {
                    Box(Modifier.safeDrawingPadding(), contentAlignment = Alignment.Center) {
                        ConfigureDeck(widgets, id, cancel = { finish() }) {
                            setResult(Activity.RESULT_OK, result)
                            finish()
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun ConfigureDeck(widgets: DeckWidgets, id: Int, cancel: () -> Unit, saved: () -> Unit) {
    var selection by remember { mutableStateOf<WidgetSelection?>(null) }
    var failed by remember { mutableStateOf(false) }
    var attempt by remember { mutableIntStateOf(0) }

    LaunchedEffect(attempt) {
        try {
            failed = false
            selection = widgets.choices(id)
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: Exception) {
            failed = true
        }
    }

    val current = selection
    when {
        failed -> Column(horizontalAlignment = Alignment.CenterHorizontally) {
            Text("Could not open your decks.")
            TextButton(onClick = { attempt++ }) { Text("Try again") }
            TextButton(onClick = cancel) { Text("Cancel") }
        }
        current == null -> CircularProgressIndicator()
        else -> DeckEditor(current, cancel) { sourceId, showAnswer, minutes ->
            try {
                widgets.configure(id, sourceId, showAnswer, minutes)
                saved()
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (_: Exception) {
                failed = true
            }
        }
    }
}

/** All edits remain local until Save. A removed lesson is never replaced by a default deck. */
@Composable
private fun DeckEditor(
    selection: WidgetSelection,
    cancel: () -> Unit,
    save: suspend (String, Boolean, Int) -> Unit,
) {
    val scope = rememberCoroutineScope()
    var saving by remember { mutableStateOf(false) }
    var sourceId by rememberSaveable { mutableStateOf(selection.cursor?.sourceId) }
    var showAnswer by rememberSaveable { mutableStateOf(selection.cursor?.answerByDefault == true) }
    var minutes by rememberSaveable { mutableIntStateOf(selection.cursor?.minutes ?: 0) }
    val chosen = selection.sources.find { it.id == sourceId }

    Column(Modifier.widthIn(max = 560.dp).fillMaxSize().padding(20.dp)) {
        Text("Card deck", style = MaterialTheme.typography.headlineMedium)
        LazyColumn(modifier = Modifier.weight(1f)) {
            item {
                Row(
                    Modifier.fillMaxWidth().toggleable(showAnswer, role = Role.Switch) { showAnswer = it }
                        .padding(vertical = 10.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Text("Show answers by default", Modifier.weight(1f))
                    Switch(checked = showAnswer, onCheckedChange = null)
                }
                IntervalPicker(minutes) { minutes = it }
                Text(
                    "Swipe vertically or use the arrows. Tap the character to show or hide the answer.",
                    style = MaterialTheme.typography.bodyMedium,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    modifier = Modifier.padding(vertical = 12.dp),
                )
                Text("Choose a deck", style = MaterialTheme.typography.titleMedium)
            }
            items(selection.sources, key = { it.id }) { source ->
                val selected = source == chosen
                Row(
                    Modifier.fillMaxWidth().selectable(selected, role = Role.RadioButton) { sourceId = source.id }
                        .padding(vertical = 14.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(12.dp),
                ) {
                    RadioButton(selected = selected, onClick = null)
                    Text(source.name, Modifier.weight(1f))
                    Text(source.symbols.size.toString(), color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
        }
        Row(
            Modifier.fillMaxWidth().padding(top = 12.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp, Alignment.End),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            TextButton(enabled = !saving, onClick = cancel) { Text("Cancel") }
            Button(
                enabled = chosen != null && !saving,
                onClick = {
                    if (chosen != null) {
                        saving = true
                        scope.launch { save(chosen.id, showAnswer, minutes) }
                    }
                },
            ) { Text("Save") }
        }
    }
}

@Composable
private fun IntervalPicker(minutes: Int, select: (Int) -> Unit) {
    var expanded by remember { mutableStateOf(false) }
    val options = mapOf(0 to "Manual", 30 to "30 minutes", 60 to "1 hour", 180 to "3 hours", 360 to "6 hours")
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Text("Change cards", Modifier.weight(1f))
        Box {
            TextButton(onClick = { expanded = true }) { Text(options.getValue(minutes)) }
            DropdownMenu(expanded = expanded, onDismissRequest = { expanded = false }) {
                for ((interval, label) in options) {
                    DropdownMenuItem(text = { Text(label) }, onClick = {
                        expanded = false
                        select(interval)
                    })
                }
            }
        }
    }
    if (minutes > 0) {
        Text("Android may delay changes to save battery.", style = MaterialTheme.typography.bodySmall)
    }
}
