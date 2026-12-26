package app.akarui.android.audio

import android.content.Context
import android.content.res.AssetFileDescriptor
import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack
import android.media.MediaCodec
import android.media.MediaFormat
import android.media.PlaybackParams
import android.util.Log
import android.util.LruCache
import org.json.JSONObject
import java.io.FileInputStream
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.channels.FileChannel
import java.util.concurrent.Executors

/**
 * One natural voice of the speech pack (npm run speech, or npm run packs): every kana, reading and word
 * the app says, recorded in advance and shipped with the app, so that it speaks well from the first launch with
 * nothing to download. The same pack as the Apple apps': one long Opus recording in a CAF file, and an
 * index of where each phrase's clip starts and how long it is. Phrases that are not in the pack
 * (sentences, reading texts) are left to the phone's voice.
 *
 * Android has no reader for CAF, so the file is read here: its packet table gives where each Opus packet
 * starts, and the packets of one clip (and a few before it, for the decoder to settle) go to the phone's
 * own Opus decoder. The samples before and after the clip are cut off, and the clip plays through an
 * AudioTrack, whose speed changes without changing the pitch.
 */
class RecordedSpeech private constructor(
    /**
     * The recording's place in the APK, kept for as long as the voice: [channel] reads through its file
     * descriptor, which its finalizer closes once nothing refers to it. Without it every read failed
     * with "Bad file descriptor" a few moments after launch, and the voices fell silent. Nothing reads
     * this field, so proguard-rules.pro tells R8 to keep it in release builds.
     */
    @Suppress("unused") private val recordingFile: AssetFileDescriptor,
    private val channel: FileChannel,
    private val dataStart: Long,
    private val packetOffsets: LongArray,
    private val framesPerPacket: Int,
    private val primingFrames: Int,
    private val sampleRate: Int,
    private val clips: Map<String, IntArray>,
) {
    private val worker = Executors.newSingleThreadExecutor { runnable -> Thread(runnable, "akarui-speech").apply { isDaemon = true } }
    private val decoded = object : LruCache<String, ShortArray>(4 * 1024 * 1024) {
        override fun sizeOf(key: String, value: ShortArray) = value.size * 2
    }
    @Volatile private var track: AudioTrack? = null
    @Volatile private var decodedRate = sampleRate
    @Volatile private var request = 0

    fun canSay(text: String): Boolean = clips.containsKey(text)

    /**
     * Plays the phrase's clip a number of times with a pause between, replacing whatever was playing.
     * False when the phrase is not in the pack, for the phone's voice to say it.
     */
    fun say(text: String, speed: Double, repetitions: Int, pauseMillis: Long): Boolean {
        val clip = clips[text] ?: return false
        val thisRequest = ++request
        stopTrack()

        worker.execute {
            val samples = runCatching { decoded[text] ?: decode(clip[0], clip[1]).also { decoded.put(text, it) } }
                .onFailure { error -> Log.w(LOG_TAG, "Could not read the recording of \"$text\"", error) }
                .getOrNull()
            // A newer phrase was asked for while this one was being read.
            if (samples == null || samples.isEmpty() || thisRequest != request) return@execute
            play(samples, speed, repetitions.coerceAtLeast(1), pauseMillis)
        }
        return true
    }

    /** The clip's samples and their rate, for checks. */
    internal fun decodeForCheck(text: String): Pair<ShortArray, Int>? = clips[text]?.let { decode(it[0], it[1]) to decodedRate }

    fun stop() {
        request += 1
        stopTrack()
    }

    private fun stopTrack() {
        track?.let { old ->
            runCatching {
                old.pause()
                old.flush()
                old.release()
            }
        }
        track = null
    }

    private fun play(samples: ShortArray, speed: Double, repetitions: Int, pauseMillis: Long) {
        val pause = ShortArray((decodedRate * pauseMillis / 1000).toInt())
        val total = ShortArray(samples.size * repetitions + pause.size * (repetitions - 1))
        var position = 0
        repeat(repetitions) { repetition ->
            samples.copyInto(total, position)
            position += samples.size
            if (repetition < repetitions - 1) position += pause.size
        }

        val newTrack = AudioTrack.Builder()
            .setAudioAttributes(AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).setContentType(AudioAttributes.CONTENT_TYPE_SPEECH).build())
            .setAudioFormat(AudioFormat.Builder().setEncoding(AudioFormat.ENCODING_PCM_16BIT).setSampleRate(decodedRate).setChannelMask(AudioFormat.CHANNEL_OUT_MONO).build())
            .setTransferMode(AudioTrack.MODE_STATIC)
            .setBufferSizeInBytes(total.size * 2)
            .build()
        newTrack.write(total, 0, total.size)
        runCatching { newTrack.playbackParams = PlaybackParams().setSpeed(speed.toFloat().coerceIn(0.25f, 4f)).setPitch(1f) }
        stopTrack()
        track = newTrack
        newTrack.play()
    }

    /** The clip's samples, at the rate the decoder gives: start and length count samples of the recording. */
    private fun decode(start: Int, length: Int): ShortArray {
        // Frames of the stream as encoded: the encoder put priming frames before the recording.
        val firstFrame = start.toLong() + primingFrames
        val endFrame = firstFrame + length
        val firstPacket = maxOf(0, (firstFrame / framesPerPacket).toInt() - PRE_ROLL_PACKETS)
        val endPacket = minOf(packetOffsets.size - 1, ((endFrame + framesPerPacket - 1) / framesPerPacket).toInt())

        val format = MediaFormat.createAudioFormat(MediaFormat.MIMETYPE_AUDIO_OPUS, sampleRate, 1).apply {
            setByteBuffer("csd-0", opusHead(sampleRate))
            // The priming and the settling are cut off here, by counting samples, not by the decoder.
            setByteBuffer("csd-1", longBuffer(0))
            setByteBuffer("csd-2", longBuffer(0))
        }
        val codec = MediaCodec.createDecoderByType(MediaFormat.MIMETYPE_AUDIO_OPUS)
        val output = ArrayList<ShortArray>()
        var outputRate = sampleRate

        try {
            codec.configure(format, null, null, 0)
            codec.start()
            val info = MediaCodec.BufferInfo()
            var packet = firstPacket
            var isInputDone = false
            var isOutputDone = false

            while (!isOutputDone) {
                if (!isInputDone) {
                    val inputIndex = codec.dequeueInputBuffer(10_000)
                    if (inputIndex >= 0) {
                        val buffer = codec.getInputBuffer(inputIndex)!!
                        if (packet >= endPacket) {
                            codec.queueInputBuffer(inputIndex, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM)
                            isInputDone = true
                        } else {
                            val size = (packetOffsets[packet + 1] - packetOffsets[packet]).toInt()
                            buffer.clear()
                            buffer.limit(size)
                            channel.read(buffer, dataStart + packetOffsets[packet])
                            val time = packet.toLong() * framesPerPacket * 1_000_000 / sampleRate
                            codec.queueInputBuffer(inputIndex, 0, size, time, 0)
                            packet += 1
                        }
                    }
                }

                val outputIndex = codec.dequeueOutputBuffer(info, 10_000)
                when {
                    outputIndex == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED -> outputRate = codec.outputFormat.getInteger(MediaFormat.KEY_SAMPLE_RATE)
                    outputIndex >= 0 -> {
                        val buffer = codec.getOutputBuffer(outputIndex)!!
                        buffer.position(info.offset)
                        buffer.limit(info.offset + info.size)
                        val shorts = ShortArray(info.size / 2)
                        buffer.order(ByteOrder.LITTLE_ENDIAN).asShortBuffer().get(shorts)
                        if (shorts.isNotEmpty()) output += shorts
                        codec.releaseOutputBuffer(outputIndex, false)
                        if (info.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM != 0) isOutputDone = true
                    }
                }
            }
        } finally {
            runCatching { codec.stop() }
            codec.release()
        }

        decodedRate = outputRate
        // Output sample i is frame firstPacket × framesPerPacket + i of the stream, at the output's rate.
        val scale = outputRate.toDouble() / sampleRate
        val skip = ((firstFrame - firstPacket.toLong() * framesPerPacket) * scale).toInt()
        val wanted = (length * scale).toInt()
        val all = ShortArray(output.sumOf { it.size })
        var position = 0
        for (part in output) {
            part.copyInto(all, position)
            position += part.size
        }
        val end = minOf(all.size, skip + wanted)
        return if (skip < end) all.copyOfRange(skip, end) else ShortArray(0)
    }

    companion object {
        private const val LOG_TAG = "AkaruiSpeech"
        private const val FOLDER = "speech"
        private const val PREFIX = "akarui-speech-"
        private const val INDEX_SUFFIX = "-index.json"
        /** Opus needs a few packets before a clip to settle; 4 × 20 ms is what its seeking advice asks. */
        private const val PRE_ROLL_PACKETS = 4

        private fun recordingPath(voice: String) = "$FOLDER/$PREFIX$voice.caf"
        private fun indexPath(voice: String) = "$FOLDER/$PREFIX$voice$INDEX_SUFFIX"

        /**
         * The recorded voices in the app, by their value in the settings ("female", "male"), sorted: each
         * is a pair of files, akarui-speech-<voice>.caf and its index.
         */
        fun voicesInApp(context: Context): List<String> {
            val files = runCatching { context.assets.list(FOLDER) }.getOrNull().orEmpty()

            return files
                .filter { name -> name.startsWith(PREFIX) && name.endsWith(INDEX_SUFFIX) }
                .map { name -> name.removePrefix(PREFIX).removeSuffix(INDEX_SUFFIX) }
                .filter { voice -> voice.isNotEmpty() && files.contains("$PREFIX$voice.caf") }
                .sorted()
        }

        /**
         * @param voice the voice's value in the settings, which names its files.
         * @return null when the voice is not in the app (a build without the speech pack) or cannot be read.
         */
        fun open(context: Context, voice: String): RecordedSpeech? = runCatching {
            val file = context.assets.openFd(recordingPath(voice))
            val channel = FileInputStream(file.fileDescriptor).channel
            val base = file.startOffset
            var position = base + 8
            val end = base + file.length
            var sampleRate = 0
            var framesPerPacket = 0
            var primingFrames = 0
            var packetCount = 0L
            var packetTable: ByteBuffer? = null
            var dataStart = -1L

            while (position + 12 <= end) {
                val header = ByteBuffer.allocate(12)
                channel.read(header, position)
                header.flip()
                val type = String(ByteArray(4).also { header.get(it) }, Charsets.US_ASCII)
                val size = header.long
                val body = position + 12

                when (type) {
                    "desc" -> {
                        val description = ByteBuffer.allocate(32)
                        channel.read(description, body)
                        description.flip()
                        sampleRate = description.double.toInt()
                        description.position(20)
                        framesPerPacket = description.int
                    }
                    "pakt" -> {
                        val table = ByteBuffer.allocate(size.toInt())
                        channel.read(table, body)
                        table.flip()
                        packetCount = table.long
                        table.long // valid frames
                        primingFrames = table.int
                        table.int // remainder frames
                        packetTable = table
                    }
                    // The data chunk starts with an edit count.
                    "data" -> dataStart = body + 4
                }

                if (size < 0) break
                position = body + size
            }

            val table = packetTable ?: return@runCatching null
            if (dataStart < 0 || framesPerPacket <= 0 || sampleRate <= 0) return@runCatching null

            // Each packet's size, as a variable-length number: high bit set while more bytes follow.
            val offsets = LongArray(packetCount.toInt() + 1)
            for (packet in 0 until packetCount.toInt()) {
                var value = 0L
                while (true) {
                    val byte = table.get().toInt() and 0xFF
                    value = (value shl 7) or (byte and 0x7F).toLong()
                    if (byte and 0x80 == 0) break
                }
                offsets[packet + 1] = offsets[packet] + value
            }

            val index = JSONObject(context.assets.open(indexPath(voice)).bufferedReader().use { it.readText() })
            val indexRate = index.getDouble("sampleRate")
            val scale = sampleRate / indexRate
            val clipsJson = index.getJSONObject("clips")
            val clips = HashMap<String, IntArray>(clipsJson.length() * 2)
            for (phrase in clipsJson.keys()) {
                val place = clipsJson.getJSONArray(phrase)
                if (place.length() == 2) clips[phrase] = intArrayOf((place.getLong(0) * scale).toInt(), (place.getLong(1) * scale).toInt())
            }

            RecordedSpeech(file, channel, dataStart, offsets, framesPerPacket, primingFrames, sampleRate, clips)
        }.getOrNull()

        /** The identification header Android's Opus decoder expects (RFC 7845): mono, no pre-skip. */
        private fun opusHead(inputRate: Int): ByteBuffer {
            val head = ByteBuffer.allocate(19).order(ByteOrder.LITTLE_ENDIAN)
            head.put("OpusHead".toByteArray(Charsets.US_ASCII))
            head.put(1) // version
            head.put(1) // channels
            head.putShort(0) // pre-skip
            head.putInt(inputRate)
            head.putShort(0) // output gain
            head.put(0) // mapping family
            head.flip()
            return head
        }

        private fun longBuffer(value: Long): ByteBuffer =
            ByteBuffer.allocate(8).order(ByteOrder.LITTLE_ENDIAN).putLong(value).also { it.flip() }
    }
}
