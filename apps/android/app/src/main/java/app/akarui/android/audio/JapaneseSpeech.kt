package app.akarui.android.audio

import android.content.Context
import android.speech.tts.TextToSpeech
import android.speech.tts.Voice
import java.util.Locale

/**
 * Japanese pronunciation. The app carries its own natural voices ([RecordedSpeech]), female and male:
 * the chosen one says every phrase it has recorded, and the phone's own speech engine (Google's, Samsung's…) says the
 * rest, offline once its Japanese voice is downloaded. A phone voice chosen in the settings says
 * everything. Speed and repetitions follow the settings.
 */
class JapaneseSpeech(context: Context) {
    /** The natural voices in this build, by their value in the settings, sorted. */
    val recordedVoiceNames: List<String> = RecordedSpeech.voicesInApp(context.applicationContext)

    /**
     * The recorded voices by name, read on a thread of their own: their packet tables and indexes take a
     * moment, which the launch need not wait for.
     */
    @Volatile private var recordedVoices: Map<String, RecordedSpeech> = emptyMap()
    private val hasPack = recordedVoiceNames.isNotEmpty()

    init {
        if (hasPack) {
            Thread({
                recordedVoices = recordedVoiceNames
                    .mapNotNull { name -> RecordedSpeech.open(context.applicationContext, name)?.let { voice -> name to voice } }
                    .toMap()
            }, "akarui-speech-open").start()
        }
    }
    private var isReady = false
    private val engine: TextToSpeech = TextToSpeech(context.applicationContext) { status ->
        isReady = status == TextToSpeech.SUCCESS && useJapanese()
    }

    /** Whether the app's own voices are in it. */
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

        val isPhoneVoice = isReady && japaneseVoices().any { it.name == voiceName }
        val recorded = if (isPhoneVoice) null else recordedVoice(voiceName)
        stopRecordedVoices()
        if (recorded?.say(text, speed, repetitions, PAUSE_BETWEEN_REPETITIONS_MS) == true) {
            engine.stop()
            return
        }

        if (!isReady) {
            return
        }

        chooseVoice(voiceName)
        engine.setSpeechRate(speed.toFloat())
        engine.speak(text, TextToSpeech.QUEUE_FLUSH, null, "akarui-0")

        for (repetition in 1 until repetitions) {
            engine.playSilentUtterance(PAUSE_BETWEEN_REPETITIONS_MS, TextToSpeech.QUEUE_ADD, "akarui-pause-$repetition")
            engine.speak(text, TextToSpeech.QUEUE_ADD, null, "akarui-$repetition")
        }
    }

    /** The recorded voice of that name, or another one when this build does not have it. */
    private fun recordedVoice(voiceName: String): RecordedSpeech? =
        recordedVoices[voiceName] ?: recordedVoiceNames.firstNotNullOfOrNull { name -> recordedVoices[name] }

    private fun stopRecordedVoices() {
        recordedVoices.values.forEach { voice -> voice.stop() }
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
        stopRecordedVoices()
        engine.stop()
    }

    fun close() {
        engine.shutdown()
    }

    private companion object {
        const val PAUSE_BETWEEN_REPETITIONS_MS = 450L
    }
}
