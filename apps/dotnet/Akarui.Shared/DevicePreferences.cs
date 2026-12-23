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
