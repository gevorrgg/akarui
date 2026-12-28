package app.akarui.android.protocol

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

/** A shortcut to one kind of practice. Availability depends on the learner and this device. */
@Serializable
data class Practice(val id: String, val name: String, val available: Boolean)

@Serializable
data class PracticeLibrary(val pinned: List<Practice>, val choices: List<Practice>, val defaults: List<Practice> = pinned)

@Serializable
data class WordKanji(val symbol: String, val meaning: String)

@Serializable
data class PracticeWords(val words: List<String>)

/** Index into the exact batch of unopened excerpts sent to reading.suggest, or -1. */
@Serializable
internal data class StudyReadingChoice(val index: Int, val matches: List<String>)

/** Keep each column of the comparison in the order returned by the engine. */
@Serializable
data class ConfusedPair(val symbols: List<String>, val count: Int, val labels: List<String>, val sounds: List<String>)

/** A snapshot of the exact Cards shelf, including the current search. */
@Serializable
data class CardShelf(val script: String, val level: Int, val filter: String, val search: String, val savedOnly: Boolean = false) {
    fun request(): JsonObject = arguments("script" to script, "level" to level, "filter" to filter, "search" to search, "savedOnly" to savedOnly)

    fun exam(mode: String, questionCount: Int): JsonObject =
        JsonObject(request() + arguments("mode" to mode, "questionCount" to questionCount))
}

@Serializable
data class ExamMode(val value: String, val label: String, val count: Int)

@Serializable
data class ExamOptions(val category: String, val count: Int, val modes: List<ExamMode>, val mode: String, val questionCount: Int)

/** The same record appears in Progress and, with its breakdown and mistakes, on the results page. */
@Serializable
data class ExamRecord(
    val date: String,
    val category: String,
    val mode: String,
    val questionCount: Int,
    val rightCount: Int,
    val scoreText: String,
    val changeText: String = "",
    val skills: List<ExamSkill> = emptyList(),
    val mistakes: List<ExamMistake> = emptyList(),
)

@Serializable
data class ExamSkill(val name: String, val scoreText: String)

@Serializable
data class ExamMistake(val symbol: String, val answer: String, val correct: String, val wordId: String? = null)
