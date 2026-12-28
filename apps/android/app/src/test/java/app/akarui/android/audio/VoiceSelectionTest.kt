package app.akarui.android.audio

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

/** Android device voice names are local, but sound.voiceName can come from any synced device. */
class VoiceSelectionTest {
    private val recordings = listOf("female", "male")
    private val installed = listOf("ja-JP-primary", "ja-JP-second")

    @Test
    fun prefersTheExplicitDeviceOrRecordedChoice() {
        assertEquals("male", resolveVoice("male", recordings, installed))
        assertEquals("ja-JP-second", resolveVoice("ja-JP-second", recordings, installed))
        assertEquals("female", resolveVoice("", recordings, emptyList()))
        assertEquals("female", resolveVoice("missing-from-another-device", recordings, installed))
    }

    @Test
    fun fallsBackToJapaneseDeviceSpeechInAPackFreeBuild() {
        assertEquals("ja-JP-primary", resolveVoice("male", emptyList(), installed))
        assertNull(resolveVoice("female", emptyList(), emptyList()))
    }
}
