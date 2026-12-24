using System.Globalization;
using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Settings, built from the engine's description of them, so that every setting shown is one the
/// engine knows, checks and applies. Below them: backup, synchronisation and erasing progress.
/// </summary>
public sealed class SettingsView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Settings";

    /// <summary>Kept across rebuilds, so that changing the theme does not jump back to the top.</summary>
    private static double lastScrollOffset;

    private JsonElement values;

    public override async Task LoadAsync()
    {
        var state = await App.Engine.SendAsync("settings");
        values = state.GetProperty("values");
        var sections = state.GetProperty("sections").Deserialize<List<SettingsSection>>(AkaruiJson.Options)!;

        var column = Ui.Column(Theme.Gap * 2);

        // The settings of every session are on the Exercises page, as on the Mac.
        foreach (var section in sections.Where(section => !section.IsForLearning))
        {
            column.Append(CreateSection(section));
        }

        column.Append(CreateDataSection());
        column.Append(CreateAboutSection());

        var page = Ui.Page(column, 760);
        var scrolling = page.GetVadjustment()!;
        scrolling.OnValueChanged += (_, _) => lastScrollOffset = scrolling.GetValue();
        SetContent(page);
        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            scrolling.SetValue(lastScrollOffset);

            return false;
        });
    }

    /// <summary>One group of the settings every session uses, for the Exercises page.</summary>
    public async Task<Gtk.Widget> CreateLearningSectionAsync(string sectionId)
    {
        var state = await App.Engine.SendAsync("settings");
        values = state.GetProperty("values");
        var sections = state.GetProperty("sections").Deserialize<List<SettingsSection>>(AkaruiJson.Options)!;
        var section = sections.First(section => section.Id == sectionId);

        return CreateSection(section with { Title = "" });
    }

    private Adw.PreferencesGroup CreateSection(SettingsSection section)
    {
        var group = Adw.PreferencesGroup.New();
        group.SetTitle(Ui.Escape(section.Title));
        group.SetDescription(Ui.Escape(section.Explanation));

        foreach (var setting in section.Settings)
        {
            group.Add(CreateSettingRow(setting));
        }

        return group;
    }

    private JsonElement ReadValue(SettingDescription setting)
    {
        return values.GetProperty(setting.Group).GetProperty(setting.Key);
    }

    private Gtk.Widget CreateSettingRow(SettingDescription setting)
    {
        return setting.Control.Type switch
        {
            "toggle" => CreateToggle(setting),
            "choice" => CreateChoice(setting),
            "multiple-choice" => CreateMultipleChoice(setting),
            "slider" => CreateSlider(setting),
            "voice" => CreateVoiceChoice(setting),
            "palette" => CreatePaletteChoice(setting),
            _ => CreateActionRow(setting, Ui.Muted($"Unknown control {setting.Control.Type}")),
        };
    }

    private static Adw.ActionRow CreateActionRow(SettingDescription setting, Gtk.Widget? suffix)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(setting.Title));
        row.SetSubtitle(Ui.Escape(setting.Description));

        if (suffix is not null)
        {
            suffix.SetValign(Gtk.Align.Center);
            row.AddSuffix(suffix);
        }

        return row;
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

    private Adw.SwitchRow CreateToggle(SettingDescription setting)
    {
        var row = Adw.SwitchRow.New();
        row.SetTitle(Ui.Escape(setting.Title));
        row.SetSubtitle(Ui.Escape(setting.Description));
        row.SetActive(ReadValue(setting).GetBoolean());
        row.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() == "active")
            {
                await ChangeAsync(setting, row.GetActive());
            }
        };

        return row;
    }

    private Adw.ComboRow CreateChoice(SettingDescription setting)
    {
        var currentValue = ReadValue(setting).GetRawText();
        var choices = setting.Control.Choices!;
        var labels = choices.Select(choice => choice.Label).ToArray();
        var currentIndex = choices.ToList().FindIndex(choice => choice.Value.GetRawText() == currentValue);

        var row = Adw.ComboRow.New();
        row.SetTitle(Ui.Escape(setting.Title));
        row.SetSubtitle(Ui.Escape(setting.Description));
        row.SetModel(Gtk.StringList.New(labels));
        row.SetSelected((uint)Math.Max(0, currentIndex));
        row.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() == "selected")
            {
                var chosen = choices[(int)row.GetSelected()];
                await ChangeAsync(setting, chosen.Value);
            }
        };

        return row;
    }

    /// <summary>An expanding row with one check box per choice; its subtitle lists what is chosen.</summary>
    private Adw.ExpanderRow CreateMultipleChoice(SettingDescription setting)
    {
        var chosenValues = ReadValue(setting).EnumerateArray().Select(value => value.GetRawText()).ToHashSet();
        var boxes = new List<(Gtk.CheckButton Box, Choice Choice)>();

        var row = Adw.ExpanderRow.New();
        row.SetTitle(Ui.Escape(setting.Title));

        foreach (var choice in setting.Control.Choices!)
        {
            var box = Gtk.CheckButton.New();
            box.SetActive(chosenValues.Contains(choice.Value.GetRawText()));
            box.SetValign(Gtk.Align.Center);
            boxes.Add((box, choice));

            var choiceRow = Adw.ActionRow.New();
            choiceRow.SetTitle(Ui.Escape(choice.Label));
            choiceRow.AddPrefix(box);
            choiceRow.SetActivatableWidget(box);
            row.AddRow(choiceRow);
        }

        foreach (var (box, _) in boxes)
        {
            box.OnToggled += async (_, _) =>
            {
                await ChangeMultipleChoiceAsync(setting, boxes, box);
                row.SetSubtitle(DescribeChosen(setting, boxes));
            };
        }

        row.SetSubtitle(DescribeChosen(setting, boxes));

        return row;
    }

    private static string DescribeChosen(SettingDescription setting, List<(Gtk.CheckButton Box, Choice Choice)> boxes)
    {
        var chosenLabels = boxes.Where(pair => pair.Box.GetActive()).Select(pair => pair.Choice.Label);
        var chosenText = string.Join(", ", chosenLabels);
        var hasDescription = setting.Description != "";
        var text = hasDescription ? $"{chosenText} · {setting.Description}" : chosenText;

        return Ui.Escape(text);
    }

    private bool isRestoringCheckBox;

    private async Task ChangeMultipleChoiceAsync(SettingDescription setting, List<(Gtk.CheckButton Box, Choice Choice)> boxes, Gtk.CheckButton changedBox)
    {
        if (isRestoringCheckBox)
        {
            return;
        }

        var checkedChoices = boxes.Where(pair => pair.Box.GetActive()).Select(pair => pair.Choice.Value).ToList();
        var mustKeepOne = setting.Control.AtLeastOne == true && checkedChoices.Count == 0;

        if (mustKeepOne)
        {
            isRestoringCheckBox = true;
            changedBox.SetActive(true);
            isRestoringCheckBox = false;

            return;
        }

        await ChangeAsync(setting, checkedChoices);
    }

    private Adw.ActionRow CreateSlider(SettingDescription setting)
    {
        var control = setting.Control;
        var value = ReadValue(setting).GetDouble();
        var valueText = Ui.Text(FormatSliderValue(value, control.Format));
        valueText.SetSizeRequest(56, -1);

        var slider = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, control.Minimum ?? 0, control.Maximum ?? 1, control.Step ?? 1);
        Ui.PassScrollingOn(slider);
        slider.SetValue(value);
        slider.SetSizeRequest(220, -1);
        slider.SetDrawValue(false);
        slider.OnValueChanged += (_, _) => valueText.SetText(FormatSliderValue(slider.GetValue(), control.Format));

        // Saved when the learner lets go or stops pressing keys, not at every step of a drag.
        var release = Gtk.GestureClick.New();
        release.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        release.OnStopped += async (_, _) => await ChangeSliderAsync(setting, slider.GetValue());
        release.OnReleased += async (_, _) => await ChangeSliderAsync(setting, slider.GetValue());
        slider.AddController(release);

        var keys = Gtk.EventControllerKey.New();
        keys.OnKeyReleased += async (_, _) => await ChangeSliderAsync(setting, slider.GetValue());
        slider.AddController(keys);

        return CreateActionRow(setting, Ui.Row(12, slider, valueText));
    }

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
            "speed" => $"{value.ToString("0.0", CultureInfo.CurrentCulture)}×",
            _ => $"{Math.Round(value)}",
        };
    }

    /// <summary>The Japanese voices found on this computer. Without one, what to install.</summary>
    private Gtk.Widget CreateVoiceChoice(SettingDescription setting)
    {
        if (!App.Speech.IsAvailable)
        {
            var row = CreateActionRow(setting, null);
            row.SetSubtitle(Ui.Escape(JapaneseSpeech.InstallAdvice));
            row.SetSubtitleSelectable(true);

            return row;
        }

        var voiceNames = App.Speech.VoiceNames;
        var currentVoice = ReadValue(setting).GetString() ?? "";
        // The first choice is the app's own natural voice when it has one, else the first voice found.
        var defaultName = App.Speech.HasRecordedVoice ? "Akarui Natural Voice" : "Automatic";
        string[] labels = [defaultName, .. voiceNames];
        var currentIndex = voiceNames.ToList().IndexOf(currentVoice) + 1;

        var comboRow = Adw.ComboRow.New();
        comboRow.SetTitle(Ui.Escape(setting.Title));
        comboRow.SetSubtitle(Ui.Escape(setting.Description));
        comboRow.SetModel(Gtk.StringList.New(labels));
        comboRow.SetSelected((uint)Math.Max(0, currentIndex));
        comboRow.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() != "selected")
            {
                return;
            }

            var selectedIndex = (int)comboRow.GetSelected();
            var voiceName = selectedIndex == 0 ? "" : voiceNames[selectedIndex - 1];
            await ChangeAsync(setting, voiceName);
            App.Say("にほんご");
        };

        return comboRow;
    }

    /// <summary>Round swatches in each palette's accent colour.</summary>
    private Adw.ActionRow CreatePaletteChoice(SettingDescription setting)
    {
        var currentPalette = ReadValue(setting).GetString();
        var swatches = Ui.Row(8);
        Gtk.ToggleButton? firstSwatch = null;

        foreach (var choice in setting.Control.Choices!)
        {
            var accent = ThemeTokens.AccentOf(choice.ValueText, Theme.IsDark);
            var swatch = Gtk.ToggleButton.New();
            swatch.AddCssClass("swatch");
            swatch.SetTooltipText(choice.Label);
            swatch.SetGroup(firstSwatch);
            firstSwatch ??= swatch;
            swatch.SetActive(choice.ValueText == currentPalette);
            swatch.SetValign(Gtk.Align.Center);

            var circle = Gtk.DrawingArea.New();
            circle.SetContentWidth(26);
            circle.SetContentHeight(26);
            circle.SetDrawFunc((_, context, width, height) =>
            {
                Rgba.Parse(accent).Use(context);
                context.Arc(width / 2.0, height / 2.0, Math.Min(width, height) / 2.0, 0, 2 * Math.PI);
                context.Fill();
            });
            swatch.SetChild(circle);

            var value = choice.Value;
            swatch.OnToggled += async (_, _) =>
            {
                if (swatch.GetActive())
                {
                    await ChangeAsync(setting, value);
                }
            };

            swatches.Append(swatch);
        }

        return CreateActionRow(setting, swatches);
    }

    // Data

    private Adw.PreferencesGroup CreateDataSection()
    {
        var group = Adw.PreferencesGroup.New();
        group.SetTitle("Your data");
        group.SetDescription(Ui.Escape($"Progress is saved on this computer as you study, in {AppState.DataFolder}. Nothing is sent anywhere."));

        group.Add(CreateButtonRow("Export a backup", "A file with every character and review", "Export…", ExportBackupAsync));
        group.Add(CreateButtonRow("Restore a backup", "Replaces the progress on this computer", "Restore…", ImportBackupAsync));
        group.Add(CreateSyncRow());
        group.Add(CreateButtonRow("Erase all progress", "Every character, review and setting", "Erase…", EraseProgressAsync, isDestructive: true));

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

            FileWriting.WriteAtomically(path, backup.Text);
            Navigator.ShowToast($"Backup saved: {backup.CharacterCount} characters and all reviews");
        }
        catch (GLib.GException)
        {
            // The learner closed the dialog.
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
                await App.ReloadSettingsAsync();
                App.AnnounceReplacedProgress();
                Navigator.ShowToast("Backup restored");
            }
        }
        catch (GLib.GException)
        {
            // The learner closed the dialog.
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("This file cannot be restored", error);
        }
    }

    private async Task EraseProgressAsync()
    {
        var body = "Every character, review and setting is removed from this computer. Export a backup first if you might want it back.";
        var isConfirmed = await Navigator.ConfirmAsync("Erase all progress?", body, "Erase everything", isDestructive: true);

        if (isConfirmed)
        {
            await App.Engine.SendAsync("progress.erase");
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
                Navigator.ShowToast(result.DeviceFileText);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or EngineException)
        {
            await Navigator.ShowErrorAsync("Sync did not work", error);
        }
    }

    // About

    private static Gtk.Box CreateAboutSection()
    {
        var column = Ui.Column(6, Ui.Heading("About"));
        column.Append(Ui.Muted("Akarui 3.0 for Linux. Kanji data: KANJIDIC2 and JMdict (EDRDG, CC BY-SA 4.0), stroke order: KanjiVG (Ulrich Apel, CC BY-SA 3.0), components: KRADFILE (CC BY-SA 4.0), example sentences: Tatoeba and the Tanaka Corpus (CC BY), font: Klee One (Fontworks, SIL OFL 1.1). Reading texts: each with its source and licence, shown under the text. Natural voice: speech generated with Kokoro-82M by hexgrad (Apache License 2.0), decoded with Concentus (BSD); other speech: Open JTalk (BSD) or eSpeak NG (GPL), when installed.", "caption-text"));
        column.Append(Ui.Muted("Keys while studying: Enter continues · Esc ends the session · 1–9 choose an answer · 1–4 choose a rating · Space turns a card.", "caption-text"));

        return column;
    }
}
