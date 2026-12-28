package app.akarui.android.audio

import android.speech.tts.UtteranceProgressListener
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.TestLearner
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout
import kotlinx.serialization.json.JsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test
import org.junit.runner.RunWith
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.util.concurrent.atomic.AtomicBoolean

/** Release checks require the two published packs from npm run packs. */
@RunWith(AndroidJUnit4::class)
class RecordedSpeechTest {
    private val context = InstrumentationRegistry.getInstrumentation().targetContext

    @Test
    fun bothPublishedVoicesAndIndexesAreInTheApp() {
        assertEquals(listOf("female", "male"), RecordedSpeech.voicesInApp(context))
        assertEquals(4, context.assets.list("speech")!!.size)
    }

    @Test
    fun selectedVoicePlaysThroughAudioTrackAndSurvivesRestart() {
        TestLearner().use { learner ->
            runBlocking {
                for (name in listOf("female", "male")) {
                    learner.state.changeSetting("sound", "voiceName", JsonPrimitive(name))
                    learner.state.speak("ねこ")
                    withTimeout(10_000) {
                        while (learner.state.speech.playedFrames(name) < 1024) delay(20)
                    }
                    val other = if (name == "female") "male" else "female"
                    assertEquals(0, learner.state.speech.playedFrames(other))
                }
            }
            learner.restart()
            assertEquals("male", learner.state.settings.value!!.sound.voiceName)
            assertFalse(runBlocking { learner.state.home() }.hasStarted)
        }
    }

    @Test
    fun cardsWordsAndRapidRequestsStayOnTheSelectedRecording() = runBlocking {
        val speech = JapaneseSpeech(context)
        val output = Channel<Triple<String, String, Boolean>>(Channel.UNLIMITED)
        speech.onPlayback = { text, voice, recording -> output.trySend(Triple(text, voice, recording)) }
        try {
            for (voice in listOf("female", "male")) {
                val other = if (voice == "male") "female" else "male"
                for (key in listOf("ア", "イ", "ウ", "エ", "オ", "キャ", "アイウエア", "エア", "こんにちは", "にほん", "にっぽん", "おとな")) {
                    speech.speak(key, 1.0, 1, voice)
                    withTimeout(10_000) {
                        assertEquals(Triple(key, voice, true), output.receive())
                        while (speech.playedFrames(voice) < 512) delay(20)
                        assertEquals(0, speech.playedFrames(other))
                    }
                }
                repeat(10) {
                    speech.speak("ねこ", 1.0, 2, other)
                    speech.stop()
                }
                speech.speak("ようこそ", 1.0, 1, voice)
                withTimeout(10_000) {
                    // A short clip may already have started before a rapid stop.
                    var lastRoute = output.receive()
                    while (lastRoute.first != "ようこそ") lastRoute = output.receive()
                    assertEquals(Triple("ようこそ", voice, true), lastRoute)
                    while (speech.playedFrames(voice) < 1024) delay(20)
                    assertEquals(0, speech.playedFrames(other))
                    assertTrue(output.tryReceive().isFailure)
                }
            }
        } finally {
            speech.close()
        }
    }

    @Test
    fun anUnrecordedSentenceRequestsDeviceFallback() {
        val sentence = "今日は学校の図書館で本を読みます。"
        for (name in listOf("female", "male")) {
            checkNotNull(RecordedSpeech.open(context, name)).use { voice ->
                assertFalse(voice.say(sentence, 1.0, 1, 0L) { true })
                assertEquals(0, voice.playedFrames)
            }
        }
    }

    /** A bare emulator may have no TTS engine, or may only have English installed. */
    @Test
    fun unrecordedSentenceProducesJapaneseSystemAudioWhenInstalled() {
        val speech = JapaneseSpeech(context)
        val completed = CompletableDeferred<Unit>()
        val receivedAudio = AtomicBoolean()
        val listener = object : UtteranceProgressListener() {
            override fun onStart(utteranceId: String) = Unit
            override fun onAudioAvailable(utteranceId: String, audio: ByteArray) {
                if (audio.any { it != 0.toByte() }) receivedAudio.set(true)
            }

            override fun onDone(utteranceId: String) {
                completed.complete(Unit)
            }

            @Deprecated("Required by UtteranceProgressListener")
            override fun onError(utteranceId: String) {
                completed.completeExceptionally(AssertionError("Japanese speech failed for $utteranceId"))
            }
        }
        try {
            runBlocking {
                val hasVoice = withTimeout(10_000) { speech.observeDeviceSpeech(listener) }
                assumeTrue("No offline Japanese system voice installed", hasVoice)
                speech.speak("今日は学校の図書館で本を読みます。", 1.0, 1, "female")
                withTimeout(20_000) { completed.await() }
                assertTrue("The Japanese voice must produce non-silent audio", receivedAudio.get())
                assertEquals(0, speech.playedFrames("female"))
            }
        } finally {
            speech.close()
        }
    }

    @Test
    fun lateVoiceAvailabilityEnablesListeningWithoutTeachingAnything() {
        TestLearner().use { learner ->
            runBlocking {
                for (available in listOf(false, true, false)) {
                    learner.state.updateAudioAvailability(available)
                    val home = learner.state.home()
                    check(home.quickPractice.single { it.id == "listening" }.available == available)
                    check(!home.hasStarted)
                }
            }
        }
    }

    @Test
    fun clipsOfEachVoiceDecodeToTheirLengthWithSound() {
        for (voice in listOf("female", "male")) {
            checkClips(voice)
        }
    }

    /**
     * The app opens its voices at launch and speaks long after: a garbage collection in between must not
     * close the recording (it once did, and the voices fell silent while the checks above still passed).
     */
    @Test
    fun aVoiceStillSpeaksAfterAGarbageCollection() {
        val speech = RecordedSpeech.open(context, "female")
        assertNotNull(speech)

        repeat(3) {
            Runtime.getRuntime().gc()
            System.runFinalization()
        }

        val (samples, _) = speech!!.decodeForCheck("ねこ")!!
        assertTrue("ねこ should still decode after a garbage collection", samples.isNotEmpty())
        speech.close()
    }

    private fun checkClips(voice: String) {
        val speech = RecordedSpeech.open(context, voice)
        assertNotNull("The $voice voice should open", speech)
        val folder = File(context.filesDir, "speech-check/$voice").apply { mkdirs() }

        for ((number, phrase) in listOf("あ", "ねこ", "がっこう", "やま").withIndex()) {
            assertTrue("$phrase should be in the pack", speech!!.canSay(phrase))
            val (samples, rate) = speech.decodeForCheck(phrase)!!
            assertTrue("$phrase should have samples", samples.size > rate / 10)
            val peak = samples.maxOf { kotlin.math.abs(it.toInt()) }
            assertTrue("$phrase should not be silent (peak $peak)", peak > 1000)

            val bytes = ByteBuffer.allocate(samples.size * 2).order(ByteOrder.LITTLE_ENDIAN)
            samples.forEach { bytes.putShort(it) }
            File(folder, "$number.pcm").writeBytes(bytes.array())
            File(folder, "$number.txt").writeText("$phrase\n$rate\n")
        }
        speech!!.close()
    }
}
