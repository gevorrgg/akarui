package app.akarui.android.audio

import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.akarui.android.TestLearner
import kotlinx.coroutines.runBlocking
import org.junit.Assume.assumeTrue
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder

/**
 * Shipping APKs rely on device speech. Keep decoder checks available for builds explicitly
 * supplied with test recordings, without bundling the pack into ordinary APKs.
 */
@RunWith(AndroidJUnit4::class)
class RecordedSpeechTest {
    private val context = InstrumentationRegistry.getInstrumentation().targetContext

    @Test
    fun noRecordedVoicesOrIndexesAreInTheApp() {
        assertTrue(context.assets.list("speech").isNullOrEmpty())
        assertTrue(RecordedSpeech.voicesInApp(context).isEmpty())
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
        val voices = RecordedSpeech.voicesInApp(context)
        assumeTrue("Optional recordings are not installed", voices.isNotEmpty())
        for (voice in voices) {
            checkClips(voice)
        }
    }

    /**
     * The app opens its voices at launch and speaks long after: a garbage collection in between must not
     * close the recording (it once did, and the voices fell silent while the checks above still passed).
     */
    @Test
    fun aVoiceStillSpeaksAfterAGarbageCollection() {
        assumeTrue("Optional recording is not installed", "female" in RecordedSpeech.voicesInApp(context))
        val speech = RecordedSpeech.open(context, "female")
        assertNotNull(speech)

        repeat(3) {
            Runtime.getRuntime().gc()
            System.runFinalization()
        }

        val (samples, _) = speech!!.decodeForCheck("ねこ")!!
        assertTrue("ねこ should still decode after a garbage collection", samples.isNotEmpty())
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
    }
}
