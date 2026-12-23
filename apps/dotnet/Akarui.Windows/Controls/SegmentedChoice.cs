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

    public SegmentedChoice(string name, IEnumerable<Choice> choices, string chosenValue, Theme theme)
    {
        this.theme = theme;
        Value = chosenValue;

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };

        foreach (var choice in choices)
        {
            var button = CreateButton(choice);
            buttons.Add(button);
            row.Children.Add(button);
        }

        var frame = new Border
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

    public event Action<string>? Changed;

    private Button CreateButton(Choice choice)
    {
        var button = new Button
        {
            Content = choice.Label,
            Tag = choice.ValueText,
            Padding = new Thickness(16, 6, 16, 7),
            CornerRadius = new CornerRadius(Theme.ControlRadius),
            BorderThickness = new Thickness(0),
            MinWidth = 72,
        };

        button.Click += (_, _) => Choose((string)button.Tag);

        return button;
    }

    private void Choose(string value)
    {
        var hasChanged = value != Value;
        Value = value;
        ShowChosen();

        if (hasChanged)
        {
            Changed?.Invoke(value);
        }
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
