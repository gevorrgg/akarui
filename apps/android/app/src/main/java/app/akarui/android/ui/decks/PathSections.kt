package app.akarui.android.ui.decks

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.AnimationVector1D
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.snap
import androidx.compose.animation.core.tween
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.interaction.collectIsHoveredAsState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.KeyboardArrowRight
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.listSaver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.draw.rotate
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.akarui.android.AppState
import app.akarui.android.protocol.DeckLevel
import app.akarui.android.protocol.DeckLibrary
import app.akarui.android.ui.theme.Akarui
import kotlin.math.roundToInt

/** Only Lessons accepts this catalogue key. It is never a study script or a Cards filter. */
internal const val MY_PATH = "path"
private const val CUSTOM_SECTION = Int.MIN_VALUE
private val minimumLessonHeight = 48.dp

/**
 * Count only visible rows. Lesson keys, unlike indices, survive insertion of new lessons
 * earlier in the course. Engine section numbers are stable within each separate shelf.
 */
internal class PathSections(
    private val sections: List<DeckLevel>,
    private val choices: Map<Int, Boolean?>,
    private val inPath: Boolean = true,
) {
    val currentSection = sections.find { it.isCurrent }
    val currentId = currentSection?.decks?.find { it.isCurrent }?.id
    fun expanded(section: DeckLevel): Boolean = choices[section.level] ?: (!inPath || section.isCurrent)
    fun headerKey(section: DeckLevel) = "path-section-${section.level}"

    /** Start with context above the current lesson, before the first layout, not with a scroll effect. */
    fun initialIndex(contextRows: Int = 2): Int {
        if (!inPath) return 0
        var index = 0
        for (section in sections) {
            if (section.isCurrent) {
                if (!expanded(section)) return index
                val position = section.decks.indexOfFirst { it.isCurrent }
                return (index + 1 + position - contextRows).coerceAtLeast(0)
            }
            index += 1 + if (expanded(section)) section.decks.size else 0
        }
        return 0
    }

    /** A folded section cannot expose its old first row; restore its header instead. */
    fun restoredIndex(key: String, fallback: Int, offset: Int = 0): Int {
        // At the top of a library, a newly created My lessons section must remain visible.
        // Once the reader has moved even part of a row, preserve the exact key and offset.
        if (!inPath && fallback == 0 && offset == 0) return 0
        var index = 0
        for (section in sections) {
            if (key == headerKey(section)) return index
            val position = section.decks.indexOfFirst { it.id == key }
            if (position >= 0) return if (expanded(section)) index + 1 + position else index
            index += 1 + if (expanded(section)) section.decks.size else 0
        }
        return fallback.coerceIn(0, (index - 1).coerceAtLeast(0))
    }
}

/** Follow progress across study only if the old target was visible when leaving the viewport.
 * Search, another shelf and a manually browsed part of the course otherwise keep their own anchor. */
private fun lessonScrollSaver(path: PathSections, contextRows: Int) = listSaver<LazyListState, Any>(
    save = { list ->
        val index = list.firstVisibleItemIndex
        val visible = list.layoutInfo.visibleItemsInfo
        val key = visible.firstOrNull { it.index == index }?.key
        val following = path.currentId != null && visible.any { it.key == path.currentId }
        listOf(key as? String ?: "", index, list.firstVisibleItemScrollOffset, path.currentId.orEmpty(), following)
    },
    restore = { saved ->
        if (saved[4] == true && path.currentId != null && path.currentId != saved[3]) {
            LazyListState(path.initialIndex(contextRows))
        } else {
            val offset = saved[2] as Int
            LazyListState(path.restoredIndex(saved[0] as String, saved[1] as Int, offset), offset)
        }
    },
)

/** All five destinations have one lazy, single-depth list. No lesson details are constructed here. */
@Composable
internal fun LessonSections(state: AppState, library: DeckLibrary, open: (String) -> Unit) {
    val inPath = library.script == MY_PATH
    val sections = remember(library) {
        val personal = library.custom.orEmpty()
        val builtIn = library.levels.orEmpty()
        if (personal.isEmpty()) builtIn else listOf(DeckLevel(CUSTOM_SECTION, "My lessons", decks = personal)) + builtIn
    }
    val current = remember(sections) { sections.firstOrNull { it.isCurrent }?.level }
    var choices by rememberSaveable {
        // The first visit of a launch always shows the current lesson. Subsequent visits restore
        // even a deliberate fold of that section, rather than opening it on every recomposition.
        mutableStateOf<Map<Int, Boolean>>(if (!inPath) emptyMap() else buildMap {
            for (section in sections) {
                if (section.level != current) state.preferences.pathSectionChoice(section.level)?.let { put(section.level, it) }
            }
        })
    }
    val path = remember(sections, choices) { PathSections(sections, choices, inPath) }
    val animate = Akarui.appearance.usesAnimations
    val disclosures = remember(sections, animate) { mutableStateMapOf<Int, Animatable<Float, AnimationVector1D>>() }
    for ((level, fraction) in disclosures) key(level) {
        val opening = choices[level] == true
        // Changing direction cancels the previous target but keeps the actual on-screen height.
        LaunchedEffect(fraction, opening) {
            fraction.animateTo(if (opening) 1f else 0f, tween(220))
            disclosures.remove(level)
        }
    }
    BoxWithConstraints {
        // Estimate only preceding rows. LazyColumn still measures and lays out actual text naturally.
        val contextRows = (maxHeight.value / (3 * 84 * LocalDensity.current.fontScale)).toInt().coerceIn(0, 4)
        val saver = remember(path, contextRows) { lessonScrollSaver(path, contextRows) }
        val scroll = rememberSaveable(saver = saver) { LazyListState(path.initialIndex(contextRows)) }
        // The first insertion can also arrive while the source of a detail transition is
        // still mounted. In that case LazyColumn would pin the former first header itself,
        // bypassing the saver and pushing the newly created section above the viewport.
        val hasPersonal = library.custom.orEmpty().isNotEmpty()
        var hadPersonal by rememberSaveable { mutableStateOf(hasPersonal) }
        if (hadPersonal != hasPersonal) {
            val anchoredAtStart = scroll.firstVisibleItemIndex == 0 && scroll.firstVisibleItemScrollOffset == 0
            SideEffect {
                hadPersonal = hasPersonal
                if (hasPersonal && anchoredAtStart) scroll.requestScrollToItem(0)
            }
        }
        var previous by remember { mutableStateOf(path.currentId) }
        LaunchedEffect(path.currentId) {
            val following = previous != null && scroll.layoutInfo.visibleItemsInfo.any { it.key == previous }
            if (following && !scroll.isScrollInProgress && path.currentId != null && path.currentId != previous) {
                scroll.requestScrollToItem(path.initialIndex(contextRows))
            }
            previous = path.currentId
        }

        val listTag = if (inPath) "My Path list" else "Lessons: ${library.script}"
        // A LazyColumn tries to fill the viewport even when every child is zero pixels tall.
        // Bound the moving prefix, not the course: the full lazy range returns once it is open.
        val viewportRows = (maxHeight / minimumLessonHeight).toInt() + 1
        DeckColumn(scroll, Modifier.testTag(listTag), rowSpacing = 0.dp) {
            for ((index, section) in sections.withIndex()) {
                val expanded = path.expanded(section)
                val disclosure = disclosures[section.level]
                item(key = path.headerKey(section), contentType = "section") {
                    SectionHeading(section, expanded, index == 0) {
                        val opening = !(choices[section.level] ?: expanded)
                        if (animate && section.level !in disclosures) {
                            disclosures[section.level] = Animatable(if (opening) 0f else 1f)
                        }
                        if (inPath) state.preferences.setPathSectionChoice(section.level, opening)
                        choices = choices + (section.level to opening)
                    }
                }
                val rows = when {
                    disclosure != null -> section.decks.take(viewportRows)
                    expanded -> section.decks
                    else -> continue
                }
                itemsIndexed(rows, key = { _, deck -> deck.id }, contentType = { _, _ -> "lesson" }) { position, deck ->
                    val reveal = if (disclosure == null) Modifier else Modifier.revealLesson(position, rows.size, disclosure)
                    Column(reveal.padding(top = 2.dp).heightIn(min = minimumLessonHeight)) {
                        if (inPath) deck.topicHeading?.let { TopicHeading(it, first = position == 0) }
                        DeckRow(state, deck, showsLevel = false, open = open, inPath = inPath)
                    }
                }
            }
        }
    }
}

/**
 * Reveal a single moving edge across independently keyed lazy items. Clip the actual measured
 * row (including its topic and spacing), never its text layout. Only measurement reads frames.
 */
private fun Modifier.revealLesson(
    position: Int,
    count: Int,
    disclosure: Animatable<Float, AnimationVector1D>,
): Modifier = clipToBounds().layout { measurable, constraints ->
    val row = measurable.measure(constraints)
    val fraction = (disclosure.value * count - position).coerceIn(0f, 1f)
    val visibleHeight = (row.height * fraction).roundToInt()
    layout(row.width, visibleHeight) {
        if (visibleHeight > 0) row.placeRelative(0, 0)
    }
}

/**
 * Share the lazy-list slot with the first lesson so a caption never changes a scroll
 * address. This is a sibling of the tappable row, outside its background and gestures.
 */
@Composable
private fun TopicHeading(title: String, first: Boolean) {
    Text(
        title,
        modifier = Modifier.padding(start = 14.dp, end = 14.dp, top = if (first) 10.dp else 20.dp, bottom = 6.dp)
            .semantics { heading() },
        fontWeight = FontWeight.SemiBold,
        fontSize = 14.sp,
        color = Akarui.colors.ink,
    )
}

/** A hover changes only foreground contrast. Keyboard focus remains distinct from hover and selection. */
@Composable
private fun SectionHeading(section: DeckLevel, expanded: Boolean, first: Boolean, toggle: () -> Unit) {
    val colors = Akarui.colors
    val interactions = remember { MutableInteractionSource() }
    val focused by interactions.collectIsFocusedAsState()
    val hovered by interactions.collectIsHoveredAsState()
    val direction = if (LocalLayoutDirection.current == LayoutDirection.Rtl) -1 else 1
    val rotation by animateFloatAsState(
        if (expanded) 90f * direction else 0f,
        if (Akarui.appearance.usesAnimations) tween(150) else snap(),
        label = "section disclosure",
    )
    val outline = if (focused) Modifier.border(1.dp, colors.accent, RoundedCornerShape(8.dp)) else Modifier
    Row(
        modifier = Modifier.fillMaxWidth().padding(top = if (first) 0.dp else 10.dp)
            .heightIn(min = 48.dp).then(outline).testTag("Path section: ${section.level}")
            .clickable(interactionSource = interactions, indication = null, role = Role.Button,
                onClickLabel = if (expanded) "Collapse" else "Expand", onClick = toggle)
            .semantics {
                heading()
                stateDescription = if (expanded) "Expanded" else "Collapsed"
            }
            .padding(horizontal = 4.dp, vertical = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(Icons.AutoMirrored.Outlined.KeyboardArrowRight, contentDescription = null,
            tint = if (hovered) colors.ink else colors.muted, modifier = Modifier.size(20.dp).rotate(rotation))
        Text(section.name, Modifier.weight(1f), color = colors.ink, fontWeight = FontWeight.SemiBold, fontSize = 15.sp)
        val count = section.progressText ?: if (section.learnedCount != null && section.totalCount != null)
            "${section.learnedCount} / ${section.totalCount}" else null
        if (!count.isNullOrBlank()) Text(count, color = colors.muted, fontSize = 14.sp)
    }
}
