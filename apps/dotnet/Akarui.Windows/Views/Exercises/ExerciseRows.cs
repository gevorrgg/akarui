using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>The groups and rows Exercises is built from: rows that start a session and rows that open a page.</summary>
public static class ExerciseRows
{
    /// <summary>The line under an exercise's name, or why it cannot be started on this device.</summary>
    public const string NeedsJapaneseVoice = "Needs a Japanese voice on this device";

    /// <summary>A titled group of rows with a note under it, as the Mac's sections have.</summary>
    public static StackPanel Section(Theme theme, string? title, IEnumerable<UIElement> rows, string? footer)
    {
        var section = Ui.Column(8);
        if (!string.IsNullOrEmpty(title)) section.Children.Add(ListGroup.Heading(title, theme));
        section.Children.Add(FlatRows(rows, theme));

        if (footer is not null)
        {
            section.Children.Add(Note(theme, footer));
        }

        return section;
    }

    /// <summary>Reuse native list separators without the filled settings panel around them.</summary>
    public static Border FlatRows(IEnumerable<UIElement> rows, Theme theme)
    {
        var list = ListGroup.Box(rows, theme);
        list.Background = null;
        list.BorderThickness = new Thickness(0);
        list.Resources["ButtonBackgroundPointerOver"] = theme.Brush(Theme.Mix(theme.Page, theme.Ink, 0.05));
        list.Resources["ButtonBackgroundPressed"] = theme.Brush(Theme.Mix(theme.Page, theme.Ink, 0.09));
        return list;
    }

    /// <summary>The small text under a group that says what its settings do.</summary>
    public static TextBlock Note(Theme theme, string text)
    {
        var note = Ui.Muted(text, theme, Ui.CaptionSize);
        note.Margin = new Thickness(4, 0, 4, 0);

        return note;
    }

    /// <summary>A row that starts something when clicked: its icon, what it is, a badge, and a play sign.</summary>
    public static Button LaunchRow(Theme theme, UIElement icon, string title, string detail, string? badge, Action start)
    {
        var suffixes = new List<UIElement>();

        if (badge is not null)
        {
            suffixes.Add(Badge(theme, badge));
        }

        var play = Ui.Icon(Glyphs.Play, 11);
        play.Foreground = new SolidColorBrush(Theme.Mix(theme.Surface, theme.Ink, 0.35));
        suffixes.Add(play);

        var row = ListRow.Create(theme, title, detail, icon, suffixes, start, showsChevron: false, wrapText: true);
        AutomationProperties.SetName(row, $"Start {title}");
        ToolTipService.SetToolTip(row, $"Start {title}");

        return row;
    }

    private static Border Badge(Theme theme, string text) => new()
    {
        Child = Ui.Muted(text, theme, 12),
        Background = new SolidColorBrush(Theme.Mix(theme.Surface, theme.Ink, 0.08)),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(8, 1, 8, 2),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>What a launch row says under an exercise: its description, else what it trains.</summary>
    public static string LaunchDetail(ExerciseInfo exercise)
    {
        if (!exercise.CanBeHeard)
        {
            return NeedsJapaneseVoice;
        }

        return exercise.Description.Length > 0 ? exercise.Description : exercise.Trains;
    }

    /// <summary>
    /// Lays buttons over the end of a row that fills the width, so the row stays one big click target
    /// and the buttons still answer their own clicks.
    /// </summary>
    public static Grid WithButtonsAtTheEnd(Button row, params UIElement[] buttons)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var buttonRow = Ui.Row(2, buttons);
        buttonRow.VerticalAlignment = VerticalAlignment.Center;
        buttonRow.Margin = new Thickness(0, 0, 12, 0);
        Grid.SetColumn(buttonRow, 1);
        grid.Children.Add(row);
        grid.Children.Add(buttonRow);

        return grid;
    }
}

/// <summary>A row that opens a page: what it is, and its current value beside the arrow.</summary>
public sealed class LinkRow
{
    private readonly TextBlock valueText;

    public LinkRow(Theme theme, string title, string detail, string value, Action open)
    {
        valueText = ListRow.Detail(value, theme);
        Row = ListRow.Create(theme, title, detail, null, [valueText], open);
    }

    public Button Row { get; }

    /// <summary>Shows a new value beside the arrow, after the page it opens changed it.</summary>
    public void ShowValue(string value) => valueText.Text = value;
}

/// <summary>
/// The heart or the thumbs-down beside an exercise: an outline when not chosen, filled and coloured
/// when chosen.
/// </summary>
public sealed class PreferenceButton
{
    private readonly Theme theme;
    private readonly string glyph;
    private readonly string chosenGlyph;
    private readonly string verb;
    private readonly global::Windows.UI.Color chosenColor;

    /// <param name="verb">"Like" or "Dislike", for the tooltip and the name screen readers say.</param>
    public PreferenceButton(Theme theme, string glyph, string chosenGlyph, string verb, global::Windows.UI.Color chosenColor)
    {
        this.theme = theme;
        this.glyph = glyph;
        this.chosenGlyph = chosenGlyph;
        this.verb = verb;
        this.chosenColor = chosenColor;
        Button = new Button
        {
            Width = 32,
            Height = 32,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
    }

    public Button Button { get; }

    public void Show(bool isChosen, string exerciseName)
    {
        var icon = Ui.Icon(isChosen ? chosenGlyph : glyph, 15);
        icon.Foreground = new SolidColorBrush(isChosen ? chosenColor : Theme.Mix(theme.Surface, theme.Ink, 0.4));
        Button.Content = icon;
        var tooltip = isChosen ? $"{verb}d “{exerciseName}”. Click to undo." : $"{verb} “{exerciseName}”";
        ToolTipService.SetToolTip(Button, tooltip);
        AutomationProperties.SetName(Button, $"{verb} {exerciseName}");
    }
}
