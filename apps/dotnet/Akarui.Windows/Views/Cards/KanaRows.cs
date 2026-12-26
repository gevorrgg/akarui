using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views.Cards;

/// <summary>One centred line per row, with its label directly above the first visible sound.</summary>
internal static class KanaRows
{
    private const int Columns = 5;
    private const double MaximumWidth = Columns * CardsView.TileSize + (Columns - 1) * CardsView.TileGap;

    public static StackPanel Create(IReadOnlyList<BrowseKanaRow> rows, Func<string, FrameworkElement> makeTile, Theme theme)
    {
        var column = Ui.Column(12);
        column.MaxWidth = MaximumWidth;
        column.Margin = new Thickness(0, 0, 0, 24);

        foreach (var group in rows.GroupBy(row => row.GroupName))
        {
            column.Children.Add(Ui.Heading(group.Key, theme));

            foreach (var row in group)
            {
                column.Children.Add(CreateRow(row, makeTile, theme));
            }
        }

        return column;
    }

    /// <summary>
    /// A sound spans two half-columns. A filtered row can then leave equal space on either
    /// side even when it contains an even number of tiles. The name uses the same inset.
    /// </summary>
    private static Grid CreateRow(BrowseKanaRow row, Func<string, FrameworkElement> makeTile, Theme theme)
    {
        var layout = new Grid { ColumnSpacing = CardsView.TileGap, RowSpacing = 4 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var column = 0; column < Columns * 2; column++)
        {
            layout.ColumnDefinitions.Add(new ColumnDefinition());
        }

        var inset = Columns - row.Symbols.Count;
        var name = Ui.Muted(row.Name, theme, Ui.CaptionSize);
        Grid.SetColumn(name, inset);
        Grid.SetColumnSpan(name, row.Symbols.Count * 2);
        layout.Children.Add(name);

        for (var index = 0; index < row.Symbols.Count; index++)
        {
            var tile = makeTile(row.Symbols[index]);
            Grid.SetColumn(tile, inset + 2 * index);
            Grid.SetColumnSpan(tile, 2);
            Grid.SetRow(tile, 1);
            layout.Children.Add(tile);
        }

        return layout;
    }
}
