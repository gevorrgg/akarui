using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

public sealed partial class DecksView
{
    /// <summary>A lesson in the library: a preview, its name, its size and how much of it is learned.</summary>
    private Adw.ActionRow CreateDeckRow(DeckSummary deck, bool showsLevel)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(deck.Name));
        row.SetSubtitle(Ui.Escape(DeckWording.RowDetail(deck, showsLevel)));
        if (deck.IsWords) row.SetSubtitleLines(2);
        row.SetActivatable(true);
        row.AddPrefix(LessonPreview(deck));

        if (deck.IsCurrent || deck.State == "complete")
        {
            var icon = Gtk.Image.NewFromIconName(deck.IsCurrent ? Ui.Icons.Play : Ui.Icons.Done);
            icon.AddCssClass(deck.IsCurrent ? "accent-text" : "tone-good");
            row.AddSuffix(icon);
        }

        if (deck.IsInStudy)
        {
            row.AddSuffix(InStudyCheckmark());
        }

        row.AddSuffix(LearnedOfTotal(deck));

        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.OnActivated += (_, _) => _ = OpenDeckAsync(deck.DetailId);

        // Held down, it shows the deck at a glance until it is let go.
        Navigator.Peek.AttachDeck(row, deck.DetailId, App.Engine, Theme);

        return row;
    }

    /// <summary>A word or a few characters at the start of the row.</summary>
    private Gtk.Label LessonPreview(DeckSummary deck)
    {
        var preview = Ui.Japanese(deck.RowPreview, Theme, deck.PreviewSize);
        preview.SetWrap(false);
        preview.SetMaxWidthChars(4);
        preview.SetSizeRequest(70, -1);
        preview.SetXalign(0);

        return preview;
    }

    private static Gtk.Image InStudyCheckmark()
    {
        var check = Gtk.Image.NewFromIconName("emblem-ok-symbolic");
        check.AddCssClass("tone-good");
        check.SetTooltipText("In your study list");

        return check;
    }

    /// <summary>"12/80": how many of the deck's kanji are learned.</summary>
    private static Gtk.Box LearnedOfTotal(DeckSummary deck)
    {
        var count = Ui.Muted($"{deck.LearnedCount}/{deck.Count}", "caption-text", "numeric");
        count.SetWrap(false);
        count.SetTooltipText($"{deck.LearnedCount} of {deck.Count} learned");
        count.SetValign(Gtk.Align.Center);

        var progress = Gtk.ProgressBar.New();
        progress.AddCssClass("progress-track");
        progress.AddCssClass("lesson-progress");
        progress.SetFraction(deck.LearnedCount / (double)Math.Max(1, deck.Count));
        var result = Ui.Column(4, count, progress);
        result.SetSizeRequest(62, -1);
        result.SetValign(Gtk.Align.Center);

        return result;
    }
}
