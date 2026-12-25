using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Concentus;

namespace Akarui.Shared.Speech;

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
                    var score = MeasureLikeness(samples, continuation, candidate, hop);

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

    /// <summary>
    /// How much the sound at the candidate resembles the expected sound, from −1 to 1. It is measured
    /// against the candidate's own loudness: otherwise the loudest place would win over the most alike
    /// one, which roughens the voice.
    /// </summary>
    private static double MeasureLikeness(short[] samples, int expectedStart, int candidateStart, int length)
    {
        double product = 0;
        double expectedEnergy = 1;
        double candidateEnergy = 1;

        for (var i = 0; i < length; i += 2)
        {
            double expected = expectedStart + i < samples.Length ? samples[expectedStart + i] : 0;
            double candidate = samples[candidateStart + i];
            product += expected * candidate;
            expectedEnergy += expected * expected;
            candidateEnergy += candidate * candidate;
        }

        return product / Math.Sqrt(expectedEnergy * candidateEnergy);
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
