using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>Aligned dictionary columns with native wrapping and a compact vertical layout at small widths.</summary>
internal static class WordList
{
    public static Gtk.Box Create(IReadOnlyList<CollectionEntry> entries, AppState app, INavigator navigator,
        Func<CollectionEntry, Task> open, Action changed)
    {
        var width = Gtk.DrawingArea.New();
        width.SetHexpand(true);
        var column = Ui.Column(4, width);
        var lines = new List<(Gtk.Box Row, Gtk.Label Reading)>();
        var narrow = false;
        width.OnResize += (_, _) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
        {
            var compact = width.GetWidth() < 520;
            if (narrow == compact)
            {
                return false;
            }

            narrow = compact;
            foreach (var (row, reading) in lines)
            {
                row.SetOrientation(narrow ? Gtk.Orientation.Vertical : Gtk.Orientation.Horizontal);
                row.SetHomogeneous(!narrow);
                row.SetSpacing(narrow ? 2 : 12);
                reading.SetVisible(!narrow || reading.GetText().Length > 0);
            }
            return false;
        });

        foreach (var entry in entries)
        {
            var spelling = Ui.Japanese(entry.Text, app.Theme, 21);
            spelling.SetXalign(0);
            var reading = Ui.Muted(entry.SeparateReading);
            var line = Ui.Row(12, spelling, reading, Ui.Text(entry.Meaning));
            line.SetHomogeneous(true);
            lines.Add((line, reading));
            var progress = Gtk.ProgressBar.New();
            progress.AddCssClass("progress-track");
            progress.AddCssClass("lesson-progress");
            progress.SetSizeRequest(52, -1);
            progress.SetHalign(Gtk.Align.Start);
            progress.SetFraction(entry.Strength ?? 0);
            progress.SetVisible(entry.Strength is not null);
            progress.SetTooltipText(entry.IsIntroduced ? $"{entry.Strength:P0} strong" : "Not started");
            var openCard = Gtk.Button.New();
            openCard.AddCssClass("flat");
            openCard.SetChild(Ui.Column(4, line, progress));
            openCard.SetHexpand(true);
            WordPeek.Attach(openCard, entry, app.Theme, navigator, () => open(entry));
            var marks = MarkButtons.Create(entry.Mark, app, navigator, changed);
            marks.SetSpacing(8);
            column.Append(Ui.Row(6, openCard, marks));
        }

        return column;
    }

    public static Gtk.Box? Pager(BrowseState page, int offset, Func<int, Task> load)
    {
        var end = offset + (page.Entries?.Count ?? 0);
        if (offset == 0 && end >= page.ResultCount)
        {
            return null;
        }

        var previous = Ui.IconButton(Ui.Icons.Back, "Previous page", async () =>
            await load(Math.Max(0, offset - CardBrowser.PageSize)));
        var next = Ui.IconButton(Ui.Icons.Next, "Next page", async () => await load(end));
        previous.SetSensitive(offset > 0);
        next.SetSensitive(end < page.ResultCount);
        var range = Ui.Muted($"{offset + 1:N0}–{end:N0} of {page.ResultCount:N0}");
        range.SetWrap(false);
        var pager = Ui.Row(8, previous, range, next);
        pager.SetHalign(Gtk.Align.Center);
        return pager;
    }
}
