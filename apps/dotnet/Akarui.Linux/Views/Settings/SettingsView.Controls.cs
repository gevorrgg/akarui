using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Speech;

namespace Akarui.Linux.Views;

/// <summary>The control of each kind of setting: switch, choice, check boxes, slider, voice and palette.</summary>
public sealed partial class SettingsView
{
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

    /// <summary>True while a check box is ticked again in code, so that this is not taken as a change.</summary>
    private bool isRestoringCheckBox;

    /// <summary>Saves the ticked choices; a setting that needs at least one keeps the last box ticked.</summary>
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

    /// <summary>A slider with its value beside it.</summary>
    private Adw.ActionRow CreateSlider(SettingDescription setting)
    {
        var control = setting.Control;
        var value = ReadValue(setting).GetDouble();
        var valueText = Ui.Text(SliderSetting.ValueText(control, value));
        valueText.SetSizeRequest(56, -1);

        var slider = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, control.Minimum ?? 0, control.Maximum ?? 1, control.Step ?? 1);
        Ui.PassScrollingOn(slider);
        slider.SetValue(value);
        slider.SetSizeRequest(220, -1);
        slider.SetDrawValue(false);
        slider.OnValueChanged += (_, _) => valueText.SetText(SliderSetting.ValueText(control, slider.GetValue()));

        // Saved when the learner lets go or stops pressing keys, not at every step of a drag.
        var release = Gtk.GestureClick.New();
        release.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        release.OnStopped += async (_, _) => await ChangeSliderAsync(setting, slider.GetValue());
        release.OnReleased += async (_, _) => await ChangeSliderAsync(setting, slider.GetValue());
        slider.AddController(release);

        var keys = Gtk.EventControllerKey.New();
        keys.OnKeyReleased += async (_, _) => await ChangeSliderAsync(setting, slider.GetValue());
        slider.AddController(keys);

        var column = Ui.Column(0, Ui.Row(12, slider, valueText));

        if (control.Recommended is double target && SliderSetting.RecommendationText(control) is string recommendation)
        {
            var reset = Ui.TextButton(recommendation, async () =>
            {
                slider.SetValue(target);
                await ChangeSliderAsync(setting, target);
            });
            reset.SetTooltipText($"Reset {setting.Title} to the recommended value");
            column.Append(reset);
        }

        return CreateActionRow(setting, column);
    }

    /// <summary>Saves where the slider stands, moved to its nearest step, unless that is the saved value.</summary>
    private async Task ChangeSliderAsync(SettingDescription setting, double value)
    {
        var savedValue = ReadValue(setting).GetDouble();
        var valueToSave = SliderSetting.ValueToSave(setting.Control, value, savedValue);

        if (valueToSave is not null)
        {
            await ChangeAsync(setting, valueToSave);
        }
    }

    /// <summary>The app's natural voices, then the Japanese voices found on this computer. Without any, what to install.</summary>
    private Gtk.Widget CreateVoiceChoice(SettingDescription setting)
    {
        if (!App.Speech.IsAvailable)
        {
            var row = CreateActionRow(setting, null);
            row.SetSubtitle(Ui.Escape(JapaneseSpeech.InstallAdvice));
            row.SetSubtitleSelectable(true);

            return row;
        }

        var entries = VoiceMenu.List(setting.Control.Choices ?? [], App.Speech.RecordedVoiceNames, App.Speech.VoiceNames);
        var currentVoice = ReadValue(setting).GetString() ?? "";

        var comboRow = Adw.ComboRow.New();
        comboRow.SetTitle(Ui.Escape(setting.Title));
        comboRow.SetSubtitle(Ui.Escape(setting.Description));
        comboRow.SetModel(Gtk.StringList.New(entries.Select(entry => entry.Label).ToArray()));
        comboRow.SetSelected((uint)VoiceMenu.IndexOf(entries, currentVoice));
        comboRow.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() != "selected")
            {
                return;
            }

            var chosenEntry = entries[(int)comboRow.GetSelected()];
            await ChangeAsync(setting, chosenEntry.Value);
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
}
