package app.akarui.android.ui.reading

import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.ExpandLess
import androidx.compose.material.icons.outlined.ExpandMore
import androidx.compose.material.icons.outlined.TaskAlt
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.reading.ReadingDocument
import app.akarui.android.reading.ReadingState
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.theme.Akarui

// What stands before and after a text in the reader.

/** The text's title and subtitle, its level, author, length and categories. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun ReaderTextHeader(document: ReadingDocument, reading: ReadingState, textSize: Float, modifier: Modifier) {
    val summary = document.summary
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont
    val original = summary.hiraganaLevel == null
    val facts = listOfNotNull(
        summary.author.takeIf { original && it.isNotBlank() }, summary.titleEnglish,
        "${summary.readingMinutes} min", if (original) "%,d characters".format(summary.characters) else "Hiragana Only",
    )

    SelectionContainer(modifier) {
        Column(verticalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.padding(bottom = 8.dp)) {
            Text(summary.title, fontFamily = font, fontSize = (textSize * 1.6f).sp, lineHeight = (textSize * 2f).sp, color = colors.ink)
            summary.subtitle?.let { Text(it, fontFamily = font, fontSize = textSize.sp, color = colors.muted) }

            FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp), itemVerticalAlignment = Alignment.CenterVertically) {
                LevelBadge(summary.level)
                MutedText(facts.joinToString(" · "))
            }

            MutedText("Hold a word to translate a sentence.", fontSize = 13.sp)
            if (document.categories.isNotEmpty()) {
                MutedText(document.categories.mapNotNull { reading.categoryName(it) }.joinToString(" · "), fontSize = 13.sp)
            }
        }
    }
}

/** Mark as Read, the translation when there is one, and where the text comes from. */
@Composable
internal fun ReaderTextFooter(document: ReadingDocument, isFinished: Boolean, toggleFinished: () -> Unit, modifier: Modifier) {
    val colors = Akarui.colors

    Column(modifier, verticalArrangement = Arrangement.spacedBy(12.dp)) {
        HorizontalDivider(color = colors.ghost)
        MarkAsReadWideButton(isFinished, toggleFinished)

        document.translation?.let { translation ->
            Text("Translation", fontWeight = FontWeight.SemiBold, color = colors.ink)
            SelectionContainer { Text(translation, color = colors.ink) }
        }

        TextSource(document)
        EditionAndProcessing(document)
    }
}

@Composable
private fun MarkAsReadWideButton(isFinished: Boolean, toggleFinished: () -> Unit) {
    val colors = Akarui.colors

    Button(onClick = toggleFinished, colors = ButtonDefaults.buttonColors(containerColor = colors.accent, contentColor = colors.onAccent)) {
        Icon(if (isFinished) Icons.Outlined.CheckCircle else Icons.Outlined.TaskAlt, contentDescription = null, modifier = Modifier.size(18.dp))
        Spacer(Modifier.width(8.dp))
        Text(if (isFinished) "Read" else "Mark as Read")
    }
}

/** Who wrote or published the text, its licence, a link to the source, and how its difficulty was judged. */
@Composable
private fun TextSource(document: ReadingDocument) {
    val provenance = document.provenance
    val colors = Akarui.colors
    val context = LocalContext.current
    val hasWebLink = provenance.textUrl.startsWith("http")

    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text("Source", fontWeight = FontWeight.SemiBold, color = colors.ink)

        SelectionContainer {
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Text(provenance.attribution, fontSize = 14.sp, color = colors.ink)
                MutedText(provenance.licence)
            }
        }

        if (hasWebLink) {
            TextButton(onClick = { context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(provenance.textUrl))) }, contentPadding = PaddingValues(0.dp)) {
                Text(provenance.sourceName, color = colors.accent)
            }
        }

        MutedText(provenance.difficultyNote)
    }
}

/** A row that unfolds the edition the text was taken from and how it was processed. */
@Composable
private fun EditionAndProcessing(document: ReadingDocument) {
    var isOpen by remember { mutableStateOf(false) }
    val colors = Akarui.colors

    Row(
        Modifier.fillMaxWidth().clickable(role = Role.Button) { isOpen = !isOpen }.padding(vertical = 6.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text("Edition and Processing", color = colors.ink, fontSize = 14.sp, modifier = Modifier.weight(1f))
        Icon(if (isOpen) Icons.Outlined.ExpandLess else Icons.Outlined.ExpandMore, contentDescription = null, tint = colors.muted)
    }

    if (isOpen) {
        EditionNotes(document)
    }
}

/** The publication details (the colophon last), the processing notes, and where the furigana come from. */
@Composable
private fun EditionNotes(document: ReadingDocument) {
    val publication = document.provenance.publication

    SelectionContainer {
        Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
            for ((key, value) in publication.toSortedMap()) {
                if (key != "colophon") {
                    MutedText("$key: $value", fontSize = 12.sp)
                }
            }

            publication["colophon"]?.let { MutedText(it, fontSize = 12.sp) }

            for (note in document.provenance.processingNotes) {
                MutedText(note, fontSize = 12.sp)
            }

            MutedText(
                "Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.",
                fontSize = 12.sp,
            )
        }
    }
}
