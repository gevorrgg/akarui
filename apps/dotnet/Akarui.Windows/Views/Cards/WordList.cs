using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>Aligned dictionary columns with native wrapping and a compact vertical layout at small widths.</summary>
internal static class WordList
{
    public static StackPanel Create(IReadOnlyList<CollectionEntry> entries, AppState app, INavigator navigator,
        Func<CollectionEntry, Task> open, Action changed)
    {
        var column = Ui.Column(4);
        foreach (var entry in entries)
        {
            var progress = new ProgressBar
            {
                Width = 52, HorizontalAlignment = HorizontalAlignment.Left, Maximum = 1, Value = entry.Strength ?? 0,
                Visibility = entry.Strength is null ? Visibility.Collapsed : Visibility.Visible,
            };
            ToolTipService.SetToolTip(progress, entry.IsIntroduced ? $"{entry.Strength:P0} strong" : "Not started");
            var openCard = new Button
            {
                Content = Ui.Column(4, Columns(entry, app.Theme), progress),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12, 8, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            WordPeek.Attach(openCard, entry, app.Theme, navigator, () => open(entry));
            var marks = MarkButtons.Create(entry.Mark, app, navigator, changed);
            marks.Spacing = 8;
            column.Children.Add(ExerciseRows.WithButtonsAtTheEnd(openCard, marks));
        }
        return column;
    }

    private static Grid Columns(CollectionEntry entry, Theme theme)
    {
        var spelling = Ui.Japanese(entry.Text, theme, 21);
        var reading = Ui.Muted(entry.SeparateReading, theme);
        var meaning = Ui.Text(entry.Meaning, theme);
        var line = new Grid { ColumnSpacing = 12, RowSpacing = 2 };
        var labels = new[] { spelling, reading, meaning };
        foreach (var label in labels)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            line.Children.Add(label);
        }

        void Fit(bool narrow)
        {
            for (var index = 0; index < labels.Length; index++)
            {
                var label = labels[index];
                Grid.SetColumnSpan(label, narrow ? 3 : 1);
                Grid.SetColumn(label, narrow ? 0 : index);
                Grid.SetRow(label, narrow ? index : 0);
            }
            reading.Visibility = narrow && reading.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        Fit(false);
        line.SizeChanged += (_, args) => Fit(args.NewSize.Width < 410);
        return line;
    }

    public static StackPanel? Pager(BrowseState page, int offset, Func<int, Task> load, Theme theme)
    {
        var end = offset + (page.Entries?.Count ?? 0);
        if (offset == 0 && end >= page.ResultCount)
        {
            return null;
        }

        var previous = Ui.IconButton(Glyphs.Previous, "Previous page", async (_, _) =>
            await load(Math.Max(0, offset - CardBrowser.PageSize)));
        var next = Ui.IconButton(Glyphs.Next, "Next page", async (_, _) => await load(end));
        previous.IsEnabled = offset > 0;
        next.IsEnabled = end < page.ResultCount;
        var range = Ui.Muted($"{offset + 1:N0}–{end:N0} of {page.ResultCount:N0}", theme);
        range.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Centered(Ui.Row(8, previous, range, next));
    }
}
