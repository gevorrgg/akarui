using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>Your data: backups, synchronisation between devices, and erasing all progress.</summary>
public sealed partial class ProfileView
{
    private Adw.PreferencesGroup CreateDataSection()
    {
        var group = Adw.PreferencesGroup.New();
        group.SetTitle("Data");
        group.SetDescription(Ui.Escape($"Your name, photo and study progress are saved in {AppState.DataFolder}. Reading history is not backed up or synced."));

        group.Add(CreateButtonRow("Export a backup", "Your profile, characters, words and reviews", "Export…", ExportBackupAsync));
        group.Add(CreateButtonRow("Restore a backup", "Replaces the progress on this computer", "Restore…", ImportBackupAsync));
        group.Add(CreateSyncRow());
        group.Add(CreateButtonRow("Erase all progress", "Every learned character and review", "Erase…", EraseProgressAsync, isDestructive: true));

        return group;
    }

    private static Adw.ActionRow CreateButtonRow(string title, string subtitle, string buttonLabel, Func<Task> action, bool isDestructive = false)
    {
        var button = Gtk.Button.NewWithLabel(buttonLabel);
        button.SetValign(Gtk.Align.Center);
        button.OnClicked += async (_, _) => await action();

        if (isDestructive)
        {
            button.AddCssClass("destructive-action");
        }

        var row = Adw.ActionRow.New();
        row.SetTitle(title);
        row.SetSubtitle(subtitle);
        row.AddSuffix(button);

        return row;
    }

    private async Task ExportBackupAsync()
    {
        var backup = await App.Engine.SendAsync<BackupExport>("backup.export");
        var dialog = Gtk.FileDialog.New();
        dialog.SetTitle("Export a backup");
        dialog.SetInitialName(backup.FileName);

        try
        {
            var file = await dialog.SaveAsync(Navigator.Window);
            var path = file?.GetPath();

            if (path is null)
            {
                return;
            }

            await Task.Run(() => FileWriting.WriteAtomically(path, backup.Text));
            Navigator.ShowToast($"Backup saved: {backup.CharacterCount} characters and all reviews");
        }
        catch (GLib.GException)
        {
            // The learner closed the dialog.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            await Navigator.ShowErrorAsync("This backup could not be saved", error);
        }
    }

    private async Task ImportBackupAsync()
    {
        var dialog = Gtk.FileDialog.New();
        dialog.SetTitle("Restore a backup");

        try
        {
            var file = await dialog.OpenAsync(Navigator.Window);
            var path = file?.GetPath();

            if (path is null)
            {
                return;
            }

            var text = await File.ReadAllTextAsync(path);
            var inspection = await App.Engine.SendAsync<BackupInspection>("backup.inspect", new { text });
            var isConfirmed = await Navigator.ConfirmAsync("Restore this backup?", inspection.Question, "Restore", isDestructive: true);

            if (isConfirmed)
            {
                await App.Engine.SendAsync("backup.import", new { text });
                await App.Identity.ReloadAsync();
                await App.ReloadSettingsAsync();
                App.AnnounceReplacedProgress();
                Navigator.ShowToast("Backup restored");
            }
        }
        catch (GLib.GException)
        {
            // The learner closed the dialog.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or EngineException)
        {
            await Navigator.ShowErrorAsync("This file cannot be restored", error);
        }
    }

    private async Task EraseProgressAsync()
    {
        var body = "This removes all study progress on this device and restarts the course with hiragana, then katakana and kanji. Export a backup first if you might want your progress back.";
        var isConfirmed = await Navigator.ConfirmAsync("Erase all progress?", body, "Erase everything", isDestructive: true);

        if (isConfirmed)
        {
            await App.Engine.SendAsync("progress.erase");
            await App.Identity.ReloadAsync();
            await App.ReloadSettingsAsync();
            App.AnnounceReplacedProgress();
        }
    }

    /// <summary>
    /// Synchronisation through a folder that another program keeps in step between devices, such as
    /// Syncthing, Nextcloud or a network drive. There is no account and no Akarui server.
    /// </summary>
    private Adw.ExpanderRow CreateSyncRow()
    {
        var preferences = App.Preferences;
        var row = Adw.ExpanderRow.New();
        row.SetTitle("Sync between devices");
        row.SetSubtitle("Through a folder that Syncthing, Nextcloud, Dropbox or a network drive shares. Settings stay per device.");

        if (preferences.HasSyncFolder)
        {
            var lastSync = preferences.LastSyncedAt is DateTimeOffset time ? $"Last synced {time:g}" : "Not synced yet";
            row.AddRow(CreateButtonRow(preferences.SyncFolder, lastSync, "Sync now", SyncNowAsync));
            row.AddRow(CreateButtonRow("Stop syncing", "Progress stays on this computer", "Stop", () => ChooseSyncFolderAsync(stop: true)));
        }

        var chooseLabel = preferences.HasSyncFolder ? "Change…" : "Choose…";
        row.AddRow(CreateButtonRow("Sync folder", "Each device writes its progress there and merges the others’", chooseLabel, () => ChooseSyncFolderAsync(stop: false)));
        row.SetExpanded(preferences.HasSyncFolder);

        return row;
    }

    private async Task ChooseSyncFolderAsync(bool stop)
    {
        var folderPath = "";

        if (!stop)
        {
            try
            {
                var dialog = Gtk.FileDialog.New();
                dialog.SetTitle("Choose a sync folder");
                var folder = await dialog.SelectFolderAsync(Navigator.Window);
                folderPath = folder?.GetPath() ?? "";
            }
            catch (GLib.GException)
            {
                return;
            }

            if (folderPath == "")
            {
                return;
            }
        }

        App.SavePreferences(App.Preferences with { SyncFolder = folderPath, LastSyncedAt = null });

        if (stop) RefreshDataSection();
        else await SyncNowAsync();
    }

    private async Task SyncNowAsync()
    {
        try
        {
            var result = await App.SyncIfConfiguredAsync();

            if (result is not null)
            {
                Navigator.ShowToast(result.StatusText);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or EngineException)
        {
            await Navigator.ShowErrorAsync("Sync did not work", error);
        }
        finally
        {
            RefreshDataSection();
        }
    }
}
