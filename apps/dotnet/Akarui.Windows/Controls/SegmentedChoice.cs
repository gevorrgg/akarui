using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Controls;

/// <summary>A row of joined buttons of which exactly one is chosen, as for Kanji · Hiragana · Katakana.</summary>
public sealed class SegmentedChoice : UserControl
{
    private readonly List<Button> buttons = [];
    private readonly Theme theme;
    private readonly Border frame;
    private ComboBox? collapsed;

    public SegmentedChoice(string name, IEnumerable<Choice> choices, string chosenValue, Theme theme, bool compact = false)
    {
        this.theme = theme;
        Value = chosenValue;

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };

        foreach (var choice in choices)
        {
            var button = CreateButton(choice, compact);
            buttons.Add(button);
            row.Children.Add(button);
        }

        frame = new Border
        {
            Child = row,
            Background = new SolidColorBrush(theme.AccentSoft),
            CornerRadius = new CornerRadius(Theme.ControlRadius + 3),
            Padding = new Thickness(3),
        };

        AutomationProperties.SetName(this, name);
        Content = frame;
        ShowChosen();
    }

    public string Value { get; private set; }

    /// <summary>Learn lets a click on the current alphabet turn an automatic choice into a manual one.</summary>
    public bool NotifyOnReselection { get; init; }

    public event Action<string>? Changed;

    private Button CreateButton(Choice choice, bool compact)
    {
        var button = new Button
        {
            Content = choice.Label,
            Tag = choice.ValueText,
            Padding = compact ? new Thickness(8, 6, 8, 7) : new Thickness(16, 6, 16, 7),
            CornerRadius = new CornerRadius(Theme.ControlRadius),
            BorderThickness = new Thickness(0),
            MinWidth = compact ? 0 : 72,
        };

        button.Click += (_, _) => Choose((string)button.Tag);

        return button;
    }

    /// <summary>Keep a full row of buttons when it fits, otherwise use an equivalent native menu.</summary>
    public void Fit(double availableWidth)
    {
        if (availableWidth <= 0)
        {
            return;
        }

        frame.Measure(new global::Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var narrow = frame.DesiredSize.Width > availableWidth;
        if (narrow && collapsed is null)
        {
            var menu = new ComboBox { ItemsSource = buttons.Select(button => button.Content).ToArray() };
            AutomationProperties.SetName(menu, AutomationProperties.GetName(this));
            menu.SelectionChanged += (_, _) =>
            {
                if (menu.SelectedIndex >= 0 && buttons[menu.SelectedIndex].Tag is string selected && selected != Value)
                {
                    Choose(selected);
                }
            };
            collapsed = menu;
        }

        if (narrow)
        {
            collapsed!.SelectedIndex = buttons.FindIndex(button => (string)button.Tag == Value);
            Content = collapsed;
        }
        else
        {
            Content = frame;
        }
    }

    private void Choose(string value)
    {
        var hasChanged = value != Value;
        Show(value);

        if (hasChanged || NotifyOnReselection)
        {
            Changed?.Invoke(value);
        }
    }

    /// <summary>Shows a value as chosen without raising Changed.</summary>
    public void Show(string value)
    {
        Value = value;
        if (collapsed is not null)
        {
            collapsed.SelectedIndex = buttons.FindIndex(button => (string)button.Tag == value);
        }
        ShowChosen();
    }

    private void ShowChosen()
    {
        foreach (var button in buttons)
        {
            var isChosen = (string)button.Tag == Value;
            AutomationProperties.SetItemStatus(button, isChosen ? "Chosen" : "");
            button.Foreground = new SolidColorBrush(isChosen ? theme.Ink : theme.Muted);
            button.Background = new SolidColorBrush(isChosen ? theme.Surface : Microsoft.UI.Colors.Transparent);
        }
    }
}
