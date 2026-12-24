using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Concentus;

namespace Akarui.Shared.Speech;

/// <summary>
/// The speech pack (npm run speech): every kana, reading and word the app says, recorded in advance with
/// a natural neural voice and shipped with the app, so that it speaks well from the first launch with
/// nothing to download. The same pack as the Apple and Android apps': one long Opus recording in a CAF
/// file, and an index of where each phrase's clip starts and how long it is. Phrases that are not in the
/// pack (sentences, reading texts) are left to the computer's voice.
///
/// The CAF file is read here: its packet table gives where each Opus packet starts, and the packets of one
/// clip (and a few before it, for the decoder to settle) are decoded with Concentus, a managed Opus
/// decoder. The samples before and after the clip are cut off by counting.
/// </summary>
public sealed class RecordedSpeech : IDisposable
{
    /// <summary>Opus needs a few packets before a clip to settle; 4 × 20 ms is what its seeking advice asks.</summary>
    private const int PreRollPackets = 4;
    private const int MaximumCachedSamples = 8 * 1024 * 1024;

    /// <summary>
    /// Opus always decodes at 48 kHz inside; Concentus's own resampling to the pack's 24 kHz turns this
    /// pack's packets (hybrid, super-wideband) into noise, so the clips are decoded at 48 kHz.
    /// </summary>
    private const int DecodingRate = 48000;

    private readonly FileStream file;
    private readonly long dataStart;
    private readonly long[] packetOffsets;
    private readonly int framesPerPacket;
    private readonly int primingFrames;
    private readonly int streamRate;
    private readonly Dictionary<string, (long Start, long Length)> clips;
    private readonly Dictionary<string, short[]> decoded = [];
    private readonly LinkedList<string> decodedOrder = [];
    private readonly Lock gate = new();
    private int cachedSamples;

    private RecordedSpeech(FileStream file, long dataStart, long[] packetOffsets, int framesPerPacket, int primingFrames, int sampleRate, Dictionary<string, (long, long)> clips)
    {
        this.file = file;
        this.dataStart = dataStart;
        this.packetOffsets = packetOffsets;
        this.framesPerPacket = framesPerPacket;
        this.primingFrames = primingFrames;
        this.clips = clips;
        streamRate = sampleRate;
    }

    /// <summary>The rate of the decoded samples.</summary>
    public int SampleRate => DecodingRate;

    public int PhraseCount => clips.Count;

    public bool CanSay(string text) => clips.ContainsKey(text);

    /// <summary>The pack next to the app, in its Speech folder: null when it is not there.</summary>
    public static RecordedSpeech? OpenBundled()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Speech");

        return Open(Path.Combine(folder, "akarui-speech.caf"), Path.Combine(folder, "akarui-speech-index.json"));
    }

    /// <summary>Null when the pack is missing or cannot be read.</summary>
    public static RecordedSpeech? Open(string packPath, string indexPath)
    {
        if (!File.Exists(packPath) || !File.Exists(indexPath))
        {
            return null;
        }

        FileStream? file = null;

        try
        {
            file = new FileStream(packPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.RandomAccess);
            var speech = Read(file, indexPath);

            if (speech is null)
            {
                file.Dispose();
            }

            return speech;
        }
        catch (Exception error) when (error is IOException or JsonException or InvalidDataException or UnauthorizedAccessException or OverflowException)
        {
            file?.Dispose();
            Console.Error.WriteLine($"The speech pack could not be read: {error.Message}");

            return null;
        }
    }

    private static RecordedSpeech? Read(FileStream file, string indexPath)
    {
        var header = new byte[12];
        long position = 8;
        var sampleRate = 0;
        var framesPerPacket = 0;
        var primingFrames = 0;
        long packetCount = 0;
        byte[]? packetTable = null;
        var tableStart = 0;
        long dataStart = -1;

        while (position + 12 <= file.Length)
        {
            ReadAt(file, position, header);
            var type = Encoding.ASCII.GetString(header, 0, 4);
            var size = BinaryPrimitives.ReadInt64BigEndian(header.AsSpan(4));
            var body = position + 12;

            switch (type)
            {
                case "desc":
                    var description = new byte[32];
                    ReadAt(file, body, description);
                    sampleRate = (int)BinaryPrimitives.ReadDoubleBigEndian(description);
                    framesPerPacket = BinaryPrimitives.ReadInt32BigEndian(description.AsSpan(20));
                    break;

                case "pakt":
                    packetTable = new byte[size];
                    ReadAt(file, body, packetTable);
                    packetCount = BinaryPrimitives.ReadInt64BigEndian(packetTable);
                    primingFrames = BinaryPrimitives.ReadInt32BigEndian(packetTable.AsSpan(16));
                    tableStart = 24;
                    break;

                // The data chunk starts with an edit count.
                case "data":
                    dataStart = body + 4;
                    break;
            }

            // A data chunk of unknown size (−1) runs to the end of the file.
            if (size < 0)
            {
                break;
            }

            position = body + size;
        }

        if (packetTable is null || dataStart < 0 || framesPerPacket <= 0 || sampleRate <= 0)
        {
            return null;
        }

        // Each packet's size, as a variable-length number: high bit set while more bytes follow.
        var offsets = new long[packetCount + 1];
        var cursor = tableStart;

        for (var packet = 0; packet < packetCount; packet++)
        {
            long value = 0;

            while (true)
            {
                var part = packetTable[cursor++];
                value = (value << 7) | (uint)(part & 0x7F);

                if ((part & 0x80) == 0)
                {
                    break;
                }
            }

            offsets[packet + 1] = offsets[packet] + value;
        }

        using var index = JsonDocument.Parse(File.ReadAllBytes(indexPath));
        var indexRate = index.RootElement.GetProperty("sampleRate").GetDouble();
        var scale = sampleRate / indexRate;
        var clipsElement = index.RootElement.GetProperty("clips");
        var clips = new Dictionary<string, (long, long)>(StringComparer.Ordinal);

        foreach (var phrase in clipsElement.EnumerateObject())
        {
            if (phrase.Value.GetArrayLength() == 2)
            {
                clips[phrase.Name] = ((long)(phrase.Value[0].GetInt64() * scale), (long)(phrase.Value[1].GetInt64() * scale));
            }
        }

        return new RecordedSpeech(file, dataStart, offsets, framesPerPacket, primingFrames, sampleRate, clips);
    }

    private static void ReadAt(FileStream file, long position, byte[] buffer)
    {
        file.Position = position;
        file.ReadExactly(buffer);
    }

    /// <summary>The phrase's samples, mono at <see cref="SampleRate"/>; null when it is not in the pack.</summary>
    public short[]? Samples(string text)
    {
        if (!clips.TryGetValue(text, out var clip))
        {
            return null;
        }

        lock (gate)
        {
            if (decoded.TryGetValue(text, out var cached))
            {
                decodedOrder.Remove(text);
                decodedOrder.AddFirst(text);

                return cached;
            }

            var samples = Decode(clip.Start, clip.Length);
            decoded[text] = samples;
            decodedOrder.AddFirst(text);
            cachedSamples += samples.Length;

            while (cachedSamples > MaximumCachedSamples && decodedOrder.Last is { } oldest)
            {
                cachedSamples -= decoded[oldest.Value].Length;
                decoded.Remove(oldest.Value);
                decodedOrder.RemoveLast();
            }

            return samples;
        }
    }

    /// <summary>Start and length count samples of the recording; the encoder put priming frames before it.</summary>
    private short[] Decode(long start, long length)
    {
        var firstFrame = start + primingFrames;
        var endFrame = firstFrame + length;
        var firstPacket = (int)Math.Max(0, firstFrame / framesPerPacket - PreRollPackets);
        var endPacket = (int)Math.Min(packetOffsets.Length - 1, (endFrame + framesPerPacket - 1) / framesPerPacket);

        var decoder = OpusCodecFactory.CreateDecoder(DecodingRate, 1);
        var scale = DecodingRate / streamRate;
        // An Opus packet holds at most 120 ms.
        var frame = new short[DecodingRate * 120 / 1000];
        var output = new List<short>((endPacket - firstPacket) * framesPerPacket * scale);
        var packetBytes = new byte[1500];

        for (var packet = firstPacket; packet < endPacket; packet++)
        {
            var size = (int)(packetOffsets[packet + 1] - packetOffsets[packet]);

            if (packetBytes.Length < size)
            {
                packetBytes = new byte[size];
            }

            file.Position = dataStart + packetOffsets[packet];
            file.ReadExactly(packetBytes, 0, size);
            var count = decoder.Decode(packetBytes.AsSpan(0, size), frame, frame.Length, false);
            output.AddRange(frame.AsSpan(0, count));
        }

        // Output sample i is frame firstPacket × framesPerPacket + i / scale of the stream.
        var skip = (int)(firstFrame - (long)firstPacket * framesPerPacket) * scale;
        var end = (int)Math.Min(output.Count, skip + length * scale);

        return skip < end ? output.GetRange(skip, end - skip).ToArray() : [];
    }

    public void Dispose() => file.Dispose();
}

/// <summary>Sound helpers for recorded speech: a slower or faster pace at the same pitch, and WAV files.</summary>
public static class SpeechAudio
{
    /// <summary>
    /// The samples at another pace without changing the pitch (WSOLA): overlapping windows are taken
    /// from the source at the new pace, each one shifted a little to where it matches the sound so far
    /// best, and laid together with a smooth crossfade.
    /// </summary>
    public static short[] ChangePace(short[] samples, int sampleRate, double speed)
    {
        if (Math.Abs(speed - 1) < 0.01 || samples.Length == 0)
        {
            return samples;
        }

        var window = sampleRate * 30 / 1000;
        var hop = window / 2;
        var search = sampleRate * 8 / 1000;
        var outputLength = (int)(samples.Length / speed);
        var output = new float[outputLength + window];
        var weights = new float[outputLength + window];
        var shape = new float[window];

        for (var i = 0; i < window; i++)
        {
            shape[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (window - 1)));
        }

        // Where the last window was taken, so that the next one continues it naturally.
        var previousSource = 0;

        for (var outputStart = 0; outputStart < outputLength; outputStart += hop)
        {
            var nominal = (int)(outputStart * speed);
            var best = Math.Clamp(nominal, 0, Math.Max(0, samples.Length - window));

            if (outputStart > 0)
            {
                // The natural continuation of the previous window, which the new one should resemble.
                var continuation = previousSource + hop;
                var bestScore = double.NegativeInfinity;
                var low = Math.Max(0, nominal - search);
                var high = Math.Min(samples.Length - window, nominal + search);

                for (var candidate = low; candidate <= high; candidate++)
                {
                    double score = 0;

                    for (var i = 0; i < hop; i += 2)
                    {
                        var expected = continuation + i < samples.Length ? samples[continuation + i] : 0;
                        score += expected * samples[candidate + i];
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
            }

            for (var i = 0; i < window && best + i < samples.Length; i++)
            {
                output[outputStart + i] += samples[best + i] * shape[i];
                weights[outputStart + i] += shape[i];
            }

            previousSource = best;
        }

        var result = new short[outputLength];

        for (var i = 0; i < outputLength; i++)
        {
            var value = weights[i] > 0.0001f ? output[i] / weights[i] : 0;
            result[i] = (short)Math.Clamp(value, short.MinValue, short.MaxValue);
        }

        return result;
    }

    /// <summary>The samples said a number of times with a pause between.</summary>
    public static short[] Repeat(short[] samples, int sampleRate, int repetitions, int pauseMilliseconds)
    {
        repetitions = Math.Max(1, repetitions);
        var pause = sampleRate * pauseMilliseconds / 1000;
        var result = new short[samples.Length * repetitions + pause * (repetitions - 1)];

        for (var repetition = 0; repetition < repetitions; repetition++)
        {
            samples.CopyTo(result, repetition * (samples.Length + pause));
        }

        return result;
    }

    /// <summary>A 16-bit mono WAV file.</summary>
    public static void WriteWav(string path, short[] samples, int sampleRate) => File.WriteAllBytes(path, ToWav(samples, sampleRate));

    /// <summary>The bytes of a 16-bit mono WAV file, for players that take a stream.</summary>
    public static byte[] ToWav(short[] samples, int sampleRate)
    {
        using var stream = new MemoryStream(44 + samples.Length * 2);
        using var writer = new BinaryWriter(stream);
        var dataSize = samples.Length * 2;
        writer.Write("RIFF"u8);
        writer.Write(36 + dataSize);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataSize);

        foreach (var sample in samples)
        {
            writer.Write(sample);
        }

        writer.Flush();

        return stream.ToArray();
    }
}
