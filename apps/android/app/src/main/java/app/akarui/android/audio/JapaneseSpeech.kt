package app.akarui.android.audio

import android.content.Context
import android.speech.tts.TextToSpeech
import android.speech.tts.Voice
import java.util.Locale
import java.util.concurrent.ConcurrentHashMap

/**
 * Japanese pronunciation. The app carries two natural voices of its own ([RecordedSpeech]): the one
 * chosen in the settings says every phrase it has recorded, and the phone's own speech engine (Google's, Samsung's…) says the
 * rest, offline once its Japanese voice is downloaded. A phone voice chosen in the settings says
 * everything. Speed and repetitions follow the settings.
 */
class JapaneseSpeech(context: Context) {
    private val bundledVoices = RECORDED_VOICES.filter { voice -> RecordedSpeech.isBundled(context.applicationContext, voice) }

    /** By voice. Read on a thread of their own: packet tables and indexes take a moment, which the launch need not wait for. */
    private val recordedVoices = ConcurrentHashMap<String, RecordedSpeech>()

    init {
        Thread({
            for (voice in bundledVoices) {
                RecordedSpeech.open(context.applicationContext, voice)?.let { recordedVoices[voice] = it }
            }
        }, "akarui-speech-open").start()
    }

    private var isReady = false
    private val engine: TextToSpeech = TextToSpeech(context.applicationContext) { status ->
        isReady = status == TextToSpeech.SUCCESS && useJapanese()
    }

    /** Whether the app's own voices are in it. */
    val hasRecordedVoice: Boolean
        get() = bundledVoices.isNotEmpty()

    /** Whether a Japanese voice can be used; without one, speaker buttons are not offered. */
    val isAvailable: Boolean
        get() = hasRecordedVoice || isReady

    /** The Japanese voices on this phone, by name, for the voice setting. */
    val voiceNames: List<String>
        get() = japaneseVoices().map { it.name }.sorted()

    private fun useJapanese(): Boolean {
        val result = engine.setLanguage(Locale.JAPAN)
        val isMissing = result == TextToSpeech.LANG_MISSING_DATA || result == TextToSpeech.LANG_NOT_SUPPORTED

        return !isMissing
    }

    private fun japaneseVoices(): List<Voice> {
        val voices = runCatching { engine.voices }.getOrNull() ?: return emptyList()

        return voices.filter { voice ->
            val isJapanese = voice.locale.language == Locale.JAPANESE.language
            val worksOffline = !voice.isNetworkConnectionRequired

            isJapanese && worksOffline
        }
    }

    /**
     * Says the text, a number of times with a short pause between, replacing whatever was playing.
     *
     * @param recordedVoice which of the app's own voices speaks, "female" or "male"
     * @param voiceName a voice of the phone that speaks instead, or empty
     */
    fun speak(text: String, speed: Double, repetitions: Int, recordedVoice: String, voiceName: String = "") {
        if (text.isBlank()) {
            return
        }

        val usesRecordedVoice = voiceName.isEmpty() || !isReady || japaneseVoices().none { it.name == voiceName }
        stopRecordedVoices()

        if (usesRecordedVoice && recordedVoices[recordedVoice]?.say(text, speed, repetitions, PAUSE_BETWEEN_REPETITIONS_MS) == true) {
            engine.stop()
            return
        }

        if (!isReady) {
            return
        }

        chooseVoice(voiceName)
        engine.setSpeechRate(speed.toFloat())
        val reading = readingOfSpeech(text)
        engine.speak(reading, TextToSpeech.QUEUE_FLUSH, null, "akarui-0")

        for (repetition in 1 until repetitions) {
            engine.playSilentUtterance(PAUSE_BETWEEN_REPETITIONS_MS, TextToSpeech.QUEUE_ADD, "akarui-pause-$repetition")
            engine.speak(reading, TextToSpeech.QUEUE_ADD, null, "akarui-$repetition")
        }
    }

    private fun chooseVoice(voiceName: String) {
        if (voiceName.isEmpty()) {
            return
        }

        val chosenVoice = japaneseVoices().firstOrNull { it.name == voiceName }

        if (chosenVoice != null) {
            engine.voice = chosenVoice
        }
    }

    private fun stopRecordedVoices() = recordedVoices.values.forEach(RecordedSpeech::stop)

    fun stop() {
        stopRecordedVoices()
        engine.stop()
    }

    fun close() {
        engine.shutdown()
    }

    private companion object {
        /** The voices of the setting "sound.voice". */
        val RECORDED_VOICES = listOf("female", "male")
        const val PAUSE_BETWEEN_REPETITIONS_MS = 450L
    }
}
