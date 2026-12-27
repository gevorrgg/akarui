package app.akarui.android.ui.components

import androidx.activity.compose.BackHandler
import androidx.compose.animation.*
import androidx.compose.animation.core.tween
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Cancel
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.layout.SubcomposeLayout
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.platform.LocalSoftwareKeyboardController
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.ui.theme.Akarui

/** Filtering belongs to the page. Opening, focusing and sizing the field belong to its header. */
internal data class HeaderSearch(
    val query: String,
    val change: (String) -> Unit,
    val prompt: String,
    val label: String = "Search",
)

/**
 * Place the title on the content centre line, not halfway between two unequal groups of actions.
 * Each group learns how much room it has from the real title. At large font sizes, give the title
 * its own line if even the closed controls cannot fit. The geometry never becomes a page-load key.
 */
@Composable
internal fun PageHeader(
    title: String,
    search: HeaderSearch? = null,
    leading: @Composable (available: Dp) -> Unit = { BackToLearnButton() },
    actions: @Composable RowScope.() -> Unit = {},
) {
    var open by rememberSaveable { mutableStateOf(false) }
    val focusManager = LocalFocusManager.current
    fun close() {
        open = false
        focusManager.clearFocus()
    }
    BackHandler(enabled = open, onBack = ::close)
    val motion = Akarui.appearance.usesAnimations

    SubcomposeLayout(Modifier.fillMaxWidth().testTag("$title header").padding(horizontal = 12.dp, vertical = 6.dp)) { constraints ->
        val loose = constraints.copy(minWidth = 0, minHeight = 0)
        val width = constraints.maxWidth
        val label = subcompose("title") {
            Text(
                title,
                Modifier.semantics { heading() },
                style = MaterialTheme.typography.headlineMedium,
                fontSize = 28.sp,
                fontWeight = FontWeight.Bold,
                textAlign = TextAlign.Center,
                color = Akarui.colors.ink,
            )
        }.single().measure(loose)
        val side = ((width - label.width) / 2 - 8.dp.roundToPx()).coerceAtLeast(0)
        val start = subcompose("leading") { Box { leading(side.toDp()) } }.single().measure(loose)
        val end = subcompose("actions") { Row(content = actions) }.single().measure(loose)
        val closedWidth = if (search == null) 0 else 48.dp.roundToPx()
        val separateTitle = maxOf(start.width, end.width + closedWidth) > side
        val available = (if (separateTitle) width - start.width else side) - end.width
        val inline = available >= (96.dp.roundToPx() + 60.sp.roundToPx())
        val glass = if (search != null && (!open || !inline)) {
            subcompose("glass") { SearchButton(search) { if (open) close() else open = true } }.single().measure(loose)
        } else null

        // The field has one stable slot. Only its constraints and placement change on resize,
        // so moving between the title line and a second line does not reset input or focus.
        val field = if (search != null) {
            val fieldWidth = if (inline) minOf(360.dp.roundToPx(), available) else width
            val shortPrompt = fieldWidth < (80.dp.roundToPx() + 200.sp.roundToPx())
            subcompose("search") {
                AnimatedVisibility(
                    visible = open,
                    enter = if (motion) expandHorizontally(tween(150), expandFrom = Alignment.End) + fadeIn(tween(120)) else EnterTransition.None,
                    exit = if (motion) shrinkHorizontally(tween(120), shrinkTowards = Alignment.End) + fadeOut(tween(90)) else ExitTransition.None,
                ) {
                    SearchField(search, shortPrompt, ::close)
                }
            }.singleOrNull()?.measure(loose.copy(maxWidth = fieldWidth))
        } else null

        val titleHeight = if (separateTitle) label.height else 0
        val baseline = if (search != null && inline) 56.dp.roundToPx() else 48.dp.roundToPx()
        val lineHeight = maxOf(
            baseline, start.height, end.height, if (separateTitle) 0 else label.height,
            if (inline) field?.height ?: 0 else 0,
        )
        val lowerHeight = if (inline) 0 else field?.height ?: 0
        layout(width, titleHeight + lineHeight + lowerHeight) {
            fun centred(height: Int) = titleHeight + (lineHeight - height) / 2
            label.placeRelative((width - label.width) / 2, if (separateTitle) 0 else centred(label.height))
            start.placeRelative(0, centred(start.height))
            end.placeRelative(width - end.width, centred(end.height))
            glass?.placeRelative(width - end.width - glass.width, centred(glass.height))
            field?.placeRelative(if (inline) width - end.width - field.width else 0, if (inline) centred(field.height) else titleHeight + lineHeight)
        }
    }
}

@Composable
private fun SearchButton(search: HeaderSearch, toggle: () -> Unit) {
    IconButton(
        onClick = toggle,
        modifier = Modifier.size(48.dp).semantics {
            if (search.query.isNotEmpty()) stateDescription = "Searching ${search.query}"
        },
    ) {
        val tint = if (search.query.isEmpty()) Akarui.colors.ink else Akarui.colors.accent
        Icon(Icons.Outlined.Search, contentDescription = search.label, tint = tint)
    }
}

/** Closing the keyboard need not clear a filter. The explicit clear action does both. */
@Composable
private fun SearchField(search: HeaderSearch, shortPrompt: Boolean, close: () -> Unit) {
    val focus = remember { FocusRequester() }
    val keyboard = LocalSoftwareKeyboardController.current
    var hadFocus by remember { mutableStateOf(false) }
    // The header is subcomposed during layout. Waiting for the next layout to echo a
    // String back to the IME can put the caret before the first letter. Keep selection
    // and composing text here, and publish only the filter to the surrounding page.
    var input by rememberSaveable(stateSaver = TextFieldValue.Saver) {
        mutableStateOf(TextFieldValue(search.query, TextRange(search.query.length)))
    }
    OutlinedTextField(
        value = input,
        onValueChange = { updated ->
            val changed = updated.text != input.text
            input = updated
            if (changed) search.change(updated.text)
        },
        modifier = Modifier.fillMaxWidth().focusRequester(focus).onFocusChanged {
            if (it.isFocused) hadFocus = true else if (hadFocus) close()
        },
        placeholder = { Text(if (shortPrompt) "Search" else search.prompt, maxLines = 1) },
        leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) },
        trailingIcon = if (search.query.isEmpty()) null else {
            {
                IconButton(onClick = {
                    input = TextFieldValue()
                    search.change("")
                    close()
                }) {
                    Icon(Icons.Outlined.Cancel, contentDescription = "Clear the search")
                }
            }
        },
        singleLine = true,
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
        keyboardActions = KeyboardActions(onSearch = {
            keyboard?.hide()
            close()
        }),
        shape = CircleShape,
    )
    LaunchedEffect(Unit) { focus.requestFocus() }
}
