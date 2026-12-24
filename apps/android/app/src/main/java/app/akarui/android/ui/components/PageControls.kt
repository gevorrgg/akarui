package app.akarui.android.ui.components

import androidx.activity.compose.BackHandler
import androidx.compose.animation.core.animateDpAsState
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.isImeVisible
import androidx.compose.animation.core.spring
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBack
import androidx.compose.material.icons.outlined.ArrowDropDown
import androidx.compose.material.icons.outlined.Cancel
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.CompositingStrategy
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.protocol.Choice
import app.akarui.android.ui.theme.Akarui

/**
 * A page shown over Learn on a phone (Reading, Exercises), which closes back to it: its title line
 * shows a way back. Null elsewhere.
 */
val LocalCloseToLearn = compositionLocalOf<(() -> Unit)?> { null }

/** The back arrow of a page shown over Learn; nothing elsewhere. */
@Composable
fun BackToLearnButton() {
    val close = LocalCloseToLearn.current ?: return
    IconButton(onClick = close) {
        Icon(Icons.AutoMirrored.Outlined.ArrowBack, contentDescription = "Back to Learn", tint = Akarui.colors.ink)
    }
}

/**
 * The page's title, with a magnifying glass at the end of the line that grows into a search field
 * when tapped, and shrinks back when the field loses focus (a tap elsewhere, scrolling, the
 * keyboard's search key). A search still typed in keeps filtering, and the glass is then tinted.
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun SearchTitleLine(
    title: String,
    query: String,
    onQueryChange: (String) -> Unit,
    prompt: String,
    modifier: Modifier = Modifier,
    actions: @Composable RowScope.() -> Unit = {},
) {
    val colors = Akarui.colors
    var isOpen by remember { mutableStateOf(false) }
    var hadFocus by remember { mutableStateOf(false) }
    val focus = remember { FocusRequester() }
    val focusManager = LocalFocusManager.current

    BoxWithConstraints(modifier.fillMaxWidth().padding(start = 16.dp, end = 12.dp, top = 8.dp, bottom = 4.dp)) {
        // The field takes what the line leaves beside the title, up to its usual width.
        val openWidth = (maxWidth - 150.dp).coerceIn(160.dp, 280.dp)
        val width by animateDpAsState(if (isOpen) openWidth else 40.dp, spring(dampingRatio = 0.9f, stiffness = 500f), label = "search")

        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            BackToLearnButton()
            Text(title, Modifier.weight(1f), fontSize = 28.sp, fontWeight = FontWeight.Bold, color = colors.ink, maxLines = 1)

            Row(
                Modifier
                    .width(width)
                    .height(40.dp)
                    .clip(CircleShape)
                    .background(colors.surface, CircleShape)
                    .border(1.dp, colors.ghost, CircleShape)
                    .clickable(enabled = !isOpen) { isOpen = true }
                    .semantics {
                        if (!isOpen) {
                            role = Role.Button
                            contentDescription = "Search"
                            if (query.isNotEmpty()) stateDescription = "Searching $query"
                        }
                    },
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Box(Modifier.size(40.dp), contentAlignment = Alignment.Center) {
                    Icon(
                        Icons.Outlined.Search,
                        contentDescription = null,
                        tint = when {
                            isOpen -> colors.muted
                            query.isNotEmpty() -> colors.accent
                            else -> colors.ink
                        },
                        modifier = Modifier.size(20.dp),
                    )
                }

                if (isOpen) {
                    Box(Modifier.weight(1f)) {
                        if (query.isEmpty()) Text(prompt, color = colors.muted, fontSize = 15.sp, maxLines = 1)
                        BasicTextField(
                            value = query,
                            onValueChange = onQueryChange,
                            singleLine = true,
                            textStyle = TextStyle(color = colors.ink, fontSize = 15.sp),
                            cursorBrush = SolidColor(colors.accent),
                            keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
                            keyboardActions = KeyboardActions(onSearch = { focusManager.clearFocus() }),
                            modifier = Modifier
                                .fillMaxWidth()
                                .focusRequester(focus)
                                // Closes once focus, had, is lost; not on the first report, before it is focused.
                                .onFocusChanged { state ->
                                    if (state.isFocused) {
                                        hadFocus = true
                                    } else if (hadFocus) {
                                        hadFocus = false
                                        isOpen = false
                                    }
                                },
                        )
                    }

                    if (query.isNotEmpty()) {
                        IconButton(onClick = {
                            onQueryChange("")
                            focusManager.clearFocus()
                        }, modifier = Modifier.size(36.dp)) {
                            Icon(Icons.Outlined.Cancel, contentDescription = "Clear the search", tint = colors.muted, modifier = Modifier.size(18.dp))
                        }
                    }
                }
            }

            actions()
        }
    }

    // The keyboard put away (Back, or its own key) closes the field, as on the iPhone; so does Back
    // while the field is open without it.
    val isImeVisible = WindowInsets.isImeVisible
    var hadIme by remember { mutableStateOf(false) }
    LaunchedEffect(isImeVisible) {
        if (isImeVisible) {
            hadIme = true
        } else if (hadIme) {
            hadIme = false
            focusManager.clearFocus()
            isOpen = false
        }
    }
    BackHandler(enabled = isOpen) {
        focusManager.clearFocus()
        isOpen = false
    }

    LaunchedEffect(isOpen) {
        if (isOpen) {
            // Once the field has mostly grown, so the caret does not jump in while it moves.
            kotlinx.coroutines.delay(180)
            runCatching { focus.requestFocus() }
        }
    }
}

/** Scrolling a page puts the keyboard away, and with it an open search, as a tap elsewhere does. */
@Composable
fun rememberClearsFocusOnScroll(): NestedScrollConnection {
    val focusManager = LocalFocusManager.current
    return remember(focusManager) {
        object : NestedScrollConnection {
            override fun onPreScroll(available: Offset, source: NestedScrollSource): Offset {
                if (source == NestedScrollSource.UserInput && available.y != 0f) focusManager.clearFocus()
                return Offset.Zero
            }
        }
    }
}

/**
 * One of the choices of a page as a small chip with a menu: its name is the choice made. On a phone
 * three of them take one short line where rows of segments took the room of the cards.
 */
@Composable
fun ChoiceMenu(choices: List<Choice>, chosenValue: String, label: String, choose: (String) -> Unit, isEnabled: Boolean = true) {
    val colors = Akarui.colors
    var isOpen by remember { mutableStateOf(false) }
    val chosenLabel = choices.firstOrNull { it.valueText == chosenValue }?.label ?: chosenValue

    Box {
        Row(
            Modifier
                .height(34.dp)
                .clip(CircleShape)
                .background(if (isEnabled) colors.accentSoft else colors.ghost, CircleShape)
                .clickable(enabled = isEnabled) { isOpen = true }
                .padding(start = 14.dp, end = 8.dp)
                .semantics {
                    role = Role.DropdownList
                    contentDescription = label
                    stateDescription = chosenLabel
                },
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Text(chosenLabel, color = if (isEnabled) colors.accent else colors.muted, fontSize = 14.sp, fontWeight = FontWeight.SemiBold, maxLines = 1)
            Icon(Icons.Outlined.ArrowDropDown, contentDescription = null, tint = colors.muted, modifier = Modifier.size(20.dp))
        }

        DropdownMenu(expanded = isOpen, onDismissRequest = { isOpen = false }) {
            for (choice in choices) {
                val isChosen = choice.valueText == chosenValue
                DropdownMenuItem(
                    text = { Text(choice.label, fontWeight = if (isChosen) FontWeight.SemiBold else FontWeight.Normal) },
                    leadingIcon = {
                        Box(Modifier.size(20.dp)) {
                            if (isChosen) Icon(Icons.Outlined.Check, contentDescription = "Chosen", tint = colors.accent)
                        }
                    },
                    onClick = {
                        isOpen = false
                        if (!isChosen) choose(choice.valueText)
                    },
                )
            }
        }
    }
}

/**
 * The top of a scrolling list fades out under the controls above it, as on the Mac and iPhone,
 * instead of being cut off at a hard edge.
 */
fun Modifier.fadingTopEdge(height: Dp = 18.dp): Modifier = this
    .graphicsLayer { compositingStrategy = CompositingStrategy.Offscreen }
    .drawWithContent {
        drawContent()
        val fade = height.toPx()
        drawRect(
            brush = Brush.verticalGradient(0f to Color.Transparent, 1f to Color.Black, startY = 0f, endY = fade),
            size = androidx.compose.ui.geometry.Size(size.width, fade),
            blendMode = BlendMode.DstIn,
        )
    }
