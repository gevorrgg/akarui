using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Concentus;

namespace Akarui.Shared.Speech;

/// <summary>
/// One natural voice of the speech pack (npm run speech, or npm run packs; see <see cref="RecordedVoices"/>):
/// every kana, reading and word the app says, recorded in advance and shipped with the app, so that it speaks well from the first launch with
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

    private RecordedSpeech(string name, FileStream file, long dataStart, long[] packetOffsets, int framesPerPacket, int primingFrames, int sampleRate, Dictionary<string, (long, long)> clips)
    {
        Name = name;
        this.file = file;
        this.dataStart = dataStart;
        this.packetOffsets = packetOffsets;
        this.framesPerPacket = framesPerPacket;
        this.primingFrames = primingFrames;
        this.clips = clips;
        streamRate = sampleRate;
    }

    /// <summary>The voice's value in the settings ("female", "male"), or empty when opened without one.</summary>
    public string Name { get; }

    /// <summary>The rate of the decoded samples.</summary>
    public int SampleRate => DecodingRate;

    public int PhraseCount => clips.Count;

    public bool CanSay(string text) => clips.ContainsKey(text);

    /// <summary>Null when the pack is missing or cannot be read.</summary>
    /// <param name="name">The voice's value in the settings, which names its files.</param>
    public static RecordedSpeech? Open(string packPath, string indexPath, string name = "")
    {
        if (!File.Exists(packPath) || !File.Exists(indexPath))
        {
            return null;
        }

        FileStream? file = null;

        try
        {
            file = new FileStream(packPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.RandomAccess);
            var speech = Read(name, file, indexPath);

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

    private static RecordedSpeech? Read(string name, FileStream file, string indexPath)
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

        return new RecordedSpeech(name, file, dataStart, offsets, framesPerPacket, primingFrames, sampleRate, clips);
    }

    private static void ReadAt(FileStream file, long position, byte[] buffer)
    {
        file.Position = position;
        file.ReadExactly(buffer);
    }

    /// <summary>Mono samples, or null when the clip is absent or unreadable. Never cache a failed decode.</summary>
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

            short[] samples;
            try
            {
                samples = Decode(clip.Start, clip.Length);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or OpusException or ObjectDisposedException)
            {
                Console.Error.WriteLine($"Cannot decode the {Name} recording: {error.Message}");
                return null;
            }

            if (samples.Length == 0) return null;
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
