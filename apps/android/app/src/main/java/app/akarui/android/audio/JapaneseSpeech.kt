package app.akarui.android.audio

import android.content.Context
import android.speech.tts.TextToSpeech
import android.speech.tts.Voice
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import java.util.Locale

/**
 * Mobile builds use installed, offline Japanese voices. A synced desktop voice name falls back
 * to the best installed voice without rewriting that setting. Optional recordings are discovered
 * only if present in a build.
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
    @Volatile private var initialized = false
    private var installedVoices by mutableStateOf<List<Voice>>(emptyList())
    private val engine: TextToSpeech = TextToSpeech(context.applicationContext) { status ->
        initialized = status == TextToSpeech.SUCCESS
        refreshVoices()
    }

    /** Whether a Japanese voice can be used; without one, speaker buttons are not offered. */
    val isAvailable: Boolean
        get() = hasPack || installedVoices.isNotEmpty()

    /** The Japanese voices on this phone, by name, for the voice setting. */
    val voiceNames: List<String>
        get() = installedVoices.map { it.name }.sorted()

    /** Refresh on initialization and on returning from system settings, not on each pronunciation. */
    fun refreshVoices() {
        if (!initialized) return
        val voices = runCatching { engine.voices }.getOrNull() ?: return
        installedVoices = voices.filter { voice ->
            voice.locale.language == Locale.JAPANESE.language &&
                !voice.isNetworkConnectionRequired &&
                TextToSpeech.Engine.KEY_FEATURE_NOT_INSTALLED !in voice.features.orEmpty()
        }.sortedByDescending { it.quality }
    }

    /** Says the text, a number of times with a short pause between, replacing whatever was playing. */
    fun speak(text: String, speed: Double, repetitions: Int, voiceName: String = "") {
        if (text.isBlank()) {
            return
        }

        val selected = installedVoices.firstOrNull { it.name == voiceName }
        val recorded = if (selected != null) null else recordedVoice(voiceName)
        stopRecordedVoices()
        if (recorded?.say(text, speed, repetitions, PAUSE_BETWEEN_REPETITIONS_MS) == true) {
            engine.stop()
            return
        }

        val voice = selected ?: installedVoices.firstOrNull() ?: return
        if (engine.setVoice(voice) != TextToSpeech.SUCCESS) return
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
