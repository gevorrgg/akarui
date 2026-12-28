package app.akarui.android.protocol

import kotlinx.serialization.Serializable

/** Opaque engine identity. A spelling alone cannot distinguish a word from a character. */
@Serializable
data class MarkState(val id: String, val difficult: Boolean, val saved: Boolean)

@Serializable
internal data class MarkLookup(val mark: MarkState? = null)

/** Multiple answers are identified only after the engine has checked the exercise. */
@Serializable
data class MarkedTarget(val text: String, val mark: MarkState)

@Serializable
data class CollectionEntry(
    val text: String,
    val reading: String,
    val meaning: String,
    val mark: MarkState,
    val missText: String = "",
    val strength: Double = 0.0,
    val isIntroduced: Boolean = false,
)

/** [quickId] selects the whole filtered collection, not just this page of results. */
@Serializable
internal data class CollectionPage(
    val entries: List<CollectionEntry>,
    val total: Int,
    val emptyText: String = "",
    val quickId: String? = null,
)
