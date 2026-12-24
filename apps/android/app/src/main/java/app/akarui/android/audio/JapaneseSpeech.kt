package app.akarui.android.audio

import android.content.Context
import android.speech.tts.TextToSpeech
import android.speech.tts.Voice
import java.util.Locale

/**
 * Japanese pronunciation. The app carries its own natural voice ([RecordedSpeech]): the default voice
 * says every phrase it has recorded, and the phone's own speech engine (Google's, Samsung's…) says the
 * rest, offline once its Japanese voice is downloaded. A phone voice chosen in the settings says
 * everything. Speed and repetitions follow the settings.
 */
class JapaneseSpeech(context: Context) {
    /** Read on a thread of its own: its packet table and index take a moment, which the launch need not wait for. */
    @Volatile private var recorded: RecordedSpeech? = null
    private val hasPack = RecordedSpeech.isBundled(context.applicationContext)

    init {
        if (hasPack) Thread({ recorded = RecordedSpeech.open(context.applicationContext) }, "akarui-speech-open").start()
    }
    private var isReady = false
    private val engine: TextToSpeech = TextToSpeech(context.applicationContext) { status ->
        isReady = status == TextToSpeech.SUCCESS && useJapanese()
    }

    /** Whether the app's own voice is in it. */
    val hasRecordedVoice: Boolean
        get() = hasPack

    /** Whether a Japanese voice can be used; without one, speaker buttons are not offered. */
    val isAvailable: Boolean
        get() = hasPack || isReady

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

    /** Says the text, a number of times with a short pause between, replacing whatever was playing. */
    fun speak(text: String, speed: Double, repetitions: Int, voiceName: String = "") {
        if (text.isBlank()) {
            return
        }

        val usesRecordedVoice = voiceName.isEmpty() || !isReady || japaneseVoices().none { it.name == voiceName }
        if (usesRecordedVoice && recorded?.say(text, speed, repetitions, PAUSE_BETWEEN_REPETITIONS_MS) == true) {
            engine.stop()
            return
        }

        if (!isReady) {
            return
        }

        recorded?.stop()
        chooseVoice(voiceName)
        engine.setSpeechRate(speed.toFloat())
        engine.speak(text, TextToSpeech.QUEUE_FLUSH, null, "akarui-0")

        for (repetition in 1 until repetitions) {
            engine.playSilentUtterance(PAUSE_BETWEEN_REPETITIONS_MS, TextToSpeech.QUEUE_ADD, "akarui-pause-$repetition")
            engine.speak(text, TextToSpeech.QUEUE_ADD, null, "akarui-$repetition")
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

    fun stop() {
        recorded?.stop()
        engine.stop()
    }

    fun close() {
        engine.shutdown()
    }

    private companion object {
        const val PAUSE_BETWEEN_REPETITIONS_MS = 450L
    }
}
