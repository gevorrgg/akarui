using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Akarui.Windows.Views;

/// <summary>
/// The rows of Exercise Settings: a switch, a number, a choice and a slider, each with its title and
/// description on the left, as in Settings. Each reports a change through the action it is given;
/// numbers and sliders report only once the value rests.
/// </summary>
public static class SettingRows
{
    /// <summary>How long a number must rest after − or + before it is saved.</summary>
    private static readonly TimeSpan NumberRestTime = TimeSpan.FromMilliseconds(400);

    /// <summary>How long a slider must rest before it is saved.</summary>
    private static readonly TimeSpan SliderRestTime = TimeSpan.FromMilliseconds(450);

    /// <summary>The title and description on the left, the control on the right.</summary>
    public static Grid SettingRow(Theme theme, string title, string description, UIElement control, UIElement? icon = null)
    {
        UIElement? descriptionText = description.Length > 0 ? Ui.Muted(description, theme, Ui.CaptionSize) : null;

        return SettingRow(theme, title, descriptionText, control, icon);
    }

    /// <summary>The title and a description that can change on the left, the control on the right.</summary>
    /// <param name="icon">A palette-tinted symbol before the title.</param>
    public static Grid SettingRow(Theme theme, string title, UIElement? description, UIElement control, UIElement? icon = null)
    {
        var row = new Grid { ColumnSpacing = 16, MinHeight = theme.RowHeight, Padding = new Thickness(16, 10, 12, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = Ui.Column(2, Ui.Text(title, theme));

        if (description is not null)
        {
            label.Children.Add(description);
        }

        label.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(icon is null ? label : IconBeforeLabel(icon, label));

        if (control is FrameworkElement controlElement)
        {
            controlElement.VerticalAlignment = VerticalAlignment.Center;
            NameForScreenReaders(controlElement, title);
        }

        Grid.SetColumn((FrameworkElement)control, 1);
        row.Children.Add(control);

        return row;
    }

    private static Grid IconBeforeLabel(UIElement icon, StackPanel label)
    {
        if (icon is FrameworkElement iconElement)
        {
            iconElement.Margin = new Thickness(0, 0, 12, 0);
            iconElement.VerticalAlignment = VerticalAlignment.Center;
        }

        var start = new Grid();
        start.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        start.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(label, 1);
        start.Children.Add(icon);
        start.Children.Add(label);
        start.VerticalAlignment = VerticalAlignment.Center;

        return start;
    }

    /// <summary>A control without a name of its own is read out by the title of its row.</summary>
    private static void NameForScreenReaders(FrameworkElement control, string title)
    {
        var hasOwnName = AutomationProperties.GetName(control) is { Length: > 0 };

        if (!hasOwnName)
        {
            AutomationProperties.SetName(control, title);
        }
    }

    public static Grid SwitchRow(Theme theme, string title, string description, bool isOn, Action<bool> change, UIElement? icon = null, Action<Action>? registerSwitchOff = null)
    {
        var toggle = new ToggleSwitch { IsOn = isOn, OnContent = "", OffContent = "", MinWidth = 0 };
        toggle.Toggled += (_, _) => change(toggle.IsOn);
        registerSwitchOff?.Invoke(() => toggle.IsOn = false);

        return SettingRow(theme, title, description, toggle, icon);
    }

    /// <summary>A number with − and +, saved when it rests, not at every step of a held button.</summary>
    public static Grid NumberRow(Theme theme, string title, string description, int value, int minimum, int maximum, int step, Action<int> change)
    {
        var box = new NumberBox
        {
            Value = value,
            Minimum = minimum,
            Maximum = maximum,
            SmallChange = step,
            LargeChange = step * 2,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            MinWidth = 130,
        };

        var rest = new RestingValue(value, NumberRestTime, change);
        box.ValueChanged += (_, _) => rest.Changed(() => ReadNumber(box, rest.SavedValue, minimum, maximum));

        return SettingRow(theme, title, description, box);
    }

    /// <summary>The whole number in the box; an emptied box shows the saved value again.</summary>
    private static int ReadNumber(NumberBox box, int savedValue, int minimum, int maximum)
    {
        if (double.IsNaN(box.Value))
        {
            box.Value = savedValue;

            return savedValue;
        }

        return (int)Math.Clamp(Math.Round(box.Value), minimum, maximum);
    }

    /// <summary>A menu of choices; the line under the title describes the one chosen.</summary>
    /// <param name="fixedDescription">A line that stays the same whichever is chosen, in place of the choices' own.</param>
    public static Grid ChoiceRow(Theme theme, string title, IReadOnlyList<NamedChoice> choices, string value, Action<string> change, string fixedDescription = "", UIElement? icon = null)
    {
        var box = new ComboBox { MinWidth = 180 };

        foreach (var choice in choices)
        {
            box.Items.Add(new ComboBoxItem { Content = choice.Label, Tag = choice.Value });
        }

        var chosenIndex = choices.ToList().FindIndex(choice => choice.Value == value);
        box.SelectedIndex = Math.Max(0, chosenIndex);

        var description = Ui.Muted("", theme, Ui.CaptionSize);

        void Describe(int index)
        {
            var choiceDescription = index >= 0 ? choices[index].Description : "";
            description.Text = fixedDescription.Length > 0 ? fixedDescription : choiceDescription;
            description.Visibility = description.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        Describe(chosenIndex);
        box.SelectionChanged += (_, _) =>
        {
            var index = box.SelectedIndex;
            var isAnotherChoice = index >= 0 && index < choices.Count && choices[index].Value != value;

            if (isAnotherChoice)
            {
                value = choices[index].Value;
                Describe(index);
                change(value);
            }
        };

        return SettingRow(theme, title, description, box, icon);
    }

    /// <summary>A slider up to 100 that saves once it rests, with its value beside the title.</summary>
    /// <param name="format">How the value beside the title reads, such as "50%".</param>
    public static StackPanel SliderRow(Theme theme, string title, string description, int value, int? recommended, int minimum, int step, Func<int, string> format, Action<int> commit)
    {
        var valueText = Ui.Text(format(value), theme);
        valueText.FontWeight = FontWeights.SemiBold;
        var heading = new Grid();
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(Ui.Text(title, theme));
        Grid.SetColumn(valueText, 1);
        heading.Children.Add(valueText);

        var column = Ui.Column(2, heading);

        if (description.Length > 0)
        {
            column.Children.Add(Ui.Muted(description, theme, Ui.CaptionSize));
        }

        var slider = new Slider { Minimum = minimum, Maximum = 100, StepFrequency = step, SnapsTo = SliderSnapsTo.StepValues, Value = value };
        AutomationProperties.SetName(slider, title);

        column.Children.Add(slider);
        column.Padding = new Thickness(16, 10, 16, 6);

        var rest = new RestingValue(value, SliderRestTime, commit);
        if (recommended is int target && SliderSetting.ShareRecommendationText(target) is string recommendation)
        {
            var reset = Ui.TextButton(recommendation, (_, _) =>
            {
                // A weight of zero means turn off the category, not its minimum slider position.
                if (target >= minimum)
                {
                    slider.Value = target;
                }

                rest.Restore(target);
            });
            AutomationProperties.SetName(reset, $"Reset {title}. {recommendation}");
            column.Children.Add(reset);
        }

        slider.ValueChanged += (_, _) =>
        {
            valueText.Text = format(RoundToStep(slider.Value, step));
            rest.Changed(() => RoundToStep(slider.Value, step));
        };

        return column;
    }

    private static int RoundToStep(double value, int step) => (int)(Math.Round(value / step) * step);

    /// <summary>
    /// Waits until a value has stopped changing for a moment, then reports it once if it differs
    /// from the value last reported.
    /// </summary>
    private sealed class RestingValue
    {
        private readonly DispatcherTimer timer;
        private readonly Action<int> report;
        private Func<int> readCurrentValue = () => 0;

        public RestingValue(int savedValue, TimeSpan restTime, Action<int> report)
        {
            SavedValue = savedValue;
            this.report = report;
            timer = new DispatcherTimer { Interval = restTime };
            timer.Tick += (_, _) => Rested();
        }

        /// <summary>The value last reported, or the first one.</summary>
        public int SavedValue { get; private set; }

        /// <summary>Starts the wait again; when it ends, the current value is read and reported if new.</summary>
        public void Changed(Func<int> readCurrentValue)
        {
            this.readCurrentValue = readCurrentValue;
            timer.Stop();
            timer.Start();
        }

        public void Restore(int value)
        {
            readCurrentValue = () => value;
            Rested();
        }

        private void Rested()
        {
            timer.Stop();
            var currentValue = readCurrentValue();

            if (currentValue == SavedValue)
            {
                return;
            }

            SavedValue = currentValue;
            report(currentValue);
        }
    }
}
