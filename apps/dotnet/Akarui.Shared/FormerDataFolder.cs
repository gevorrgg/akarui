namespace Akarui.Shared;

/// <summary>
/// The app was first published as Fude. The first time Akarui starts, it takes over Fude's data
/// folder, so that no progress is lost; afterwards this does nothing.
/// </summary>
public static class FormerDataFolder
{
    /// <summary>Makes sure the data folder exists, moving the former one into its place if there is one.</summary>
    public static void MoveIntoPlace(string formerFolder, string currentFolder)
    {
        var hasCurrentFolder = Directory.Exists(currentFolder);
        var hasFormerFolder = Directory.Exists(formerFolder);
        var needsMoving = hasFormerFolder && !hasCurrentFolder;

        if (needsMoving)
        {
            MoveOrCopy(formerFolder, currentFolder);
        }

        Directory.CreateDirectory(currentFolder);
    }

    /// <summary>A folder still open in a running copy of the old app cannot be moved; it is copied instead.</summary>
    private static void MoveOrCopy(string formerFolder, string currentFolder)
    {
        try
        {
            Directory.Move(formerFolder, currentFolder);
        }
        catch (IOException)
        {
            CopyFolder(formerFolder, currentFolder);
        }
        catch (UnauthorizedAccessException)
        {
            CopyFolder(formerFolder, currentFolder);
        }
    }

    private static void CopyFolder(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (var file in Directory.GetFiles(source))
        {
            var target = Path.Combine(destination, Path.GetFileName(file));
            File.Copy(file, target, overwrite: false);
        }

        foreach (var folder in Directory.GetDirectories(source))
        {
            var target = Path.Combine(destination, Path.GetFileName(folder));
            CopyFolder(folder, target);
        }
    }
}
