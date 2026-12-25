using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Controls;

/// <summary>The simpler parts of a kanji side by side, "日 sun + 月 moon", and below them the line that joins them.</summary>
public static class KanjiBreakdownView
{
    public static StackPanel Create(KanjiBreakdown breakdown, Theme theme)
    {
        var column = Ui.Column(8, CreatePartRow(breakdown.Parts, theme));

        if (breakdown.Explanation != "")
        {
            var explanation = Ui.Centered(Ui.Muted(breakdown.Explanation, theme));
            explanation.TextAlignment = TextAlignment.Center;
            column.Children.Add(explanation);
        }

        return column;
    }

    private static WrapPanel CreatePartRow(IReadOnlyList<KanjiPartName> parts, Theme theme)
    {
        var row = new WrapPanel { Spacing = 12, CentersLines = true };

        foreach (var part in parts)
        {
            if (row.Children.Count > 0)
            {
                row.Children.Add(CreatePlusSign(theme));
            }

            row.Children.Add(CreatePart(part, theme));
        }

        return row;
    }

    private static StackPanel CreatePart(KanjiPartName part, Theme theme)
    {
        var symbol = Ui.Centered(Ui.Japanese(part.Symbol, theme, Ui.TitleSize, theme.Accent));
        var column = Ui.Column(0, symbol);

        if (part.Name != "")
        {
            column.Children.Add(Ui.Centered(Ui.Muted(part.Name, theme, Ui.CaptionSize)));
        }

        return column;
    }

    private static TextBlock CreatePlusSign(Theme theme)
    {
        var plusSign = Ui.Muted("+", theme);
        plusSign.VerticalAlignment = VerticalAlignment.Center;

        return plusSign;
    }
}
