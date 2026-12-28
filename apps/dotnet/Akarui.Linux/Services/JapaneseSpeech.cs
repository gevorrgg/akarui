using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Akarui.Shared.Speech;

namespace Akarui.Linux.Services;

/// <summary>
/// Japanese speech on Linux, without a network. The app carries its own natural voices, female and male
/// (the speech pack, <see cref="RecordedVoices"/>): the chosen one says every phrase it has recorded. The rest, and
/// everything when a voice is chosen in the settings, is said by Open JTalk, or eSpeak NG's Japanese
/// voices when Open JTalk is missing. Speech is rendered to WAV files in ~/.cache/akarui/speech once and
/// played from there afterwards.
/// </summary>
/// <remarks>
/// This file speaks and plays clips; JapaneseSpeech.Rendering makes the clips and
/// JapaneseSpeech.Voices finds the voices installed.
/// </remarks>
public sealed partial class JapaneseSpeech : IDisposable
{
    private const int MaximumCachedClips = 600;
    private const int PauseBetweenRepetitionsMilliseconds = 450;

    private readonly List<Voice> voices;
    private readonly RecordedVoices recordedVoices = new();
    private readonly string cacheFolder;
    private Gtk.MediaFile? currentPlayer;
    private int playbackNumber;

    public JapaneseSpeech()
    {
        voices = FindVoices();
        var cacheHome = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        var hasCacheHome = !string.IsNullOrEmpty(cacheHome);
        var cacheRoot = hasCacheHome ? cacheHome! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");
        cacheFolder = Path.Combine(cacheRoot, "akarui", "speech");
    }

    /// <summary>A way of speaking Japanese that this computer has.</summary>
    private sealed record Voice(string Name, string Engine, string Program, string? Model, string? Dictionary);

    public bool IsAvailable => !recordedVoices.IsEmpty || voices.Count > 0;

    /// <summary>Whether the app's own voices are in it: then the default voice is one of them.</summary>
    public bool HasRecordedVoice => !recordedVoices.IsEmpty;

    /// <summary>The app's own voices in this build, by their value in the settings.</summary>
    public IReadOnlyList<string> RecordedVoiceNames => recordedVoices.Names;

    public IReadOnlyList<string> VoiceNames => voices.Select(voice => voice.Name).ToList();

    /// <summary>What to install for natural Japanese speech, shown when no voice was found.</summary>
    public const string InstallAdvice =
        "Install Open JTalk for natural Japanese speech: sudo apt install open-jtalk open-jtalk-mecab-naist-jdic hts-voice-nitech-jp-atr503-m001 (Debian, Ubuntu) or the open-jtalk package of your distribution. The Flatpak includes it.";

    public async Task SpeakAsync(string text, double speed, int repetitions, string voiceName)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        Stop();
        var thisPlayback = playbackNumber;

        // The app's voice, unless a voice of this computer was chosen, for every phrase it has.
        var isChosenVoiceHere = voices.Any(voice => voice.Name == voiceName);
        var recorded = isChosenVoiceHere ? null : recordedVoices.Find(voiceName);

        try
        {
            var clipPath = recorded is not null && recorded.CanSay(text) ? await RenderRecordedClipAsync(recorded, text, speed) : null;
            if (thisPlayback != playbackNumber) return;
            if (clipPath is null)
            {
                var voice = ChooseVoice(voiceName);
                if (voice is null) return;
                clipPath = await RenderClipAsync(voice, text, speed);
            }

            for (var repetition = 0; repetition < repetitions; repetition++)
            {
                var wasInterrupted = thisPlayback != playbackNumber;

                if (wasInterrupted)
                {
                    return;
                }

                await PlayAsync(clipPath, thisPlayback);

                var isLastRepetition = repetition == repetitions - 1;

                if (!isLastRepetition)
                {
                    await Task.Delay(PauseBetweenRepetitionsMilliseconds);
                }
            }
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Console.Error.WriteLine($"Speech failed: {error.Message}");
        }
    }

    public void Stop()
    {
        playbackNumber++;
        currentPlayer?.Pause();
        currentPlayer = null;
    }

    private Voice? ChooseVoice(string voiceName)
    {
        var chosenVoice = voices.FirstOrDefault(voice => voice.Name == voiceName);

        return chosenVoice ?? voices.FirstOrDefault();
    }

    // Playing

    private async Task PlayAsync(string clipPath, int thisPlayback)
    {
        var player = Gtk.MediaFile.NewForFilename(clipPath);
        currentPlayer = player;
        player.Play();

        // GTK reports the end through a property; checking it often is cheap.
        while (!player.GetEnded() && thisPlayback == playbackNumber)
        {
            var hasFailed = player.GetError() is not null;

            if (hasFailed)
            {
                return;
            }

            await Task.Delay(60);
        }
    }

    public void Dispose()
    {
        Stop();
        recordedVoices.Dispose();
    }
}
