package app.akarui.android.audio

private const val SPELLING_MARK = "|"

/**
 * The engine names a word it wants said by its reading and its spelling, "かみ|神", because words read
 * alike may differ in pitch (engine/core/speech.ts). A voice of the phone is given only the reading.
 */
fun readingOfSpeech(speech: String): String = speech.substringBefore(SPELLING_MARK)
