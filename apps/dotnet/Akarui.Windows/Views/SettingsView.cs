using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Ellipse = Microsoft.UI.Xaml.Shapes.Ellipse;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Akarui.Windows.Views;

/// <summary>
/// Settings, built from the engine's description of them, so that every setting shown is one the
/// engine knows, checks and applies. Below them: backup, synchronisation and erasing progress.
/// </summary>
public sealed class SettingsView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    /// <summary>Kept across rebuilds, so that changing the theme does not jump back to the top.</summary>
    private static double lastScrollOffset;

    private JsonElement values;
    private ScrollViewer? page;

    public override async Task LoadAsync()
    {
        var state = await App.Engine.SendAsync("settings");
        values = state.GetProperty("values");
        var sections = state.GetProperty("sections").Deserialize<List<SettingsSection>>(AkaruiJson.Options)!;

        var column = Ui.Column(Theme.Gap * 2);

        // Learning settings live on the Exercises page, as on the Mac.
        foreach (var section in sections.Where(section => !section.IsForLearning))
        {
            column.Children.Add(CreateSection(section));
        }

        column.Children.Add(CreateDataSection());
        column.Children.Add(CreateAboutSection());

        page = CreatePage(column, 760);
        page.ViewChanged += (_, _) => lastScrollOffset = page.VerticalOffset;
        page.Loaded += (_, _) => page.ChangeView(null, lastScrollOffset, null, disableAnimation: true);
        Content = page;
    }

    /// <summary>One learning section, without its title, for the Exercises page.</summary>
    public async Task<UIElement> CreateLearningSectionAsync(string sectionId)
    {
        var state = await App.Engine.SendAsync("settings");
        values = state.GetProperty("values");
        var sections = state.GetProperty("sections").Deserialize<List<SettingsSection>>(AkaruiJson.Options)!;
        var section = sections.First(section => section.Id == sectionId);

        return CreateSection(section with { Title = "" });
    }

    private StackPanel CreateSection(SettingsSection section)
    {
        var column = Ui.Column(4);

        if (section.Title != "")
        {
            column.Children.Add(Ui.Heading(section.Title, Theme));
        }

        if (section.Explanation != "")
        {
            var explanation = Ui.Muted(section.Explanation, Theme);
            explanation.Margin = new Thickness(0, 0, 0, 8);
            column.Children.Add(explanation);
        }

        foreach (var setting in section.Settings)
        {
            column.Children.Add(CreateSettingRow(setting));
        }

        return column;
    }

    private JsonElement ReadValue(SettingDescription setting)
    {
        return values.GetProperty(setting.Group).GetProperty(setting.Key);
    }

    /// <summary>The title and description on the left, the control on the right (or below, if wide).</summary>
    private Grid CreateSettingRow(SettingDescription setting)
    {
        var control = CreateControl(setting);
        var isWide = setting.Control.Type is "multiple-choice" or "palette";
        var row = new Grid { ColumnSpacing = 16, RowSpacing = 8, MinHeight = Theme.RowHeight, Padding = new Thickness(0, 6, 0, 6) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var label = Ui.Column(0, Ui.Text(setting.Title, Theme));

        if (setting.Description != "")
        {
            label.Children.Add(Ui.Muted(setting.Description, Theme, Ui.CaptionSize));
        }

        label.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(control, setting.Title);

        if (isWide)
        {
            Grid.SetRow(control, 1);
            Grid.SetColumnSpan(control, 2);
        }
        else
        {
            Grid.SetColumn(control, 1);
            control.VerticalAlignment = VerticalAlignment.Center;
        }

        row.Children.Add(label);
        row.Children.Add(control);

        return row;
    }

    private FrameworkElement CreateControl(SettingDescription setting)
    {
        return setting.Control.Type switch
        {
            "toggle" => CreateToggle(setting),
            "choice" => CreateChoice(setting),
            "multiple-choice" => CreateMultipleChoice(setting),
            "slider" => CreateSlider(setting),
            "voice" => CreateVoiceChoice(setting),
            "palette" => CreatePaletteChoice(setting),
            _ => Ui.Muted($"Unknown control {setting.Control.Type}", Theme),
        };
    }

    private async Task ChangeAsync(SettingDescription setting, object value)
    {
        try
        {
            await App.ChangeSettingAsync(setting.Group, setting.Key, value);
            var state = await App.Engine.SendAsync("settings");
            values = state.GetProperty("values");
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("This setting could not be changed", error);
        }
    }

    // Controls

    private ToggleSwitch CreateToggle(SettingDescription setting)
    {
        var toggle = new ToggleSwitch { IsOn = ReadValue(setting).GetBoolean(), OnContent = "", OffContent = "", MinWidth = 0 };
        toggle.Toggled += async (_, _) => await ChangeAsync(setting, toggle.IsOn);

        return toggle;
    }

    private ComboBox CreateChoice(SettingDescription setting)
    {
        var currentValue = ReadValue(setting).GetRawText();
        var choices = setting.Control.Choices!;
        var comboBox = new ComboBox { MinWidth = 200 };

        foreach (var choice in choices)
        {
            comboBox.Items.Add(new ComboBoxItem { Content = choice.Label, Tag = choice });
        }

        var currentIndex = choices.ToList().FindIndex(choice => choice.Value.GetRawText() == currentValue);
        comboBox.SelectedIndex = Math.Max(0, currentIndex);
        comboBox.SelectionChanged += async (_, _) =>
        {
            var chosen = (Choice)((ComboBoxItem)comboBox.SelectedItem).Tag;
            await ChangeAsync(setting, chosen.Value);
        };

        return comboBox;
    }

    private WrapPanel CreateMultipleChoice(SettingDescription setting)
    {
        var chosenValues = ReadValue(setting).EnumerateArray().Select(value => value.GetRawText()).ToHashSet();
        var boxes = new List<(CheckBox Box, Choice Choice)>();
        var panel = new WrapPanel { Spacing = 16 };

        foreach (var choice in setting.Control.Choices!)
        {
            var box = new CheckBox { Content = choice.Label, IsChecked = chosenValues.Contains(choice.Value.GetRawText()), MinWidth = 0 };
            boxes.Add((box, choice));
            panel.Children.Add(box);
        }

        foreach (var (box, _) in boxes)
        {
            box.Click += async (_, _) => await ChangeMultipleChoiceAsync(setting, boxes, box);
        }

        return panel;
    }

    private async Task ChangeMultipleChoiceAsync(SettingDescription setting, List<(CheckBox Box, Choice Choice)> boxes, CheckBox changedBox)
    {
        var checkedChoices = boxes.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Choice.Value).ToList();
        var mustKeepOne = setting.Control.AtLeastOne == true && checkedChoices.Count == 0;

        if (mustKeepOne)
        {
            changedBox.IsChecked = true;

            return;
        }

        await ChangeAsync(setting, checkedChoices);
    }

    private StackPanel CreateSlider(SettingDescription setting)
    {
        var control = setting.Control;
        var value = ReadValue(setting).GetDouble();
        var valueText = Ui.Text(FormatSliderValue(value, control.Format), Theme);
        valueText.MinWidth = 56;
        valueText.VerticalAlignment = VerticalAlignment.Center;

        var slider = new Slider
        {
            Minimum = control.Minimum ?? 0,
            Maximum = control.Maximum ?? 1,
            StepFrequency = control.Step ?? 1,
            Value = value,
            Width = 220,
            IsThumbToolTipEnabled = false,
        };

        slider.ValueChanged += (_, args) => valueText.Text = FormatSliderValue(args.NewValue, control.Format);
        slider.PointerCaptureLost += async (_, _) => await ChangeSliderAsync(setting, slider.Value);
        slider.KeyUp += async (_, _) => await ChangeSliderAsync(setting, slider.Value);

        return Ui.Row(12, slider, valueText);
    }

    /// <summary>Saves when the learner lets go, not at every step of the drag.</summary>
    private async Task ChangeSliderAsync(SettingDescription setting, double value)
    {
        var savedValue = ReadValue(setting).GetDouble();
        var step = setting.Control.Step ?? 1;
        var roundedValue = Math.Round(value / step) * step;
        var isWholeNumber = step >= 1;
        object valueToSend = isWholeNumber ? (int)Math.Round(roundedValue) : Math.Round(roundedValue, 2);
        var hasChanged = Math.Abs(savedValue - roundedValue) > step / 2;

        if (hasChanged)
        {
            await ChangeAsync(setting, valueToSend);
        }
    }

    private static string FormatSliderValue(double value, string? format)
    {
        return format switch
        {
            "percent" => $"{Math.Round(value * 100)}%",
            "speed" => $"{value:0.0}×",
            _ => $"{Math.Round(value)}",
        };
    }

    /// <summary>The Japanese voices of Windows. Without one, how to add it.</summary>
    private FrameworkElement CreateVoiceChoice(SettingDescription setting)
    {
        if (!App.Speech.IsAvailable)
        {
            var explanation = Ui.Muted("Windows has no Japanese voice yet.", Theme, Ui.CaptionSize);
            var addButton = Ui.QuietButton("Add a Japanese voice", async (_, _) => await global::Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:speech")));
            ToolTipService.SetToolTip(addButton, "Opens Windows Settings → Time & language → Speech. Choose Add voices, then Japanese.");
            var column = Ui.Column(4, explanation, addButton);
            column.HorizontalAlignment = HorizontalAlignment.Right;

            return column;
        }

        var currentVoice = ReadValue(setting).GetString() ?? "";
        var comboBox = new ComboBox { MinWidth = 220 };
        // The first choice is the app's own natural voice when it has one, else the first voice found.
        var defaultName = App.Speech.HasRecordedVoice ? "Akarui Natural Voice" : "Automatic";
        comboBox.Items.Add(new ComboBoxItem { Content = defaultName, Tag = "" });

        foreach (var voiceName in App.Speech.VoiceNames)
        {
            comboBox.Items.Add(new ComboBoxItem { Content = voiceName, Tag = voiceName });
        }

        var currentIndex = App.Speech.VoiceNames.ToList().IndexOf(currentVoice) + 1;
        comboBox.SelectedIndex = Math.Max(0, currentIndex);
        comboBox.SelectionChanged += async (_, _) =>
        {
            var voiceName = (string)((ComboBoxItem)comboBox.SelectedItem).Tag;
            await ChangeAsync(setting, voiceName);
            App.Say("にほんご");
        };

        return comboBox;
    }

    /// <summary>Round swatches in each palette's accent colour.</summary>
    private WrapPanel CreatePaletteChoice(SettingDescription setting)
    {
        var currentPalette = ReadValue(setting).GetString();
        var swatches = new WrapPanel { Spacing = 12 };

        foreach (var choice in setting.Control.Choices!)
        {
            var isChosen = choice.ValueText == currentPalette;
            var circle = new Ellipse { Width = 28, Height = 28, Fill = new SolidColorBrush(Theme.AccentOf(choice.ValueText, Theme.IsDark)) };
            var label = Ui.Text(choice.Label, Theme, Ui.CaptionSize);
            label.HorizontalAlignment = HorizontalAlignment.Center;

            var button = new Button
            {
                Content = Ui.Column(4, Ui.Centered(circle), label),
                Padding = new Thickness(8, 8, 8, 6),
                MinWidth = 76,
                CornerRadius = new CornerRadius(Theme.ControlRadius),
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(isChosen ? Theme.Accent : Microsoft.UI.Colors.Transparent),
                Background = new SolidColorBrush(isChosen ? Theme.AccentSoft : Microsoft.UI.Colors.Transparent),
            };

            AutomationProperties.SetName(button, choice.Label);
            AutomationProperties.SetItemStatus(button, isChosen ? "Chosen" : "");
            button.Click += async (_, _) => await ChangeAsync(setting, choice.Value);
            swatches.Children.Add(button);
        }

        return swatches;
    }

    // Data

    private StackPanel CreateDataSection()
    {
        var column = Ui.Column(10, Ui.Heading("Your data", Theme));
        column.Children.Add(Ui.Muted($"Progress is saved on this computer as you study, in {AppState.DataFolder}. Nothing is sent anywhere.", Theme));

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
        var message = Ui.Text("Every character, review and setting is removed from this computer. Export a backup first if you might want it back.", Theme);
        message.MaxWidth = 320;
        var eraseButton = Ui.PrimaryButton("Erase everything", async (_, _) =>
        {
            flyout.Hide();
            await App.Engine.SendAsync("progress.erase");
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

        if (!stop)
        {
            await SyncNowAsync();
        }

        await LoadAsync();
    }

    private async Task SyncNowAsync()
    {
        try
        {
            var result = await App.SyncIfConfiguredAsync();

            if (result is not null)
            {
                await ShowMessageAsync("Synced", result.DeviceFileText);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or EngineException)
        {
            await Navigator.ShowErrorAsync("Sync did not work", error);
        }
    }

    // About

    private StackPanel CreateAboutSection()
    {
        var column = Ui.Column(6, Ui.Heading("About", Theme));
        column.Children.Add(Ui.Muted("Akarui 3.0 for Windows. Kanji data: KANJIDIC2 and JMdict (EDRDG, CC BY-SA 4.0), stroke order: KanjiVG (Ulrich Apel, CC BY-SA 3.0), components: KRADFILE (CC BY-SA 4.0), example sentences: Tatoeba and the Tanaka Corpus (CC BY), font: Klee One (Fontworks, SIL OFL 1.1). Reading texts: each with its source and licence, shown under the text. Natural voice: VOICEVOX:四国めたん, with pitch accents from Kanjium (CC BY-SA 4.0), decoded with Concentus (BSD); other speech: the voices of Windows.", Theme, Ui.CaptionSize));
        column.Children.Add(Ui.Muted("Keys while studying: Enter continues · Esc ends the session · 1–9 choose an answer · 1–4 choose a rating · Space turns a card.", Theme, Ui.CaptionSize));

        return column;
    }

    // Dialogs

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
