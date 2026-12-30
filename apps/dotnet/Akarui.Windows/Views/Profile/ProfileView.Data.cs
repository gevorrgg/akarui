using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Akarui.Windows.Views;

/// <summary>Your data: backups, synchronisation between devices, and erasing all progress.</summary>
public sealed partial class ProfileView
{
    private StackPanel CreateDataSection()
    {
        var column = Ui.Column(10, Ui.Heading("Data", Theme));
        column.Children.Add(Ui.Muted($"Your name, photo and study progress are saved in {AppState.DataFolder}. Reading history is not backed up or synced.", Theme));

        var backupRow = new WrapPanel { Spacing = 8 };
        backupRow.Children.Add(Ui.QuietButton("Export a backup…", async (_, _) => await ExportBackupAsync()));
        backupRow.Children.Add(Ui.QuietButton("Restore a backup…", async (_, _) => await ImportBackupAsync()));
        column.Children.Add(backupRow);

        column.Children.Add(CreateSyncArea());

        var eraseButton = Ui.QuietButton("Erase all progress…", (_, _) => { });
        eraseButton.Flyout = CreateEraseConfirmation();
        column.Children.Add(eraseButton);

        return column;
    }

    private async Task ExportBackupAsync()
    {
        var backup = await App.Engine.SendAsync<BackupExport>("backup.export");
        var picker = new FileSavePicker { SuggestedFileName = Path.GetFileNameWithoutExtension(backup.FileName) };
        picker.FileTypeChoices.Add("Akarui backup", [".json"]);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Navigator.WindowHandle);
        var file = await picker.PickSaveFileAsync();

        if (file is null)
        {
            return;
        }

        await FileIO.WriteTextAsync(file, backup.Text);
        await ShowMessageAsync("Backup saved", $"{backup.CharacterCount} characters and all reviews are in {file.Name}.");
    }

    private async Task ImportBackupAsync()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".json");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Navigator.WindowHandle);
        var file = await picker.PickSingleFileAsync();

        if (file is null)
        {
            return;
        }

        try
        {
            var text = await FileIO.ReadTextAsync(file);
            var inspection = await App.Engine.SendAsync<BackupInspection>("backup.inspect", new { text });
            var isConfirmed = await ConfirmAsync("Restore this backup?", inspection.Question, "Restore");

            if (isConfirmed)
            {
                await App.Engine.SendAsync("backup.import", new { text });
                await App.Identity.ReloadAsync();
                await App.ReloadSettingsAsync();
                App.AnnounceReplacedProgress();
            }
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("This file cannot be restored", error);
        }
    }

    private Flyout CreateEraseConfirmation()
    {
        var flyout = new Flyout();
        var message = Ui.Text("This removes all study progress on this device and restarts the course with hiragana, then katakana and kanji. Export a backup first if you might want your progress back.", Theme);
        message.MaxWidth = 320;
        var eraseButton = Ui.PrimaryButton("Erase everything", async (_, _) =>
        {
            flyout.Hide();
            await App.Engine.SendAsync("progress.erase");
            await App.Identity.ReloadAsync();
            await App.ReloadSettingsAsync();
            App.AnnounceReplacedProgress();
        });

        flyout.Content = Ui.Column(12, message, eraseButton);

        return flyout;
    }

    /// <summary>
    /// Synchronisation through a folder that another program keeps in step between devices, such as
    /// OneDrive, Dropbox or Syncthing. There is no account and no Akarui server.
    /// </summary>
    private StackPanel CreateSyncArea()
    {
        var preferences = App.Preferences;
        var column = Ui.Column(8, Ui.Heading("Sync between devices", Theme, Ui.BodyLargeSize));
        column.Children.Add(Ui.Muted("Choose a folder that OneDrive, Dropbox, Syncthing or a network drive shares between your devices. Each device writes its progress there and merges the others’. Settings stay per device.", Theme, Ui.CaptionSize));

        var buttons = new WrapPanel { Spacing = 8 };

        if (preferences.HasSyncFolder)
        {
            var lastSync = preferences.LastSyncedAt is DateTimeOffset time ? $", last synced {time:g}" : "";
            column.Children.Add(Ui.Text($"{preferences.SyncFolder}{lastSync}", Theme, Ui.CaptionSize));
            buttons.Children.Add(Ui.ToolButton(Glyphs.Sync, "Sync now", async (_, _) => await SyncNowAsync()));
            buttons.Children.Add(Ui.QuietButton("Stop syncing", async (_, _) => await ChooseSyncFolderAsync(stop: true)));
        }

        buttons.Children.Add(Ui.QuietButton(preferences.HasSyncFolder ? "Change folder…" : "Choose a folder…", async (_, _) => await ChooseSyncFolderAsync(stop: false)));
        column.Children.Add(buttons);

        return column;
    }

    private async Task ChooseSyncFolderAsync(bool stop)
    {
        var folderPath = "";

        if (!stop)
        {
            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, Navigator.WindowHandle);
            var folder = await picker.PickSingleFolderAsync();

            if (folder is null)
            {
                return;
            }

            folderPath = folder.Path;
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
                await ShowMessageAsync("Synced", result.StatusText);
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

    private async Task ShowMessageAsync(string title, string text)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "OK",
            XamlRoot = Navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
        }.ClosedByClickOutside().OpeningSmoothly(Theme.UsesAnimations);

        await dialog.ShowAsync();
    }

    private async Task<bool> ConfirmAsync(string title, string text, string confirmLabel)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmLabel,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
        }.ClosedByClickOutside().OpeningSmoothly(Theme.UsesAnimations);

        var result = await dialog.ShowAsync();

        return result == ContentDialogResult.Primary;
    }
}
