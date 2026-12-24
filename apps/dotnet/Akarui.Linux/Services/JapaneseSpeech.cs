using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Akarui.Shared.Speech;

namespace Akarui.Linux.Services;

/// <summary>
/// Japanese speech on Linux, without a network. The app carries its own natural voice (the speech pack,
/// <see cref="RecordedSpeech"/>): the default voice says every phrase it has recorded. The rest, and
/// everything when a voice is chosen in the settings, is said by Open JTalk, or eSpeak NG's Japanese
/// voices when Open JTalk is missing. Speech is rendered to WAV files in ~/.cache/akarui/speech once and
/// played from there afterwards.
/// </summary>
public sealed class JapaneseSpeech : IDisposable
{
    private const int MaximumCachedClips = 600;
    private const int PauseBetweenRepetitionsMilliseconds = 450;

    private readonly List<Voice> voices;
    private readonly RecordedSpeech? recorded;
    private readonly string cacheFolder;
    private Gtk.MediaFile? currentPlayer;
    private int playbackNumber;

    public JapaneseSpeech()
    {
        voices = FindVoices();
        recorded = RecordedSpeech.OpenBundled();
        var cacheHome = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        var hasCacheHome = !string.IsNullOrEmpty(cacheHome);
        var cacheRoot = hasCacheHome ? cacheHome! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");
        cacheFolder = Path.Combine(cacheRoot, "akarui", "speech");
    }

    /// <summary>A way of speaking Japanese that this computer has.</summary>
    private sealed record Voice(string Name, string Engine, string Program, string? Model, string? Dictionary);

    public bool IsAvailable => recorded is not null || voices.Count > 0;

    /// <summary>Whether the app's own voice is in it: then the default voice is that one.</summary>
    public bool HasRecordedVoice => recorded is not null;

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

        // The app's voice, unless a voice of this computer was chosen, for every phrase it has.
        var isChosenVoiceHere = voices.Any(voice => voice.Name == voiceName);
        var usesRecordedVoice = recorded is not null && !isChosenVoiceHere && recorded.CanSay(text);
        var voice = usesRecordedVoice ? null : ChooseVoice(voiceName);

        if (!usesRecordedVoice && voice is null)
        {
            return;
        }

        Stop();
        var thisPlayback = playbackNumber;

        try
        {
            var clipPath = usesRecordedVoice ? await RenderRecordedClipAsync(text, speed) : await RenderClipAsync(voice!, text, speed);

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

    // Rendering

    private string ClipPath(string voiceName, string text, double speed)
    {
        Directory.CreateDirectory(cacheFolder);
        var roundedSpeed = Math.Round(speed, 2).ToString(CultureInfo.InvariantCulture);
        var clipKey = $"{voiceName}|{roundedSpeed}|{text}";
        var clipName = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clipKey)))[..32];

        return Path.Combine(cacheFolder, clipName + ".wav");
    }

    private static bool IsCached(string clipPath)
    {
        if (!File.Exists(clipPath))
        {
            return false;
        }

        File.SetLastWriteTimeUtc(clipPath, DateTime.UtcNow);

        return true;
    }

    /// <summary>The recorded phrase, decoded and at the chosen pace, as a WAV file.</summary>
    private async Task<string> RenderRecordedClipAsync(string text, double speed)
    {
        var clipPath = ClipPath("akarui-recorded", text, speed);

        if (IsCached(clipPath))
        {
            return clipPath;
        }

        var speech = recorded!;
        var temporaryPath = clipPath + ".part";
        await Task.Run(() =>
        {
            var samples = speech.Samples(text) ?? throw new InvalidOperationException("The phrase is not in the speech pack.");
            var paced = SpeechAudio.ChangePace(samples, speech.SampleRate, Math.Clamp(speed, 0.25, 4));
            SpeechAudio.WriteWav(temporaryPath, paced, speech.SampleRate);
        });
        File.Move(temporaryPath, clipPath, overwrite: true);
        TrimCache();

        return clipPath;
    }

    private async Task<string> RenderClipAsync(Voice voice, string text, double speed)
    {
        var clipPath = ClipPath(voice.Name, text, speed);

        if (IsCached(clipPath))
        {
            return clipPath;
        }

        var temporaryPath = clipPath + ".part";

        if (voice.Engine == "open-jtalk")
        {
            await RenderWithOpenJTalkAsync(voice, text, speed, temporaryPath);
        }
        else
        {
            await RenderWithEspeakAsync(voice, text, speed, temporaryPath);
        }

        File.Move(temporaryPath, clipPath, overwrite: true);
        TrimCache();

        return clipPath;
    }

    private static async Task RenderWithOpenJTalkAsync(Voice voice, string text, double speed, string outputPath)
    {
        var textPath = outputPath + ".txt";
        await File.WriteAllTextAsync(textPath, text, new UTF8Encoding(false));

        try
        {
            var speedText = speed.ToString("0.00", CultureInfo.InvariantCulture);
            string[] arguments = ["-x", voice.Dictionary!, "-m", voice.Model!, "-r", speedText, "-ow", outputPath, textPath];
            await RunAsync(voice.Program, arguments);
        }
        finally
        {
            File.Delete(textPath);
        }
    }

    private static async Task RenderWithEspeakAsync(Voice voice, string text, double speed, string outputPath)
    {
        const int NormalWordsPerMinute = 150;
        var wordsPerMinute = (int)Math.Round(NormalWordsPerMinute * speed);
        string[] arguments = ["-v", voice.Model!, "-s", wordsPerMinute.ToString(CultureInfo.InvariantCulture), "-w", outputPath, text];
        await RunAsync(voice.Program, arguments);
    }

    private static async Task RunAsync(string program, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{program} could not start.");
        var errors = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{program} failed: {errors.Trim()}");
        }
    }

    /// <summary>Keeps the most recently used clips and removes the rest.</summary>
    private void TrimCache()
    {
        var clips = new DirectoryInfo(cacheFolder).GetFiles("*.wav");

        if (clips.Length <= MaximumCachedClips)
        {
            return;
        }

        var oldestFirst = clips.OrderBy(clip => clip.LastWriteTimeUtc).ToList();
        var surplusCount = clips.Length - MaximumCachedClips;

        foreach (var clip in oldestFirst.Take(surplusCount))
        {
            clip.Delete();
        }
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

    // Finding voices

    private static List<Voice> FindVoices()
    {
        var found = new List<Voice>();
        found.AddRange(FindOpenJTalkVoices());
        found.AddRange(FindEspeakVoices());

        return found;
    }

    /// <summary>
    /// Open JTalk with every HTS voice found. The program, its dictionary and voices are looked for in
    /// the system, in a Flatpak (/app), in the user's own data folder and next to Akarui itself (AppImage).
    /// </summary>
    private static IEnumerable<Voice> FindOpenJTalkVoices()
    {
        var dataRoots = GetSpeechDataRoots();
        var program = FindProgram("open_jtalk") ?? FindBundledProgram("open_jtalk");

        var dictionaryCandidates = new List<string>
        {
            "/var/lib/mecab/dic/open-jtalk/naist-jdic",
            "/usr/lib/x86_64-linux-gnu/open-jtalk/dic",
        };
        dictionaryCandidates.AddRange(dataRoots.Select(root => Path.Combine(root, "open-jtalk", "dic")));

        var dictionary = FindFirstExistingFolder([.. dictionaryCandidates]);
        var isUsable = program is not null && dictionary is not null;

        if (!isUsable)
        {
            yield break;
        }

        var voiceFolders = dataRoots.Select(root => Path.Combine(root, "hts-voice")).Where(Directory.Exists);

        foreach (var folder in voiceFolders)
        {
            foreach (var model in Directory.EnumerateFiles(folder, "*.htsvoice", SearchOption.AllDirectories).Order())
            {
                var modelName = Path.GetFileNameWithoutExtension(model);

                yield return new Voice($"Open JTalk · {modelName}", "open-jtalk", program!, model, dictionary);
            }
        }
    }

    private static List<string> GetSpeechDataRoots()
    {
        var dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        var hasDataHome = !string.IsNullOrEmpty(dataHome);
        var userDataRoot = hasDataHome ? dataHome! : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        var bundledDataRoot = Path.Combine(AppContext.BaseDirectory, "share");

        return ["/usr/share", "/usr/local/share", "/app/share", userDataRoot, bundledDataRoot];
    }

    private static string? FindBundledProgram(string name)
    {
        var bundledProgram = Path.Combine(AppContext.BaseDirectory, "bin", name);

        return File.Exists(bundledProgram) ? bundledProgram : null;
    }

    /// <summary>eSpeak NG's Japanese voices; the MBROLA ones only when their voice data is installed.</summary>
    private static IEnumerable<Voice> FindEspeakVoices()
    {
        var program = FindProgram("espeak-ng");

        if (program is null)
        {
            yield break;
        }

        var listing = RunAndRead(program, "--voices=ja");

        foreach (var line in listing.Split('\n').Skip(1))
        {
            var columns = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var isVoiceLine = columns.Length >= 5 && columns[1] == "ja";

            if (!isVoiceLine)
            {
                continue;
            }

            var voiceName = columns[3];
            var voiceFile = columns[4];
            var isMbrolaVoice = voiceFile.StartsWith("mb/", StringComparison.Ordinal);
            var mbrolaName = voiceFile.Replace("mb/mb-", "", StringComparison.Ordinal);
            var hasMbrolaData = File.Exists($"/usr/share/mbrola/{mbrolaName}/{mbrolaName}");

            if (isMbrolaVoice && !hasMbrolaData)
            {
                continue;
            }

            var model = isMbrolaVoice ? voiceFile.Replace("mb/", "", StringComparison.Ordinal) : "ja";

            yield return new Voice($"eSpeak NG · {voiceName}", "espeak", program, model, null);
        }
    }

    private static string? FindProgram(string name)
    {
        var searchPath = Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin";

        foreach (var folder in searchPath.Split(':'))
        {
            var candidate = Path.Combine(folder, name);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string? FindFirstExistingFolder(params string[] folders) => folders.FirstOrDefault(Directory.Exists);

    private static string RunAndRead(string program, string argument)
    {
        try
        {
            var start = new ProcessStartInfo(program, argument) { RedirectStandardOutput = true, UseShellExecute = false };
            using var process = Process.Start(start);

            if (process is null)
            {
                return "";
            }

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(3000);

            return output;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "";
        }
    }

    public void Dispose()
    {
        Stop();
        recorded?.Dispose();
    }
}
