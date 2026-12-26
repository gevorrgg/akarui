package app.akarui.android.ui.session.questions

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Answers
import app.akarui.android.protocol.FuriganaSegment
import app.akarui.android.protocol.Question
import app.akarui.android.ui.components.Furigana
import app.akarui.android.ui.components.FuriganaMarkup
import app.akarui.android.ui.components.JapaneseText
import app.akarui.android.ui.components.LinkButton
import app.akarui.android.ui.components.MutedText
import app.akarui.android.ui.components.PrimaryButton
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** A tile to tap in the board questions: quiet, rounded, and clear about its state. */
@Composable
private fun BoardTile(
    modifier: Modifier = Modifier,
    isChosen: Boolean = false,
    isDone: Boolean = false,
    isWrong: Boolean = false,
    isRight: Boolean = false,
    hideResult: Boolean = false,
    enabled: Boolean = true,
    onClick: () -> Unit,
    content: @Composable () -> Unit,
) {
    val colors = Akarui.colors
    val shape = RoundedCornerShape(Radius.control)
    val (background, edge) = when {
        isDone && hideResult -> colors.ghost to colors.ghost
        isWrong -> colors.missedSoft to colors.missed
        isDone || isRight -> colors.goodSoft to colors.good
        isChosen -> colors.accentSoft to colors.accent
        else -> colors.surface to colors.ghost
    }

    Box(
        modifier = modifier
            .heightIn(min = 52.dp)
            .alpha(if (isDone) 0.6f else 1f)
            .background(background, shape)
            .border(1.5.dp, edge, shape)
            .clickable(enabled = enabled && !isDone, onClick = onClick)
            .padding(horizontal = 14.dp, vertical = 10.dp),
        contentAlignment = Alignment.Center,
    ) {
        content()
    }
}

/** Match each item on the left with its partner on the right; every wrong try is remembered. */
@Composable
fun PairingView(context: QuestionContext, question: Question.Pairing) {
    val pairsById = question.pairs.associateBy { it.id }
    val matched = remember(question) { mutableStateMapOf<String, String>() }
    val isExam = context.step.isExam
    val hideResult = isExam && !context.isAnswered
    // Preserve the first wrong label, not just a flag or the eventual correct answer.
    val mistaken = remember(question) { linkedMapOf<String, String>() }
    var chosenLeft by remember(question) { mutableStateOf<String?>(null) }
    var wrongRight by remember(question) { mutableStateOf<String?>(null) }

    fun chooseRight(rightId: String) {
        val leftId = chosenLeft ?: return
        if (leftId in matched || rightId in matched.values) return
        if (leftId != rightId) {
            mistaken.putIfAbsent(leftId, pairsById.getValue(rightId).right)
            if (!isExam) {
                wrongRight = rightId
                return
            }
        }

        // Exams lock both tiles after one attempt. Never reveal a mistake by asking for a correction.
        matched[leftId] = rightId
        chosenLeft = null
        wrongRight = null
        if (matched.size == question.pairs.size) {
            context.answer(Answers.pairing(mistaken.keys, mistaken))
        }
    }

    // Equal weights fix the widths before measuring text. Both tiles grow with the taller label.
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        for ((leftId, rightId) in question.leftOrder.zip(question.rightOrder)) {
            val left = pairsById.getValue(leftId).left
            val right = pairsById.getValue(rightId).right

            Row(Modifier.fillMaxWidth().height(IntrinsicSize.Min), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                val cell = Modifier.weight(1f).fillMaxHeight()
                BoardTile(
                    cell, isChosen = chosenLeft == leftId, isDone = leftId in matched,
                    isWrong = isExam && context.isAnswered && leftId in mistaken,
                    hideResult = hideResult, enabled = !context.isAnswered,
                    onClick = { chosenLeft = leftId; wrongRight = null },
                ) {
                    if (question.leftIsMarkup) {
                        Furigana(FuriganaMarkup.parse(left), fontSize = 22.sp, showsReadings = question.showsReadings, wraps = true)
                    } else {
                        JapaneseText(left, fontSize = 26.sp)
                    }
                }

                val isWrongInExam = isExam && context.isAnswered && matched.any { (left, right) -> right == rightId && left != right }
                BoardTile(
                    cell, isDone = rightId in matched.values, isWrong = wrongRight == rightId || isWrongInExam,
                    hideResult = hideResult, enabled = !context.isAnswered, onClick = { chooseRight(rightId) },
                ) {
                    if (question.rightIsJapanese) {
                        JapaneseText(right, fontSize = 22.sp)
                    } else {
                        Text(right, color = Akarui.colors.ink, textAlign = TextAlign.Center)
                    }
                }
            }
        }
    }
}

/** Build the answer from tiles: the parts of a kanji, or the kana of a reading in order. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun TilesView(context: QuestionContext, question: Question.Tiles) {
    val placed = remember(question) { mutableStateListOf<Int>() }

    PromptView(context, question.prompt)

    // The answer so far; tapping a placed tile puts it back.
    FlowRow(Modifier.fillMaxWidth().heightIn(min = 60.dp), horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally)) {
        for (tileIndex in placed.toList()) {
            BoardTile(isChosen = true, isRight = context.isRight, enabled = !context.isAnswered, onClick = { placed.remove(tileIndex) }) {
                TileLabel(context, question, question.tiles[tileIndex])
            }
        }
    }

    // The parts of a kanji are not in the panel below, which names the kanji itself.
    val missedTheParts = question.showsComponentNames && context.isMissed

    if (missedTheParts) {
        JapaneseText(question.solution.joinToString(" + "), fontSize = 22.sp, modifier = Modifier.fillMaxWidth())
    }

    if (context.isAnswered) {
        return
    }

    FlowRow(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        question.tiles.forEachIndexed { index, tile ->
            BoardTile(isDone = index in placed, onClick = { placed.add(index) }) {
                TileLabel(context, question, tile)
            }
        }
    }

    Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
        PrimaryButton("Check", onClick = { context.answer(Answers.tiles(placed.map { question.tiles[it] })) }, enabled = placed.isNotEmpty())
    }
}

@Composable
private fun TileLabel(context: QuestionContext, question: Question.Tiles, tile: String) {
    Column(horizontalAlignment = Alignment.CenterHorizontally) {
        JapaneseText(tile, fontSize = 26.sp)

        if (question.showsComponentNames) {
            val name = context.findComponentName(tile)

            if (name.isNotEmpty()) {
                MutedText(name, fontSize = 11.sp)
            }
        }
    }
}

/** Read a short passage and find, one by one, the kanji with each meaning. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun PassageView(context: QuestionContext, question: Question.Passage) {
    val found = remember(question) { mutableStateMapOf<String, String>() }
    val currentGoal = question.goals.getOrNull(found.size)

    fun choose(letter: String) {
        val goal = currentGoal ?: return
        found[goal.symbol] = letter

        if (found.size == question.goals.size) {
            context.answer(Answers.passage(found.toMap()))
        }
    }

    if (currentGoal != null && !context.isAnswered) {
        Text("Find: ${currentGoal.meaning}", fontSize = 20.sp, color = Akarui.colors.accent, modifier = Modifier.fillMaxWidth(), textAlign = TextAlign.Center)
    }

    for (line in question.lines) {
        FlowRow(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.Center) {
            for (segment in line.segments) {
                val isTappable = segment.reading != null && !context.isAnswered

                for (letter in segment.text.codePoints().toArray().map { String(Character.toChars(it)) }) {
                    PassageLetter(letter, isTappable, isFound = letter in found.values) { choose(letter) }
                }
            }
        }

        if (context.isAnswered) {
            MutedText(line.translation, Modifier.fillMaxWidth(), textAlign = TextAlign.Center)
        }
    }
}

@Composable
private fun PassageLetter(letter: String, isTappable: Boolean, isFound: Boolean, onTap: () -> Unit) {
    val colors = Akarui.colors
    val color = if (isFound) colors.accent else colors.ink
    val underline = if (isTappable) colors.ghost else Color.Transparent

    Box(
        Modifier
            .clickable(enabled = isTappable, onClick = onTap)
            .padding(horizontal = 1.dp)
            .border(width = 0.dp, color = Color.Transparent)
            .background(Color.Transparent)
            .padding(bottom = 2.dp),
    ) {
        Text(letter, style = TextStyle(fontFamily = Akarui.appearance.characterFont, fontSize = 28.sp, color = color))
        Box(Modifier.align(Alignment.BottomCenter).fillMaxWidth().heightIn(min = 2.dp, max = 2.dp).background(underline))
    }
}
