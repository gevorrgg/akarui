using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

public sealed partial class DecksView
{
    /// <summary>A lesson in the library: a preview, its name, its size and how much of it is learned.</summary>
    private Button CreateDeckRow(DeckSummary deck, bool showsLevel)
    {
        var suffixes = new List<UIElement>();

        if (deck.IsCurrent || deck.State == "complete")
        {
            var icon = Ui.Icon(deck.IsCurrent ? Glyphs.Play : Glyphs.Check, 14);
            icon.Foreground = deck.IsCurrent ? Theme.AccentBrush : Theme.Brush(Theme.Good);
            suffixes.Add(icon);
        }

        if (deck.IsInStudy)
        {
            suffixes.Add(InStudyCheckmark());
        }

        suffixes.Add(LearnedOfTotal(deck));

        var row = ListRow.Create(Theme, deck.Name, DeckWording.RowDetail(deck, showsLevel), LessonPreview(deck), suffixes,
            open: () => _ = OpenDeckAsync(deck.DetailId),
            shouldOpen: Navigator.Peek.ShouldOpen, wrapText: true, subtitleLines: deck.IsWords ? 2 : 0);
        // Held down, it shows the deck at a glance until it is let go.
        Navigator.Peek.AttachDeck(row, deck.DetailId, App.Engine, Theme);

        return row;
    }

    /// <summary>A word or a few characters at the start of the row.</summary>
    private TextBlock LessonPreview(DeckSummary deck)
    {
        var preview = Ui.Japanese(deck.RowPreview, Theme, deck.PreviewSize);
        preview.TextWrapping = TextWrapping.NoWrap;
        preview.Width = 70;

        return preview;
    }

    private UIElement InStudyCheckmark()
    {
        var check = Ui.Icon(Glyphs.Check, 14);
        check.Foreground = new SolidColorBrush(Theme.Good);
        ToolTipService.SetToolTip(check, "In your study list");

        return check;
    }

    /// <summary>"12/80": how many of the deck's kanji are learned.</summary>
    private StackPanel LearnedOfTotal(DeckSummary deck)
    {
        var count = ListRow.Detail($"{deck.LearnedCount}/{deck.Count}", Theme);
        ToolTipService.SetToolTip(count, $"{deck.LearnedCount} of {deck.Count} learned");

        var progress = new ProgressBar { Maximum = Math.Max(1, deck.Count), Value = deck.LearnedCount };
        var result = Ui.Column(4, count, progress);
        result.Width = 62;

        return result;
    }
}
