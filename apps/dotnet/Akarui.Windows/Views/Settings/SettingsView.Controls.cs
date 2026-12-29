using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Speech;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Ellipse = Microsoft.UI.Xaml.Shapes.Ellipse;

namespace Akarui.Windows.Views;

/// <summary>The control of each kind of setting: switch, choice, check boxes, slider, voice and palette.</summary>
public sealed partial class SettingsView
{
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

    /// <summary>Saves the ticked choices; a setting that needs at least one keeps the last box ticked.</summary>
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

    /// <summary>A slider with its value beside it; it saves when the learner lets go, not at every step of the drag.</summary>
    private StackPanel CreateSlider(SettingDescription setting)
    {
        var control = setting.Control;
        var value = ReadValue(setting).GetDouble();
        var valueText = Ui.Text(SliderSetting.ValueText(control, value), Theme);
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

        slider.ValueChanged += (_, args) => valueText.Text = SliderSetting.ValueText(control, args.NewValue);
        slider.PointerCaptureLost += async (_, _) => await ChangeSliderAsync(setting, slider.Value);
        slider.KeyUp += async (_, _) => await ChangeSliderAsync(setting, slider.Value);

        AutomationProperties.SetName(slider, setting.Title);
        var column = Ui.Column(0, Ui.Row(12, slider, valueText));

        if (control.Recommended is double target && SliderSetting.RecommendationText(control) is string recommendation)
        {
            var reset = Ui.TextButton(recommendation, async (_, _) =>
            {
                slider.Value = target;
                await ChangeSliderAsync(setting, target);
            });
            AutomationProperties.SetName(reset, $"Reset {setting.Title}. {recommendation}");
            column.Children.Add(reset);
            AutomationProperties.SetHelpText(slider, recommendation);
        }

        return column;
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

    /// <summary>The app's natural voices, then the Japanese voices of Windows. Without any, how to add one.</summary>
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

        var entries = VoiceMenu.List(setting.Control.Choices ?? [], App.Speech.RecordedVoiceNames, App.Speech.VoiceNames);
        var currentVoice = ReadValue(setting).GetString() ?? "";
        var comboBox = new ComboBox { MinWidth = 220 };

        foreach (var entry in entries)
        {
            comboBox.Items.Add(new ComboBoxItem { Content = entry.Label, Tag = entry.Value });
        }

        comboBox.SelectedIndex = VoiceMenu.IndexOf(entries, currentVoice);
        comboBox.SelectionChanged += async (_, _) =>
        {
            var voiceName = (string)((ComboBoxItem)comboBox.SelectedItem).Tag;
            await ChangeAsync(setting, voiceName);
            App.Say("にほんご");
        };

        return comboBox;
    }

    /// <summary>Round swatches in each palette's accent colour.</summary>
    private Grid CreatePaletteChoice(SettingDescription setting)
    {
        var currentPalette = ReadValue(setting).GetString();
        var swatches = new Grid { ColumnSpacing = 4, MaxWidth = 352, HorizontalAlignment = HorizontalAlignment.Left };

        foreach (var choice in setting.Control.Choices!)
        {
            var isChosen = choice.ValueText == currentPalette;
            var circle = new Ellipse { Width = 28, Height = 28, Fill = new SolidColorBrush(Theme.AccentOf(choice.ValueText, Theme.IsDark)) };
            var button = new Button
            {
                Content = circle,
                Padding = new Thickness(3),
                MinWidth = 0,
                Height = 38,
                CornerRadius = new CornerRadius(19),
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(isChosen ? Theme.Accent : Microsoft.UI.Colors.Transparent),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            };

            ToolTipService.SetToolTip(button, choice.Label);
            AutomationProperties.SetName(button, choice.Label);
            AutomationProperties.SetItemStatus(button, isChosen ? "Chosen" : "");
            button.Click += async (_, _) => await ChangeAsync(setting, choice.Value);
            Grid.SetColumn(button, swatches.ColumnDefinitions.Count);
            swatches.ColumnDefinitions.Add(new ColumnDefinition());
            swatches.Children.Add(button);
        }

        return swatches;
    }
}
