namespace Akarui.Shared;

/// <summary>
/// The two quiet tones after an answer: a rising pair when it was right, one low tone when it was
/// missed. They are made as sine waves, the same notes as the web app plays, and returned as WAV.
/// </summary>
public static class EffectSounds
{
    private const int SampleRate = 44100;
    private const double Volume = 0.09;
    private const double AttackSeconds = 0.012;

    private readonly record struct Tone(double Frequency, double StartSeconds, double DurationSeconds);

    public static byte[] Correct { get; } = CreateSound([new Tone(587, 0, 0.18), new Tone(880, 0.09, 0.28)]);

    public static byte[] Missed { get; } = CreateSound([new Tone(247, 0, 0.26)]);

    /// <summary>The sound for an effect name the engine sends with its feedback.</summary>
    public static byte[] ForEffect(string effectName) => effectName == "correct" ? Correct : Missed;

    private static byte[] CreateSound(IReadOnlyList<Tone> tones)
    {
        var lastEnd = tones.Max(tone => tone.StartSeconds + tone.DurationSeconds);
        var sampleCount = (int)(lastEnd * SampleRate) + 1;
        var samples = new double[sampleCount];

        foreach (var tone in tones)
        {
            AddTone(samples, tone);
        }

        return EncodeAsWave(samples);
    }

    /// <summary>A short rise, then an exponential fall to silence, as with a struck bell.</summary>
    private static void AddTone(double[] samples, Tone tone)
    {
        var firstSample = (int)(tone.StartSeconds * SampleRate);
        var toneSampleCount = (int)(tone.DurationSeconds * SampleRate);
        var decayRate = Math.Log(Volume / 0.0001) / (tone.DurationSeconds - AttackSeconds);

        for (var index = 0; index < toneSampleCount; index++)
        {
            var seconds = (double)index / SampleRate;
            var isRising = seconds < AttackSeconds;
            var loudness = isRising
                ? Volume * (seconds / AttackSeconds)
                : Volume * Math.Exp(-decayRate * (seconds - AttackSeconds));
            var wave = Math.Sin(2 * Math.PI * tone.Frequency * seconds);
            samples[firstSample + index] += loudness * wave;
        }
    }

    /// <summary>16-bit mono PCM in a RIFF container.</summary>
    private static byte[] EncodeAsWave(double[] samples)
    {
        const int bytesPerSample = 2;
        var dataLength = samples.Length * bytesPerSample;
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory);

        writer.Write("RIFF"u8);
        writer.Write(36 + dataLength);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(SampleRate);
        writer.Write(SampleRate * bytesPerSample);
        writer.Write((short)bytesPerSample);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataLength);

        foreach (var sample in samples)
        {
            var clipped = Math.Clamp(sample, -1, 1);
            writer.Write((short)(clipped * short.MaxValue));
        }

        writer.Flush();

        return memory.ToArray();
    }
}
