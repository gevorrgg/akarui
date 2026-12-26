using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Cards;

/// <summary>One centred line per row, with its label directly above the first visible sound.</summary>
internal static class KanaRows
{
    private const int Columns = 5;
    private const int MaximumWidth = Columns * TileGrid.TileSize + (Columns - 1) * TileGrid.Gap;

    public static Adw.Clamp Create(IReadOnlyList<BrowseKanaRow> rows, Func<string, Gtk.Widget> makeTile)
    {
        var column = Ui.Column(12);
        column.SetMarginBottom(24);

        foreach (var group in rows.GroupBy(row => row.GroupName))
        {
            column.Append(Ui.Heading(group.Key));

            foreach (var row in group)
            {
                column.Append(CreateRow(row, makeTile));
            }
        }

        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(MaximumWidth);
        clamp.SetTighteningThreshold(MaximumWidth);
        clamp.SetChild(column);

        return clamp;
    }

    /// <summary>
    /// GTK distributes spare pixels to the first columns. Leave that remainder outside the
    /// chart so every tile stays square and every row shares one top and bottom edge.
    /// </summary>
    public static void Fit(Adw.Clamp chart, int width)
    {
        var available = Math.Min(MaximumWidth, width);
        var spare = (available + TileGrid.Gap) % (2 * Columns);
        chart.SetMaximumSize(available - spare);
    }

    /// <summary>
    /// A sound spans two half-columns. A filtered row can then leave equal space on either
    /// side even when it contains an even number of tiles. The name uses the same inset.
    /// </summary>
    private static Gtk.Grid CreateRow(BrowseKanaRow row, Func<string, Gtk.Widget> makeTile)
    {
        var layout = Gtk.Grid.New();
        layout.SetColumnHomogeneous(true);
        layout.SetColumnSpacing(TileGrid.Gap);
        layout.SetRowSpacing(4);
        var inset = Columns - row.Symbols.Count;
        layout.Attach(Ui.Muted(row.Name, "caption-text"), inset, 0, row.Symbols.Count * 2, 1);

        if (inset > 0)
        {
            layout.Attach(Ui.Column(0), 0, 0, inset, 1);
            layout.Attach(Ui.Column(0), Columns * 2 - inset, 0, inset, 1);
        }

        for (var index = 0; index < row.Symbols.Count; index++)
        {
            var frame = Gtk.AspectFrame.New(0.5f, 0.5f, 1, false);
            frame.SetSizeRequest(-1, TileGrid.TileSize);
            frame.SetChild(makeTile(row.Symbols[index]));
            layout.Attach(frame, inset + 2 * index, 1, 2, 1);
        }

        return layout;
    }
}
