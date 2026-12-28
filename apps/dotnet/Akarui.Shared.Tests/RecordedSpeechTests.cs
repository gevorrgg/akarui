using System.Text.Json;
using Akarui.Shared.Speech;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>The speech pack next to the app: both voices found, read, decoded at the right places, paced and written out.</summary>
public sealed class RecordedSpeechTests
{
    private const string Voice = "female";

    private static string IndexPath => Path.Combine(AppContext.BaseDirectory, "Speech", $"akarui-speech-{Voice}-index.json");

    private static (long Start, long Length) IndexEntry(string phrase)
    {
        using var index = JsonDocument.Parse(File.ReadAllBytes(IndexPath));
        var place = index.RootElement.GetProperty("clips").GetProperty(phrase);

        return (place[0].GetInt64(), place[1].GetInt64());
    }

    /// <summary>
    /// Opens the speech pack, or skips the test where it was not made (npm run speech): the pack is
    /// not in git, so CI has none.
    /// </summary>
    /// <returns>The opened voice; the caller disposes it.</returns>
    private static RecordedSpeech OpenPackOrSkip(string voice = Voice)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Speech");
        var speech = RecordedSpeech.Open(Path.Combine(folder, $"akarui-speech-{voice}.caf"), Path.Combine(folder, $"akarui-speech-{voice}-index.json"), voice);
        Assert.SkipWhen(speech is null, "The speech pack was not downloaded (npm run packs).");

        return speech!;
    }

    [Fact]
    public void BothVoicesAreFoundAndAnUnknownOneFallsBackToTheFirst()
    {
        using var voices = new RecordedVoices();
        Assert.SkipWhen(voices.IsEmpty, "The speech pack was not downloaded (npm run packs).");

        Assert.Equal(["female", "male"], voices.Names);
        Assert.Equal("male", voices.Find("male")!.Name);
        Assert.Equal("female", voices.Find("Microsoft Haruka")!.Name);
    }

    [Fact]
    public void TheMaleVoiceSaysAPhraseToo()
    {
        using var speech = OpenPackOrSkip("male");

        var samples = speech.Samples("あいさつ");

        Assert.NotNull(samples);
        Assert.True(samples.Max(sample => Math.Abs((int)sample)) > 10000);
    }

    [Theory]
    [InlineData("female")]
    [InlineData("male")]
    public void TheSameRecordingDecodesKanaAndEveryStarterSupplement(string name)
    {
        using var speech = OpenPackOrSkip(name);
        var phrases = new[] { "ア", "キャ", "おとな", "おはよう", "おめでとう", "こんにちは", "こんばんは",
            "さようなら", "にっぽん", "にほん", "ようこそ", "アイウエア", "エア" };
        foreach (var phrase in phrases)
        {
            var samples = speech.Samples(phrase);
            Assert.NotNull(samples);
            Assert.True(samples.Length > speech.SampleRate / 10);
            Assert.True(samples.Max(sample => Math.Abs((int)sample)) > 1000, $"Silent clip: {name} {phrase}");
        }
        Assert.Null(speech.Samples("今日は学校の図書館で本を読みます。"));
    }

    [Fact]
    public void ThePackHasEveryPhraseOfItsIndex()
    {
        using var speech = OpenPackOrSkip();

        using var index = JsonDocument.Parse(File.ReadAllBytes(IndexPath));
        var phraseCount = index.RootElement.GetProperty("clips").EnumerateObject().Count();

        Assert.Equal(phraseCount, speech.PhraseCount);
        Assert.True(speech.CanSay("あ"));
        Assert.False(speech.CanSay("This is not Japanese"));
    }

    [Theory]
    [InlineData("あ")]
    [InlineData("あいさつ")]
    [InlineData("にほんご")]
    public void AClipDecodesToItsLengthAtFullVolume(string phrase)
    {
        using var speech = OpenPackOrSkip();
        var (_, length) = IndexEntry(phrase);

        var samples = speech.Samples(phrase);

        Assert.NotNull(samples);
        // The index counts samples at 24 kHz; the clips are decoded at 48 kHz.
        Assert.Equal(length * speech.SampleRate / 24000, samples.Length);
        // Speech, not silence or decoding noise: the voice is recorded near full scale.
        var peak = samples.Max(sample => Math.Abs((int)sample));
        Assert.True(peak > 10000, $"The peak of {phrase} is {peak}.");
    }

    [Fact]
    public void APhraseAskedForAgainIsTheSameSound()
    {
        using var speech = OpenPackOrSkip();

        var first = speech.Samples("あいさつ");
        var again = speech.Samples("あいさつ");

        Assert.Same(first, again);
        Assert.Null(speech.Samples("not in the pack"));
    }

    [Theory]
    [InlineData(0.7)]
    [InlineData(1.5)]
    public void AnotherPaceChangesTheLength(double speed)
    {
        using var speech = OpenPackOrSkip();
        var samples = speech.Samples("あいさつ")!;

        var paced = SpeechAudio.ChangePace(samples, speech.SampleRate, speed);

        Assert.Equal((int)(samples.Length / speed), paced.Length);
        Assert.True(paced.Max(sample => Math.Abs((int)sample)) > 5000);
    }

    [Fact]
    public void TheUsualPaceKeepsTheSamples()
    {
        short[] samples = [1, 2, 3];

        Assert.Same(samples, SpeechAudio.ChangePace(samples, 48000, 1));
    }

    [Fact]
    public void RepetitionsArePartedByAPause()
    {
        short[] samples = [5, 5];

        var repeated = SpeechAudio.Repeat(samples, 1000, 3, 2);

        Assert.Equal(new short[] { 5, 5, 0, 0, 5, 5, 0, 0, 5, 5 }, repeated);
    }

    [Fact]
    public void AWavFileHasItsHeaderAndSamples()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("clip.wav");

        SpeechAudio.WriteWav(path, [1, -1, 300], 48000);

        var bytes = File.ReadAllBytes(path);
        Assert.Equal(44 + 6, bytes.Length);
        Assert.Equal("RIFF"u8.ToArray(), bytes[..4]);
        Assert.Equal("WAVE"u8.ToArray(), bytes[8..12]);
        Assert.Equal(48000, BitConverter.ToInt32(bytes, 24));
        Assert.Equal(300, BitConverter.ToInt16(bytes, 48));
    }
}
