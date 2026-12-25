using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>The simpler parts of a kanji side by side, "日 sun + 月 moon", and below them the line that joins them.</summary>
public static class KanjiBreakdownView
{
    public static Gtk.Box Create(KanjiBreakdown breakdown, Theme theme)
    {
        var column = Ui.Column(8, CreatePartRow(breakdown.Parts, theme));

        if (breakdown.Explanation != "")
        {
            column.Append(Ui.Centered(Ui.Muted(breakdown.Explanation)));
        }

        return column;
    }

    private static Gtk.Box CreatePartRow(IReadOnlyList<KanjiPartName> parts, Theme theme)
    {
        var row = Ui.Row(12);
        row.SetHalign(Gtk.Align.Center);

        foreach (var part in parts)
        {
            if (row.GetFirstChild() is not null)
            {
                row.Append(CreatePlusSign());
            }

            row.Append(CreatePart(part, theme));
        }

        return row;
    }

    private static Gtk.Box CreatePart(KanjiPartName part, Theme theme)
    {
        var symbol = Ui.Centered(Ui.Japanese(part.Symbol, theme, Ui.TitleSize, "accent-text"));
        var column = Ui.Column(0, symbol);

        if (part.Name != "")
        {
            column.Append(Ui.Centered(Ui.Muted(part.Name, "caption-text")));
        }

        return column;
    }

    private static Gtk.Label CreatePlusSign()
    {
        var plusSign = Ui.Muted("+");
        plusSign.SetValign(Gtk.Align.Center);

        return plusSign;
    }
}
