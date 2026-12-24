using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Akarui.Shared.Speech;

namespace Akarui.Linux.Services;

/// <summary>Finding the Japanese voices this computer has: Open JTalk with its voices and dictionary, and eSpeak NG.</summary>
public sealed partial class JapaneseSpeech
{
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
}
