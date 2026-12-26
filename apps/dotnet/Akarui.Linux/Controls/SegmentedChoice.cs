using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>A few mutually exclusive choices side by side, such as Kanji, Hiragana and Katakana.</summary>
public sealed class SegmentedChoice
{
    private readonly List<(string Value, Gtk.ToggleButton Button)> buttons = [];
    private bool isUpdating;

    public SegmentedChoice(string accessibleName, IReadOnlyList<Choice> choices, string chosenValue)
    {
        Widget = Gtk.Box.New(Gtk.Orientation.Horizontal, 2);
        Widget.AddCssClass("segmented");
        Widget.SetHalign(Gtk.Align.Center);
        Widget.SetTooltipText(accessibleName);

        Gtk.ToggleButton? firstButton = null;

        foreach (var choice in choices)
        {
            var button = Gtk.ToggleButton.NewWithLabel(choice.Label);
            button.SetGroup(firstButton);
            button.SetActive(choice.ValueText == chosenValue);
            firstButton ??= button;

            var value = choice.ValueText;
            button.OnToggled += (_, _) => OnToggled(button, value);
            button.OnClicked += (_, _) =>
            {
                if (NotifyOnReselection) Changed?.Invoke(value);
            };
            buttons.Add((value, button));
            Widget.Append(button);
        }
    }

    public Gtk.Box Widget { get; }

    /// <summary>Learn lets a click on the current alphabet turn an automatic choice into a manual one.</summary>
    public bool NotifyOnReselection { get; init; }

    public event Action<string>? Changed;

    private void OnToggled(Gtk.ToggleButton button, string value)
    {
        // Clicked covers both a new choice and a reselection; never report the same click twice.
        var isNewChoice = button.GetActive() && !isUpdating && !NotifyOnReselection;

        if (isNewChoice)
        {
            Changed?.Invoke(value);
        }
    }

    /// <summary>Shows a value as chosen without raising Changed.</summary>
    public void Show(string value)
    {
        isUpdating = true;

        foreach (var (buttonValue, button) in buttons)
        {
            button.SetActive(buttonValue == value);
        }

        isUpdating = false;
    }
}
