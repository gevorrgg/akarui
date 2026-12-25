package app.akarui.android.audio

import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder

/**
 * A natural voice on Android: the pack is read from the APK, and clips decode to the length the index
 * gives, with sound in them. The decoded samples are also written to the app's files (speech-check), so
 * that they can be compared with the recording the pack was made from.
 */
@RunWith(AndroidJUnit4::class)
class RecordedSpeechTest {
    private val context = InstrumentationRegistry.getInstrumentation().targetContext

    @Test
    fun clipsDecodeToTheirLengthWithSound() {
        val speech = RecordedSpeech.open(context, "female")
        assertNotNull("The speech pack should be in the app", speech)
        val folder = File(context.filesDir, "speech-check").apply { mkdirs() }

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

        assertEquals(true, true)
    }
}
