package app.akarui.android.reading

import app.akarui.android.engine.EngineConnection
import app.akarui.android.protocol.StudyReadingChoice
import app.akarui.android.protocol.arguments
import kotlinx.serialization.json.JsonObject

/** A concrete match in a short, unopened text. Do not suggest an unrelated random title. */
internal data class StudyReading(val text: ReadingTextSummary, val matches: List<String>)

/** Keep pack order through both filters so the engine's index refers to the right local text. */
internal suspend fun matchReading(
    texts: List<ReadingTextSummary>,
    history: ReadingHistory.Snapshot,
    studied: List<String>,
    reader: ReaderProfile,
    fetchProfiles: suspend (List<Int>) -> Map<Int, ReadingLibrary.TextProfile>,
    select: suspend (JsonObject) -> StudyReadingChoice,
): StudyReading? {
    val unopened = texts.filterNot { it.uid in history.byUid }
    if (unopened.isEmpty() || studied.isEmpty()) return null
    val profiles = fetchProfiles(unopened.map { it.id })
    val candidates = unopened.filter { it.id in profiles }
    if (candidates.isEmpty()) return null
    val request = arguments(
        "studied" to studied,
        "excerpts" to candidates.map { it.excerpt },
        "kanjiShares" to candidates.map { QuickReading.kanjiShare(profiles.getValue(it.id), reader).first },
    )
    val choice = select(request)
    return candidates.getOrNull(choice.index)?.let { StudyReading(it, choice.matches) }
}

/** Loading large bodies belongs to the reader, not a study summary. */
internal suspend fun ReadingState.suggestReading(engine: EngineConnection, symbols: List<String>, words: List<String>): StudyReading? {
    val pack = library ?: return null
    val target = QuickReading.learnerLevel(profile.strongKanjiCount)
    val texts = pack.candidates(
        levels = setOf(target, ReadingLevel.fromStep(target.step - 1), ReadingLevel.Beginner),
        minutes = 1..5, category = null, script = ReadingScript.Any,
        targetDifficulty = QuickReading.targetDifficulty(target), limit = 60,
    )
    return matchReading(
        texts, historySnapshot, words + symbols, profile,
        fetchProfiles = { pack.profiles(it, withVocabulary = false) },
        select = { engine.send("reading.suggest", it, StudyReadingChoice.serializer()) },
    )
}
