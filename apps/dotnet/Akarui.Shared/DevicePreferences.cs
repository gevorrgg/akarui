using System.Text.Json;
using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// What belongs to this device rather than to the learner: where the sync folder is, this device's
/// name in it, and the window. Learning settings live in the engine and travel with backups.
/// </summary>
public sealed record DevicePreferences
{
    public string DeviceId { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public string SyncFolder { get; init; } = "";
    public DateTimeOffset? LastSyncedAt { get; init; }
    public int WindowWidth { get; init; }
    public int WindowHeight { get; init; }

    /// <summary>The previously selected kanji level; initially expand it in the Kanji library.</summary>
    public int DecksLevel { get; init; } = 5;

    /// <summary>Lesson section choices, scoped to the category. Existing My Path keys stay unchanged.</summary>
    public Dictionary<int, bool> PathExpansion { get; init; } = [];

    /// <summary>The Reading page's choices and the reader's, kept between launches.</summary>
    public ReadingPreferences Reading { get; init; } = new();

    public bool HasSyncFolder => SyncFolder != "" && Directory.Exists(SyncFolder);

    public static DevicePreferences Load(string filePath)
    {
        try
        {
            var text = File.ReadAllText(filePath);

            return JsonSerializer.Deserialize<DevicePreferences>(text, AkaruiJson.Options) ?? new DevicePreferences();
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return new DevicePreferences();
        }
    }

    public void Save(string filePath)
    {
        var text = JsonSerializer.Serialize(this, AkaruiJson.Options);
        FileWriting.WriteAtomically(filePath, text);
    }
}

/// <summary>What the Reading page and the reader remember: the library's filters, Quick Reading's choices, the text size and furigana.</summary>
public sealed record ReadingPreferences
{
    /// <summary>The library's level as the pack numbers it (6 kana only to 0 Advanced), or -1 for all.</summary>
    public int Level { get; init; } = -1;
    public string Category { get; init; } = "";
    public string Script { get; init; } = "any";
    public string QuickCategory { get; init; } = "";
    public int QuickLevel { get; init; } = -1;
    public string QuickLength { get; init; } = "automatic";
    public string QuickScript { get; init; } = "any";
    /// <summary>Continue Reading reopens the last presentation of each UID without forking history.</summary>
    public HashSet<string> HiraganaTextUids { get; init; } = [];

    public ReadingPreferences WithHiraganaMode(string uid, bool enabled)
    {
        if (HiraganaTextUids.Contains(uid) == enabled) return this;
        var updated = new HashSet<string>(HiraganaTextUids);
        if (enabled) updated.Add(uid);
        else updated.Remove(uid);
        return this with { HiraganaTextUids = updated };
    }

    public double TextSize { get; init; } = 22;
    /// <summary>"all", "newKanji" (over kanji not yet strong) or "none".</summary>
    public string Furigana { get; init; } = "newKanji";
}

public static class FileWriting
{
    /// <summary>Writes to a temporary file first, so an interruption never leaves a half-written file.</summary>
    public static void WriteAtomically(string filePath, string text)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
        Directory.CreateDirectory(directory);

        var temporaryPath = $"{filePath}.{Environment.ProcessId}.partial";
        File.WriteAllText(temporaryPath, text);
        File.Move(temporaryPath, filePath, overwrite: true);
    }
}
