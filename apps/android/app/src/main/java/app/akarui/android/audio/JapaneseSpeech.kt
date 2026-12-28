package app.akarui.android.audio

import android.content.Context
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import android.speech.tts.Voice
import android.util.Log
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.util.Locale

/**
 * The chosen Akarui recording, or an installed Japanese voice for unrecorded phrases and readers.
 * Opening the pack, decoding and playback share one queue. A first tap never races a background load,
 * and unused voices don't need a packet table in memory.
 */
class JapaneseSpeech(context: Context) {
    private val application = context.applicationContext
    val recordedVoiceNames = RecordedSpeech.voicesInApp(application)
    private val recordings = mutableMapOf<String, RecordedSpeech>()
    private val audioQueue = Dispatchers.IO.limitedParallelism(1)
    private val playback = CoroutineScope(SupervisorJob() + audioQueue)
    private var currentRequest: Job? = null
    private var deviceIsSpeaking = false

    /** Test the timing of UI requests separately from decoder and output latency. */
    internal var onRequest: ((String) -> Unit)? = null

    /** Device tests observe the actual output route, not just the saved preference. */
    internal var onPlayback: ((text: String, voice: String, isRecording: Boolean) -> Unit)? = null

    @Volatile private var initialized = false
    private val deviceVoicesReady = CompletableDeferred<Unit>()
    private var installedVoices by mutableStateOf<List<Voice>>(emptyList())
    private val engine: TextToSpeech = TextToSpeech(application) { status ->
        initialized = status == TextToSpeech.SUCCESS
        playback.launch {
            refreshVoices()
            deviceVoicesReady.complete(Unit)
        }
    }

    /** A recorded voice makes listening available even on devices with no speech service. */
    val isAvailable: Boolean
        get() = recordedVoiceNames.isNotEmpty() || installedVoices.isNotEmpty()

    val voiceNames: List<String>
        get() = installedVoices.map { it.name }.sorted()

    /** Refresh on initialization and on returning from system settings, not on each pronunciation. */
    @Synchronized
    fun refreshVoices() {
        if (!initialized) return
        val voices = runCatching { engine.voices }.getOrNull() ?: return
        installedVoices = voices.filter { voice ->
            voice.locale.language == Locale.JAPANESE.language &&
                !voice.isNetworkConnectionRequired &&
                TextToSpeech.Engine.KEY_FEATURE_NOT_INSTALLED !in voice.features.orEmpty()
        // TTS returns a Set. Its iteration order is not the user's voice selection.
        }.sortedWith(compareByDescending<Voice> { it.quality }.thenBy { it.name })
    }

    /** A missing synced voice falls back locally, without changing the stored preference. */
    internal fun selectedVoice(requested: String): String? =
        resolveVoice(requested, recordedVoiceNames, installedVoices.map { it.name })

    /** Replaces any previous pronunciation, including a clip still opening or decoding. */
    fun speak(text: String, speed: Double, repetitions: Int, voiceName: String = "") {
        if (text.isBlank()) return
        onRequest?.invoke(text)
        currentRequest?.cancel()
        currentRequest = playback.launch {
            stopPlayback()
            if (recordedVoiceNames.isEmpty() || (voiceName.isNotEmpty() && voiceName !in recordedVoiceNames)) {
                deviceVoicesReady.await()
            }
            val selected = selectedVoice(voiceName)
            if (selected != null && selected in recordedVoiceNames) {
                // Reopen an invalidated descriptor or codec once, in the same voice.
                // A real index miss (e.g. a sentence) does not need a second decode.
                for (attempt in 1..2) {
                    val recording = recordings[selected] ?: RecordedSpeech.open(application, selected)?.also {
                        recordings[selected] = it
                    }
                    if (!isActive) return@launch
                    if (recording != null && !recording.canSay(text)) break
                    if (recording?.say(text, speed, repetitions, PAUSE_BETWEEN_REPETITIONS_MS) { isActive } == true) {
                        reportPlayback(text, selected, isRecording = true)
                        return@launch
                    }
                    if (!isActive) return@launch
                    recordings.remove(selected)?.close()
                }
            }
            // A pack can lack a sentence, or a device codec can reject the clip. Never speak an
            // obsolete fallback after a faster tap or after leaving the exercise.
            deviceVoicesReady.await()
            if (!isActive) return@launch
            val available = installedVoices
            val preferred = available.firstOrNull { it.name == selected } ?: available.firstOrNull()
            // Android exposes no reliable gender information. Use one stable
            // offline Japanese fallback, not another recording from the pack.
            for (voice in available.sortedByDescending { it == preferred }) {
                if (!isActive) return@launch
                if (speakWithDevice(voice, text, speed, repetitions)) {
                    reportPlayback(text, voice.name, isRecording = false)
                    return@launch
                }
            }
        }
    }

    private fun reportPlayback(text: String, voice: String, isRecording: Boolean) {
        val source = if (isRecording) "recording" else "system"
        // Never log free-form reading text or a learner's answer.
        Log.d("AkaruiSpeech", "Playback source=$source voice=$voice")
        onPlayback?.invoke(text, voice, isRecording)
    }

    private fun speakWithDevice(voice: Voice, text: String, speed: Double, repetitions: Int): Boolean {
        if (engine.setVoice(voice) != TextToSpeech.SUCCESS) return false
        engine.setSpeechRate(speed.toFloat())
        if (engine.speak(text, TextToSpeech.QUEUE_FLUSH, null, "akarui-0") != TextToSpeech.SUCCESS) return false
        deviceIsSpeaking = true

        for (repetition in 1 until repetitions) {
            engine.playSilentUtterance(PAUSE_BETWEEN_REPETITIONS_MS, TextToSpeech.QUEUE_ADD, "akarui-pause-$repetition")
            engine.speak(text, TextToSpeech.QUEUE_ADD, null, "akarui-$repetition")
        }
        return true
    }

    /** Device tests check actual AudioTrack progress rather than just successful decoding. */
    internal suspend fun playedFrames(voice: String): Int = withContext(audioQueue) {
        recordings[voice]?.playedFrames ?: 0
    }

    /** Allow an isolated device test to distinguish actual synthesis from a queued fallback. */
    internal suspend fun observeDeviceSpeech(listener: UtteranceProgressListener): Boolean {
        deviceVoicesReady.await()
        if (installedVoices.isEmpty()) return false
        check(engine.setOnUtteranceProgressListener(listener) == TextToSpeech.SUCCESS)
        return true
    }

    private fun stopPlayback() {
        recordings.values.forEach { it.stop() }
        if (deviceIsSpeaking) {
            engine.stop()
            deviceIsSpeaking = false
        }
    }

    fun stop() {
        currentRequest?.cancel()
        playback.launch { stopPlayback() }
    }

    fun close() {
        currentRequest?.cancel()
        playback.launch {
            stopPlayback()
            recordings.values.forEach { it.close() }
            engine.shutdown()
            playback.cancel()
        }
    }

    private companion object {
        const val PAUSE_BETWEEN_REPETITIONS_MS = 450L
    }
}

/** Use the same effective selection for playback and the menu, including a pack-free developer build. */
internal fun resolveVoice(requested: String, recordings: List<String>, installed: List<String>): String? =
    when (requested) {
        in recordings, in installed -> requested
        else -> recordings.firstOrNull() ?: installed.firstOrNull()
    }
