using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// Synchronisation through a folder that some other service keeps in step between devices, such as
/// OneDrive, Dropbox, iCloud Drive, Syncthing or a network share. Each device writes one file,
/// "&lt;device&gt;.akarui-sync.json", and merges in the files of the others. The engine does the merge;
/// spec/SYNC.md describes the rules. No account and no server are involved.
/// </summary>
public static class FolderSync
{
    public const string FileSuffix = ".akarui-sync.json";

    public static string GetDeviceFilePath(string folder, string deviceId)
    {
        return Path.Combine(folder, $"{deviceId}{FileSuffix}");
    }

    /// <summary>The files of every other device. A file that is being written or is locked is skipped this time.</summary>
    public static List<string> ReadOtherDeviceFiles(string folder, string deviceId)
    {
        var ownFilePath = GetDeviceFilePath(folder, deviceId);
        var texts = new List<string>();

        foreach (var filePath in Directory.EnumerateFiles(folder, $"*{FileSuffix}"))
        {
            var isOwnFile = string.Equals(Path.GetFullPath(filePath), Path.GetFullPath(ownFilePath), StringComparison.OrdinalIgnoreCase);

            if (isOwnFile)
            {
                continue;
            }

            try
            {
                texts.Add(File.ReadAllText(filePath));
            }
            catch (IOException)
            {
                // Probably still being copied by the sync service. It is merged next time.
            }
        }

        return texts;
    }

    /// <summary>Merges the other devices' progress into this one and writes this device's file for them.</summary>
    public static async Task<SyncResult> SyncAsync(EngineConnection engine, string folder, string deviceId, Func<Task> onProgressChanged)
    {
        if (!Directory.Exists(folder))
        {
            throw new DirectoryNotFoundException($"The sync folder {folder} does not exist.");
        }

        var otherDeviceFiles = await Task.Run(() => ReadOtherDeviceFiles(folder, deviceId));
        var result = await engine.SendAsync<SyncResult>("sync.merge", new { texts = otherDeviceFiles });
        // The local merge is committed even if writing this device's copy fails.
        if (result.HasChanges)
        {
            await onProgressChanged();
        }

        var ownFilePath = GetDeviceFilePath(folder, deviceId);

        await Task.Run(() => FileWriting.WriteAtomically(ownFilePath, result.DeviceFileText));

        return result;
    }
}
