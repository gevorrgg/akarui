using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Akarui.Shared.Speech;

namespace Akarui.Linux.Services;

/// <summary>Rendering speech to WAV clips: the app's natural voices, Open JTalk or eSpeak NG, kept in a cache.</summary>
public sealed partial class JapaneseSpeech
{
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
    private async Task<string?> RenderRecordedClipAsync(RecordedSpeech speech, string text, double speed)
    {
        var clipPath = ClipPath($"akarui-recorded-{speech.Name}", text, speed);

        if (IsCached(clipPath))
        {
            return clipPath;
        }

        // A second request for this clip can arrive while the first is decoding.
        var temporaryPath = clipPath + $".{Guid.NewGuid():N}.part";
        var decoded = await Task.Run(() =>
        {
            var samples = speech.Samples(text);
            if (samples is null) return false;
            var paced = SpeechAudio.ChangePace(samples, speech.SampleRate, Math.Clamp(speed, 0.25, 4));
            SpeechAudio.WriteWav(temporaryPath, paced, speech.SampleRate);
            return true;
        });
        if (!decoded) return null;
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

        var temporaryPath = clipPath + $".{Guid.NewGuid():N}.part";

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
}
