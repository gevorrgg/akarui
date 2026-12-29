using Akarui.Shared;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views.Reading;

/// <summary>
/// Quick Reading: Find a Text picks the text of the library that suits the learner best now; each
/// further press skips previous suggestions until all matching texts have been shown.
/// </summary>
public sealed class QuickReadingPanel
{
    private readonly AppState app;
    private readonly ReadingState reading;
    private readonly Action<ReadingTextSummary> open;
    private readonly StackPanel result = Ui.Column(10);
    private readonly Border divider;
    private readonly Button findButton;
    private readonly TextBlock findLabel = new() { Text = "Find a Text", FontSize = Ui.BodySize };
    private readonly FontIcon findIcon = Ui.Icon(Glyphs.Search, 14);
    private bool isChoosing;

    public QuickReadingPanel(AppState app, ReadingState reading, Action<ReadingTextSummary> open)
    {
        this.app = app;
        this.reading = reading;
        this.open = open;
        var theme = app.Theme;

        findButton = Ui.PrimaryButton("", (_, _) => _ = FindAsync());
        findButton.Content = Ui.Row(8, findIcon, findLabel);
        findButton.HorizontalAlignment = HorizontalAlignment.Left;
        AutomationProperties.SetName(findButton, "Find a Text");

        var heading = Ui.Column(4, Ui.Heading("Quick Reading", theme), Ui.Muted("Picks a text from the library that suits what you know now.", theme));
        divider = Ui.Divider(theme);
        divider.Visibility = Visibility.Collapsed;
        result.Visibility = Visibility.Collapsed;

        Element = Ui.Surface(Ui.Column(14, heading, findButton, CreateMenus(), divider, result), theme.Surface, radius: 16, padding: 20);
        Element.BorderBrush = new SolidColorBrush(theme.Ghost);
        Element.BorderThickness = new Thickness(1);

        reading.Suggestions.Restore(Choices);
        if (reading.Suggestions.HasResult)
        {
            ShowChoice();
        }
    }

    public Border Element { get; }

    private ReadingPreferences Choices => app.Preferences.Reading;

    private void Save(Func<ReadingPreferences, ReadingPreferences> change)
    {
        var updated = change(Choices);
        if (updated == Choices)
        {
            return;
        }

        app.SavePreferences(app.Preferences with { Reading = updated });
        reading.Suggestions.Restore(updated);
        findLabel.Text = "Find a Text";
        AutomationProperties.SetName(findButton, findLabel.Text);
        findIcon.Glyph = Glyphs.Search;
        divider.Visibility = Visibility.Collapsed;
        result.Visibility = Visibility.Collapsed;
    }

    private UIElement CreateMenus()
    {
        var categories = reading.Categories;
        var topic = Menu(["Any Topic", .. categories.Select(category => category.Name)],
            categories.ToList().FindIndex(category => category.Id == Choices.QuickCategory) + 1, "Topic",
            index => Save(choices => choices with { QuickCategory = index > 0 ? categories[index - 1].Id : "" }));

        var levels = ReadingLevels.All;
        var level = Menu(["Automatic difficulty", .. levels.Select(entry => entry.Label())],
            levels.ToList().FindIndex(entry => entry.Raw() == Choices.QuickLevel) + 1, "Difficulty",
            index => Save(choices => choices with { QuickLevel = index > 0 ? levels[index - 1].Raw() : -1 }));

        var lengths = Enum.GetValues<QuickReadingLength>();
        var length = Menu(lengths.Select(entry => entry == QuickReadingLength.Automatic ? "Automatic length" : entry.Label()).ToArray(),
            Array.IndexOf(lengths, QuickReadingLengths.FromRaw(Choices.QuickLength)), "Length",
            index => Save(choices => choices with { QuickLength = lengths[index].Raw() }));

        var scripts = Enum.GetValues<ReadingScript>();
        var script = Menu(scripts.Select(entry => entry == ReadingScript.Any ? "Any script" : entry.Label()).ToArray(),
            Array.IndexOf(scripts, ReadingScripts.FromRaw(Choices.QuickScript)), "Script",
            index => Save(choices => choices with { QuickScript = scripts[index].Raw() }));

        return Ui.WrappingRow(8, [topic, level, length, script]);
    }

    public static ComboBox Menu(string[] labels, int chosen, string name, Action<int> choose)
    {
        var menu = new ComboBox { MinWidth = 150 };

        foreach (var label in labels)
        {
            menu.Items.Add(label);
        }

        menu.SelectedIndex = Math.Max(0, chosen);
        AutomationProperties.SetName(menu, name);
        ToolTipService.SetToolTip(menu, name);
        menu.SelectionChanged += (_, _) =>
        {
            if (menu.SelectedIndex >= 0)
            {
                choose(menu.SelectedIndex);
            }
        };

        return menu;
    }

    private async Task FindAsync()
    {
        var library = reading.Library;

        if (library is null || isChoosing)
        {
            return;
        }

        isChoosing = true;
        findButton.IsEnabled = false;
        result.Opacity = 0.5;
        result.IsHitTestVisible = false;

        try
        {
            var current = await reading.Suggestions.FindAsync(async (settings, skipped) =>
            {
                if (reading.Profile.Strengths.Count == 0)
                {
                    await reading.ReloadProfileAsync(app.Engine);
                }

                return await QuickReading.ChooseAsync(library, reading.Profile, reading.HistorySnapshot, settings, skipped);
            });
            if (current)
            {
                ShowChoice();
            }
        }
        finally
        {
            isChoosing = false;
            findButton.IsEnabled = true;
            result.Opacity = 1;
            result.IsHitTestVisible = true;
        }
    }

    private void ShowChoice()
    {
        var choice = reading.Suggestions.Choice;
        var theme = app.Theme;
        result.Children.Clear();
        divider.Visibility = Visibility.Visible;
        result.Visibility = Visibility.Visible;

        if (choice is null)
        {
            findLabel.Text = "Find a Text";
            result.Children.Add(Ui.Muted("No text matches all these filters. Try Any Topic, a different level or Automatic length.", theme));

            return;
        }

        findLabel.Text = "Another Text";
        AutomationProperties.SetName(findButton, findLabel.Text);
        findIcon.Glyph = Glyphs.Sync;

        var text = choice.Text;
        var title = Ui.Japanese(text.Title, theme, 24);
        var badge = ReadingView.LevelBadge(text.Level, theme);
        badge.VerticalAlignment = VerticalAlignment.Center;
        var titleRow = Ui.Row(10, title, badge);

        var about = new List<string> { text.IsHiraganaMode ? "Hiragana Only" : text.Author };

        if (reading.CategoryName(text.PrimaryCategory) is string category)
        {
            about.Add(category);
        }

        about.Add($"{text.ReadingMinutes} min");

        var excerpt = Ui.Japanese(text.Excerpt, theme, 15);
        excerpt.MaxLines = 2;
        excerpt.TextTrimming = TextTrimming.CharacterEllipsis;

        var reasons = Ui.Column(2);

        foreach (var reason in choice.Reasons)
        {
            reasons.Children.Add(Ui.Muted(reason, theme, Ui.CaptionSize));
        }

        result.Children.Add(Ui.Column(4, titleRow, Ui.Muted(string.Join(" · ", about), theme)));
        result.Children.Add(excerpt);
        result.Children.Add(reasons);

        if (choice.IsHarderThanWanted)
        {
            var warning = Ui.Icon("\uE7BA", 14);
            warning.Foreground = new SolidColorBrush(theme.Fair);
            result.Children.Add(Ui.Row(8, warning, Ui.Text("This may be more challenging than you prefer: it is the closest text the library has.", theme, Ui.CaptionSize)));
        }

        // The same colour as Find a Text, as on the Mac.
        var readButton = Ui.PrimaryButton("Read", (_, _) => open(text));
        readButton.HorizontalAlignment = HorizontalAlignment.Left;
        result.Children.Add(readButton);
    }
}
