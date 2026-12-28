using System.Runtime.InteropServices.WindowsRuntime;
using Akarui.Shared.Speech;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;

namespace Akarui.Windows.Services;

/// <summary>
/// Japanese pronunciation. The app carries its own natural voices, female and male (the speech pack,
/// <see cref="RecordedVoices"/>): the chosen one says every kana, reading and word it has recorded.
/// The voices of Windows say the rest, and everything when one of them is chosen in the settings.
/// Spoken audio is kept in memory, so a reading heard once plays again at once. Without the pack and
/// without a Japanese voice, IsAvailable is false and the app says how to add one.
/// </summary>
public sealed class JapaneseSpeech : IDisposable
{
    private const int MaximumCachedClips = 300;
    private static readonly TimeSpan PauseBetweenRepetitions = TimeSpan.FromMilliseconds(450);

    private readonly RecordedVoices recordedVoices = new();
    private readonly MediaPlayer player = new();
    private readonly Dictionary<string, byte[]> cachedClips = [];
    private readonly LinkedList<string> clipsByAge = new();
    private CancellationTokenSource? currentPlayback;

    public JapaneseSpeech()
    {
        player.AudioCategory = MediaPlayerAudioCategory.Speech;
        Voices = FindJapaneseVoices();
    }

    public IReadOnlyList<VoiceInformation> Voices { get; }

    public bool IsAvailable => !recordedVoices.IsEmpty || Voices.Count > 0;

    /// <summary>Whether the app's own voices are in it: then the default voice is one of them.</summary>
    public bool HasRecordedVoice => !recordedVoices.IsEmpty;

    /// <summary>The app's own voices in this build, by their value in the settings.</summary>
    public IReadOnlyList<string> RecordedVoiceNames => recordedVoices.Names;

    public IReadOnlyList<string> VoiceNames => Voices.Select(voice => voice.DisplayName).ToList();

    /// <summary>Natural (neural) voices first, then the others; women's voices are not preferred over men's.</summary>
    private static List<VoiceInformation> FindJapaneseVoices()
    {
        var japaneseVoices = SpeechSynthesizer.AllVoices.Where(voice =>
        {
            var isJapanese = voice.Language.StartsWith("ja", StringComparison.OrdinalIgnoreCase);

            return isJapanese;
        });

        var voicesInOrder = japaneseVoices.OrderBy(voice =>
        {
            var isNatural = voice.DisplayName.Contains("Natural", StringComparison.OrdinalIgnoreCase);

            return isNatural ? 0 : 1;
        });

        return voicesInOrder.ThenBy(voice => voice.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Speaks the text, stopping whatever was playing.</summary>
    public async Task SpeakAsync(string text, double speed, int repetitions, string voiceName)
    {
        Stop();

        var hasNothingToSay = string.IsNullOrWhiteSpace(text) || !IsAvailable;

        if (hasNothingToSay)
        {
            return;
        }

        var playback = new CancellationTokenSource();
        currentPlayback = playback;

        try
        {
            // The app's voice, unless a voice of Windows was chosen, for every phrase it has.
            var isChosenVoiceHere = Voices.Any(voice => voice.DisplayName == voiceName);
            var recorded = isChosenVoiceHere ? null : recordedVoices.Find(voiceName);
            var clip = recorded is not null && recorded.CanSay(text) ? await GetRecordedClipAsync(recorded, text, speed) : null;
            playback.Token.ThrowIfCancellationRequested();
            if (clip is null)
            {
                if (Voices.Count == 0) return;
                clip = await GetClipAsync(text, speed, ChooseVoice(recorded?.Name ?? voiceName));
            }

            for (var repetition = 0; repetition < Math.Max(1, repetitions); repetition++)
            {
                if (repetition > 0)
                {
                    await Task.Delay(PauseBetweenRepetitions, playback.Token);
                }

                await PlayClipAsync(clip, playback.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // Something else started speaking.
        }
        finally
        {
            if (currentPlayback == playback) currentPlayback = null;
            playback.Dispose();
        }
    }

    public void Stop()
    {
        currentPlayback?.Cancel();
        currentPlayback = null;
        player.Pause();
    }

    private VoiceInformation ChooseVoice(string voiceName)
    {
        var chosenVoice = Voices.FirstOrDefault(voice => voice.DisplayName == voiceName);

        if (chosenVoice is not null) return chosenVoice;

        var matchingVoice = voiceName switch
        {
            "male" => Voices.FirstOrDefault(voice => voice.Gender == VoiceGender.Male),
            "female" => Voices.FirstOrDefault(voice => voice.Gender == VoiceGender.Female),
            _ => null,
        };
        return matchingVoice ?? Voices[0];
    }

    /// <summary>The recorded phrase, decoded and at the chosen pace, as WAV bytes.</summary>
    private async Task<byte[]?> GetRecordedClipAsync(RecordedSpeech speech, string text, double speed)
    {
        var cacheKey = $"recorded-{speech.Name}|{speed:0.00}|{text}";

        if (cachedClips.TryGetValue(cacheKey, out var cachedClip))
        {
            return cachedClip;
        }

        var clip = await Task.Run(() =>
        {
            var samples = speech.Samples(text);
            if (samples is null) return null;
            var paced = SpeechAudio.ChangePace(samples, speech.SampleRate, Math.Clamp(speed, 0.25, 4));

            return SpeechAudio.ToWav(paced, speech.SampleRate);
        });
        if (clip is not null) RememberClip(cacheKey, clip);

        return clip;
    }

    private async Task<byte[]> GetClipAsync(string text, double speed, VoiceInformation voice)
    {
        var cacheKey = $"{voice.Id}|{speed:0.00}|{text}";

        if (cachedClips.TryGetValue(cacheKey, out var cachedClip))
        {
            return cachedClip;
        }

        // An in-flight synthesis must keep its own voice and rate across rapid taps.
        using var synthesizer = new SpeechSynthesizer();
        synthesizer.Voice = voice;
        synthesizer.Options.SpeakingRate = Math.Clamp(speed, 0.5, 2);
        using var stream = await synthesizer.SynthesizeTextToStreamAsync(text);
        var clip = await ReadAllBytesAsync(stream);
        RememberClip(cacheKey, clip);

        return clip;
    }

    private void RememberClip(string cacheKey, byte[] clip)
    {
        cachedClips[cacheKey] = clip;
        clipsByAge.AddLast(cacheKey);

        while (clipsByAge.Count > MaximumCachedClips)
        {
            var oldestKey = clipsByAge.First!.Value;
            clipsByAge.RemoveFirst();
            cachedClips.Remove(oldestKey);
        }
    }

    private static async Task<byte[]> ReadAllBytesAsync(IRandomAccessStream stream)
    {
        var bytes = new byte[stream.Size];
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync((uint)stream.Size);
        reader.ReadBytes(bytes);

        return bytes;
    }

    private async Task PlayClipAsync(byte[] clip, CancellationToken cancellation)
    {
        var finished = new TaskCompletionSource();

        void OnEnded(MediaPlayer sender, object args) => finished.TrySetResult();
        void OnFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args) => finished.TrySetResult();

        cancellation.ThrowIfCancellationRequested();
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(clip.AsBuffer());
        // Another question can take the player while this stream is being filled.
        cancellation.ThrowIfCancellationRequested();
        stream.Seek(0);

        player.MediaEnded += OnEnded;
        player.MediaFailed += OnFailed;

        try
        {
            player.Source = MediaSource.CreateFromStream(stream, "audio/wav");
            player.Play();

            using var registration = cancellation.Register(() => finished.TrySetCanceled());
            await finished.Task;
        }
        finally
        {
            player.MediaEnded -= OnEnded;
            player.MediaFailed -= OnFailed;
        }
    }

    public void Dispose()
    {
        Stop();
        player.Dispose();
        recordedVoices.Dispose();
    }
}
