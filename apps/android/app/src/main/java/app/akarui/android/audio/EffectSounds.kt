package app.akarui.android.audio

import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack
import kotlin.math.PI
import kotlin.math.min
import kotlin.math.sin

/**
 * The two quiet sounds after an answer, made from sine tones as on the desktop (EffectSounds.cs):
 * a rising pair for a right answer, one low tone for a miss.
 */
class EffectSounds {
    private data class Tone(val frequency: Double, val startSeconds: Double, val durationSeconds: Double)

    private val correct: ShortArray = createSound(listOf(Tone(587.0, 0.0, 0.18), Tone(880.0, 0.09, 0.28)))
    private val missed: ShortArray = createSound(listOf(Tone(247.0, 0.0, 0.26)))

    fun play(effectName: String) {
        val samples = if (effectName == "correct") correct else missed
        val track = AudioTrack.Builder()
            .setAudioAttributes(
                AudioAttributes.Builder()
                    .setUsage(AudioAttributes.USAGE_ASSISTANCE_SONIFICATION)
                    .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
                    .build(),
            )
            .setAudioFormat(
                AudioFormat.Builder()
                    .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                    .setSampleRate(SAMPLE_RATE)
                    .setChannelMask(AudioFormat.CHANNEL_OUT_MONO)
                    .build(),
            )
            .setTransferMode(AudioTrack.MODE_STATIC)
            .setBufferSizeInBytes(samples.size * 2)
            .build()

        track.write(samples, 0, samples.size)
        track.setNotificationMarkerPosition(samples.size)
        track.setPlaybackPositionUpdateListener(object : AudioTrack.OnPlaybackPositionUpdateListener {
            override fun onMarkerReached(finishedTrack: AudioTrack) = finishedTrack.release()
            override fun onPeriodicNotification(track: AudioTrack) = Unit
        })
        track.play()
    }

    private fun createSound(tones: List<Tone>): ShortArray {
        val lengthSeconds = tones.maxOf { it.startSeconds + it.durationSeconds }
        val mixed = DoubleArray((lengthSeconds * SAMPLE_RATE).toInt())

        for (tone in tones) {
            addTone(mixed, tone)
        }

        return ShortArray(mixed.size) { index -> (mixed[index] * Short.MAX_VALUE).toInt().toShort() }
    }

    /** A soft tone that fades in quickly and out slowly, so it never clicks. */
    private fun addTone(samples: DoubleArray, tone: Tone) {
        val first = (tone.startSeconds * SAMPLE_RATE).toInt()
        val count = (tone.durationSeconds * SAMPLE_RATE).toInt()

        for (offset in 0 until count) {
            val index = first + offset

            if (index >= samples.size) {
                break
            }

            val seconds = offset.toDouble() / SAMPLE_RATE
            val fadeIn = min(1.0, seconds / 0.01)
            val fadeOut = 1.0 - offset.toDouble() / count
            val wave = sin(2 * PI * tone.frequency * seconds)

            samples[index] += wave * fadeIn * fadeOut * VOLUME
        }
    }

    private companion object {
        const val SAMPLE_RATE = 44_100
        const val VOLUME = 0.18
    }
}
