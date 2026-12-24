package app.akarui.android.ui.components

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.ui.theme.Akarui
import app.akarui.android.ui.theme.Radius

/** A scrolling page whose content stays at a readable width on tablets. */
@Composable
fun Page(maximumWidth: Dp = 680.dp, content: @Composable ColumnScope.() -> Unit) {
    // What scrolls up fades out under the page's bar (within the page's top margin, so nothing at rest).
    Box(Modifier.fillMaxSize().fadingTopEdge(16.dp).verticalScroll(rememberScrollState()), contentAlignment = Alignment.TopCenter) {
        Column(
            modifier = Modifier.widthIn(max = maximumWidth).fillMaxWidth().padding(horizontal = 20.dp, vertical = 20.dp),
            verticalArrangement = Arrangement.spacedBy(Akarui.appearance.gap),
            content = content,
        )
    }
}

/**
 * A list at a readable width: on a phone the page's margin, on a tablet or an open foldable the list
 * is centred, at most [maximumWidth] wide, as the Mac's pages are.
 */
@Composable
fun readableListPadding(maximumWidth: Dp = 820.dp, margin: Dp = 16.dp, top: Dp = 12.dp, bottom: Dp = 24.dp): PaddingValues {
    val screenWidth = androidx.compose.ui.platform.LocalWindowInfo.current.containerSize.width
    val density = androidx.compose.ui.platform.LocalDensity.current
    val width = with(density) { screenWidth.toDp() }
    val side = maxOf(margin, (width - 80.dp - maximumWidth) / 2)
    return PaddingValues(start = side, end = side, top = top, bottom = bottom)
}

/** A page's bar: its name at the start and its actions at the end, on the page's own colour. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PageTopBar(title: String, actions: @Composable RowScope.() -> Unit = {}) {
    TopAppBar(
        title = { Text(title, fontWeight = FontWeight.SemiBold) },
        // A page shown over Learn on a phone goes back to it from here.
        navigationIcon = { BackToLearnButton() },
        actions = actions,
        colors = TopAppBarDefaults.topAppBarColors(
            containerColor = Akarui.colors.page,
            titleContentColor = Akarui.colors.ink,
            actionIconContentColor = Akarui.colors.ink,
        ),
        windowInsets = WindowInsets(0),
    )
}

/** "312 of 2,136 learned", as Cards and Decks count it. Nothing when the counts are not known. */
@Composable
fun LearnedCountLine(learned: Int?, total: Int?, modifier: Modifier = Modifier) {
    if (learned == null || total == null) return
    MutedText("%,d of %,d learned".format(learned, total), modifier, fontSize = 13.sp)
}

@Composable
fun CenteredMessage(text: String) {
    Box(Modifier.fillMaxSize().padding(32.dp), contentAlignment = Alignment.Center) {
        MutedText(text, textAlign = TextAlign.Center)
    }
}

@Composable
fun Heading(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier = modifier, fontSize = 18.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink)
}

@Composable
fun Title(text: String, modifier: Modifier = Modifier, textAlign: TextAlign? = null) {
    Text(text, modifier = modifier, fontSize = 22.sp, fontWeight = FontWeight.SemiBold, color = Akarui.colors.ink, textAlign = textAlign)
}

@Composable
fun MutedText(text: String, modifier: Modifier = Modifier, fontSize: TextUnit = 14.sp, textAlign: TextAlign? = null) {
    Text(text, modifier = modifier, fontSize = fontSize, color = Akarui.colors.muted, textAlign = textAlign)
}

/** Japanese text in the learner's chosen typeface. */
@Composable
fun JapaneseText(text: String, fontSize: TextUnit, modifier: Modifier = Modifier, color: androidx.compose.ui.graphics.Color = Akarui.colors.ink) {
    Text(
        text = text,
        modifier = modifier,
        style = TextStyle(fontFamily = Akarui.appearance.characterFont, fontSize = fontSize, color = color, textAlign = TextAlign.Center),
    )
}

@Composable
fun PrimaryButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true) {
    Button(
        onClick = onClick,
        modifier = modifier,
        enabled = enabled,
        shape = RoundedCornerShape(50),
        contentPadding = PaddingValues(horizontal = 28.dp, vertical = 14.dp),
        colors = ButtonDefaults.buttonColors(containerColor = Akarui.colors.accent, contentColor = Akarui.colors.onAccent),
    ) {
        Text(text, fontWeight = FontWeight.SemiBold)
    }
}

@Composable
fun QuietButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true) {
    OutlinedButton(
        onClick = onClick,
        modifier = modifier,
        enabled = enabled,
        shape = RoundedCornerShape(50),
        border = BorderStroke(1.dp, Akarui.colors.ghost),
        contentPadding = PaddingValues(horizontal = 22.dp, vertical = 12.dp),
        colors = ButtonDefaults.outlinedButtonColors(contentColor = Akarui.colors.ink),
    ) {
        Text(text)
    }
}

@Composable
fun LinkButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier) {
    TextButton(onClick = onClick, modifier = modifier) {
        Text(text, color = Akarui.colors.accent)
    }
}

/** A quiet raised area: the palette's surface colour with a hairline edge, no shadow. */
@Composable
fun SurfaceBox(
    modifier: Modifier = Modifier,
    radius: Dp = Radius.option,
    padding: Dp = 16.dp,
    content: @Composable ColumnScope.() -> Unit,
) {
    val shape = RoundedCornerShape(radius)

    Column(
        modifier = modifier
            .background(Akarui.colors.surface, shape)
            .border(1.dp, Akarui.colors.ghost, shape)
            .padding(padding),
        verticalArrangement = Arrangement.spacedBy(8.dp),
        content = content,
    )
}

@Composable
fun Divider() {
    Box(Modifier.padding(vertical = 4.dp).fillMaxWidth().height(1.dp).background(Akarui.colors.ghost))
}
