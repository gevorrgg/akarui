package app.akarui.android.ui.reading

import androidx.compose.foundation.background
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.wrapContentWidth
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.reading.PassageSelection
import app.akarui.android.reading.ReaderProfile
import app.akarui.android.reading.ReadingParagraph
import app.akarui.android.reading.ReadingPiece
import app.akarui.android.reading.Ruby
import app.akarui.android.ui.theme.Akarui

/** Furigana are this much of the text size. */
private const val FURIGANA_SCALE = 0.48f

/** How far furigana may run over a neighbour without furigana of its own, in characters. */
private const val FURIGANA_OVERHANG = 0.25f

/** One paragraph: its words side by side, wrapping like text, each with the furigana the mode allows. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun ReaderParagraph(
    paragraph: ReadingParagraph,
    size: TextUnit,
    mode: FuriganaMode,
    profile: ReaderProfile,
    openWord: (ReadingPiece) -> Unit,
    modifier: Modifier,
    selection: PassageSelection? = null,
    openedWordId: Int? = null,
    select: (ReadingPiece) -> Unit = {},
) {
    if (paragraph.isBlank) {
        Spacer(modifier.height((size.value * 0.4f).dp))
        return
    }

    val wordSize = if (paragraph.isHeading) (size.value * 1.25f).sp else size
    val headingSpace = if (paragraph.isHeading) (size.value * 0.8f).dp else 0.dp
    val pieces = paragraph.pieces
    val furigana = remember(paragraph, mode, profile) { pieces.map { shownFurigana(it, mode, profile) } }
    val unbreakableGroups = remember(paragraph) { JapaneseLineBreaking.unbreakableGroups(pieces) }

    FlowRow(
        modifier = modifier.padding(top = headingSpace),
        verticalArrangement = Arrangement.spacedBy((size.value * 0.25f).dp),
        itemVerticalAlignment = Alignment.Bottom,
    ) {
        for (group in unbreakableGroups) {
            // Pieces that may not be parted at a line end stay on one line together.
            Row(verticalAlignment = Alignment.Bottom) {
                for (index in group) {
                    val piece = pieces[index]

                    FuriganaWord(
                        piece = piece,
                        size = wordSize,
                        furigana = furigana[index],
                        selected = openedWordId == piece.id || selection?.includes(piece) == true,
                        selecting = selection != null,
                        select = { select(piece) },
                        open = { openWord(piece) },
                    )
                }
            }
        }
    }
}

/**
 * Japanese line breaking (kinsoku): closing punctuation, small kana and the long-vowel mark never
 * begin a line, and opening brackets never end one, so each is kept with the piece it belongs to.
 */
internal object JapaneseLineBreaking {
    private val notAtLineStart = "、。，．,.・：；？！?!ー〜」』）］｝〕〉》】ゝゞヽヾぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮ…‥".toSet()
    private val notAtLineEnd = "「『（［｛〔〈《【".toSet()

    /** The pieces in groups that may not be parted at a line end; each group holds the indexes of its pieces. */
    fun unbreakableGroups(pieces: List<ReadingPiece>): List<List<Int>> {
        val groups = mutableListOf<MutableList<Int>>()
        var previousMustJoinNext = false

        for ((index, piece) in pieces.withIndex()) {
            val mayNotStartALine = piece.text.firstOrNull()?.let { it in notAtLineStart } ?: false
            val joinsPrevious = groups.isNotEmpty() && (previousMustJoinNext || mayNotStartALine)

            if (joinsPrevious) {
                groups.last() += index
            } else {
                groups += mutableListOf(index)
            }

            previousMustJoinNext = piece.text.lastOrNull()?.let { it in notAtLineEnd } ?: false
        }

        return groups
    }
}

/** The furigana of a piece that the mode shows: all, none, or only over kanji the learner does not know well. */
private fun shownFurigana(piece: ReadingPiece, mode: FuriganaMode, profile: ReaderProfile): List<Ruby> = when (mode) {
    FuriganaMode.None -> emptyList()
    FuriganaMode.All -> piece.ruby
    FuriganaMode.NewKanji -> piece.ruby.filter { ruby -> coversKanjiNotYetStrong(piece, ruby, profile) }
}

private fun coversKanjiNotYetStrong(piece: ReadingPiece, ruby: Ruby, profile: ReaderProfile): Boolean {
    val end = minOf(piece.text.length, ruby.offset + ruby.length)

    if (ruby.offset >= end) {
        return false
    }

    val coveredText = piece.text.substring(ruby.offset, end)
    return ReaderProfile.kanjiIn(coveredText).any { !profile.isStrong(it) }
}

/** A part of a word: its text, and the reading above it, if it has one. */
private data class WordPart(val text: String, val reading: String?)

/** The word cut where its furigana start and end, each part with its reading above it. */
private fun wordParts(piece: ReadingPiece, furigana: List<Ruby>): List<WordPart> {
    val parts = mutableListOf<WordPart>()
    var position = 0

    for (ruby in furigana.sortedBy { it.offset }) {
        val overlapsOrRunsPastTheEnd = ruby.offset < position || ruby.offset + ruby.length > piece.text.length

        if (overlapsOrRunsPastTheEnd) {
            continue
        }

        if (ruby.offset > position) {
            parts += WordPart(piece.text.substring(position, ruby.offset), reading = null)
        }

        parts += WordPart(piece.text.substring(ruby.offset, ruby.offset + ruby.length), ruby.reading)
        position = ruby.offset + ruby.length
    }

    if (position < piece.text.length) {
        parts += WordPart(piece.text.substring(position), reading = null)
    }

    return parts
}

/** A word with its furigana. Words with kanji, or known to the dictionary, open their sheet when tapped. */
@Composable
private fun FuriganaWord(
    piece: ReadingPiece,
    size: TextUnit,
    furigana: List<Ruby>,
    selected: Boolean,
    selecting: Boolean,
    select: () -> Unit,
    open: () -> Unit,
) {
    val colors = Akarui.colors
    val font = Akarui.appearance.characterFont
    val density = LocalDensity.current
    val opensASheet = piece.vocabularyId != null || piece.kanji.isNotEmpty()
    val furiganaSize = (size.value * FURIGANA_SCALE).sp
    val characterWidth = with(density) { size.toDp() }
    val furiganaCharacterWidth = with(density) { furiganaSize.toDp() }
    val parts = remember(piece, furigana) { wordParts(piece, furigana) }
    val spokenLabel = if (furigana.isEmpty()) piece.text else "${piece.text}, ${furigana.joinToString("") { it.reading }}"

    val tapModifier = if (opensASheet || selecting) {
        Modifier
            .testTag("Reading word: ${piece.start}")
            .combinedClickable(
                role = Role.Button,
                onClickLabel = if (selecting) "Set selection boundary" else "Show the word and its kanji",
                onClick = open, onLongClickLabel = "Select sentence", onLongClick = select,
            )
            .semantics(mergeDescendants = true) { contentDescription = spokenLabel }
    } else {
        Modifier
    }

    val highlight = if (selected) Modifier.background(colors.accent.copy(alpha = 0.22f)) else Modifier
    Row(modifier = tapModifier.then(highlight), verticalAlignment = Alignment.Bottom) {
        parts.forEachIndexed { index, part ->
            // Ruby may overhang okurigana inside this target, never the neighbouring word's
            // hit box. Otherwise tapping the final kana selects the following punctuation.
            val neighbourBeforeHasNoFurigana = index > 0 && parts[index - 1].reading == null
            val neighbourAfterHasNoFurigana = index < parts.lastIndex && parts[index + 1].reading == null
            val roomBefore = if (neighbourBeforeHasNoFurigana) characterWidth * FURIGANA_OVERHANG else 0.dp
            val roomAfter = if (neighbourAfterHasNoFurigana) characterWidth * FURIGANA_OVERHANG else 0.dp
            val layout = part.reading?.let { FuriganaLayout.of(part.text, it, characterWidth, furiganaCharacterWidth, roomBefore, roomAfter) }

            Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = if (layout != null) Modifier.width(layout.width) else Modifier) {
                Text(
                    part.reading ?: " ",
                    fontFamily = font,
                    fontSize = furiganaSize,
                    lineHeight = furiganaSize * 1.15f,
                    color = colors.muted,
                    maxLines = 1,
                    softWrap = false,
                    modifier = Modifier.wrapContentWidth(unbounded = true).then(if (layout != null) Modifier.offset(x = layout.furiganaShift) else Modifier),
                )
                // A kana-only expression can exceed the entire column with large system type.
                // Wrap it inside the same hit target; never crop the tail or create another word.
                Text(part.text, fontFamily = font, fontSize = size, lineHeight = size * 1.2f, color = colors.ink)
            }
        }
    }
}

/**
 * The width a part with furigana takes, and how far its furigana move sideways. The part keeps its own
 * width, widened for a long reading only beyond the room the furigana may run over, so that furigana
 * neither open gaps between words nor cover each other.
 */
private data class FuriganaLayout(val width: Dp, val furiganaShift: Dp) {
    companion object {
        /**
         * Japanese characters are full-width, so widths are counted in characters.
         *
         * - Parameter roomBefore: how far the furigana may run over the text before the part.
         * - Parameter roomAfter: how far they may run over the text after it.
         */
        fun of(text: String, reading: String, characterWidth: Dp, furiganaCharacterWidth: Dp, roomBefore: Dp, roomAfter: Dp): FuriganaLayout {
            val textWidth = characterWidth * text.codePointCount(0, text.length).toFloat()
            val readingWidth = furiganaCharacterWidth * reading.codePointCount(0, reading.length).toFloat()
            val width = maxOf(textWidth, readingWidth - roomBefore - roomAfter)
            val overflow = maxOf(0.dp, readingWidth - width)
            val room = roomBefore + roomAfter

            if (overflow <= 0.dp || room <= 0.dp) {
                return FuriganaLayout(width, furiganaShift = 0.dp)
            }

            // Centred, the furigana would stick out by half the overflow on each side; give each side its share of the room instead.
            val overflowBefore = overflow * (roomBefore / room)
            return FuriganaLayout(width, furiganaShift = overflow / 2 - overflowBefore)
        }
    }
}
