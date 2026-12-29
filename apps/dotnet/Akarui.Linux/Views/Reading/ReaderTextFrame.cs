using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>
/// What the reader shows around a text: the header above it (title, author, level, length, categories)
/// and the footer below it (Mark as Read, the translation, the source and how the edition was processed).
/// </summary>
public static class ReaderTextFrame
{
    private const string FuriganaNote = "Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.";

    /// <summary>The title in large type, the subtitle, a line of facts with the level, and the categories.</summary>
    public static Gtk.Widget Header(ReadingDocument opened, ReadingState reading, Theme theme, double textSize)
    {
        var summary = opened.Summary;
        var heading = Ui.Japanese(summary.Title, theme, textSize * 1.6);
        heading.SetXalign(0);
        heading.SetSelectable(true);
        var header = Ui.Column(8, heading);

        if (summary.Subtitle is string subtitle)
        {
            var subtitleLabel = Ui.Japanese(subtitle, theme, textSize, "muted");
            subtitleLabel.SetXalign(0);
            header.Append(subtitleLabel);
        }

        var facts = Ui.Muted(FactsLine(summary));
        facts.SetSelectable(true);
        header.Append(Ui.Row(10, ReadingView.LevelBadge(summary.Level), facts));

        var categories = opened.Categories.Select(reading.CategoryName).Where(name => name is not null).ToList();

        if (categories.Count > 0)
        {
            header.Append(Ui.Muted(string.Join(" · ", categories), "caption-text"));
        }

        header.SetMarginBottom(8);

        return header;
    }

    /// <summary>"Author · English title · 6 min · 2,400 characters", leaving out what the text does not have.</summary>
    private static string FactsLine(ReadingTextSummary summary)
    {
        var facts = new List<string?>
        {
            summary.IsHiraganaMode ? "Hiragana Only" : null,
            summary.IsHiraganaMode ? null : summary.Author,
            summary.TitleEnglish,
            $"{summary.ReadingMinutes} min",
            summary.IsHiraganaMode ? null : $"{summary.Characters.ToString("N0", CultureInfo.InvariantCulture)} characters",
        };

        return string.Join(" · ", facts.Where(fact => !string.IsNullOrEmpty(fact)));
    }

    /// <summary>A line, Mark as Read (kept in the host the reader fills), the translation, the source and the edition notes.</summary>
    /// <param name="markAsReadHost">Where the reader shows Mark as Read; it changes when the text is marked.</param>
    public static Gtk.Widget Footer(ReadingDocument opened, Gtk.Widget markAsReadHost)
    {
        var footer = Ui.Column(12, Gtk.Separator.New(Gtk.Orientation.Horizontal));
        footer.SetMarginTop(24);
        footer.Append(markAsReadHost);

        if (opened.Translation is string translation)
        {
            footer.Append(Ui.Text("Translation", "heading"));
            footer.Append(Selectable(Ui.Text(translation)));
        }

        footer.Append(SourceSection(opened.Provenance));
        footer.Append(EditionAndProcessing(opened.Provenance));

        return footer;
    }

    /// <summary>Who made the text, under which licence, a link to it, and how hard the edition is.</summary>
    private static Gtk.Box SourceSection(ReadingProvenance provenance)
    {
        var source = Ui.Column(4, Ui.Text("Source", "heading"));
        source.Append(Selectable(Ui.Text(provenance.Attribution)));
        source.Append(Selectable(Ui.Muted(provenance.Licence)));

        if (provenance.TextUrl.StartsWith("http", StringComparison.Ordinal))
        {
            var link = Gtk.LinkButton.NewWithLabel(provenance.TextUrl, provenance.SourceName);
            link.SetHalign(Gtk.Align.Start);
            link.AddCssClass("reading-source");
            source.Append(link);
        }

        source.Append(Ui.Muted(provenance.DifficultyNote));

        return source;
    }

    /// <summary>The publication details (the colophon last), the processing notes and where the furigana come from, folded away.</summary>
    private static Gtk.Expander EditionAndProcessing(ReadingProvenance provenance)
    {
        var details = Ui.Column(6);

        foreach (var (key, value) in provenance.Publication.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (key != "colophon")
            {
                details.Append(Selectable(Ui.Muted($"{key}: {value}", "caption-text")));
            }
        }

        if (provenance.Publication.TryGetValue("colophon", out var colophon))
        {
            details.Append(Selectable(Ui.Muted(colophon, "caption-text")));
        }

        foreach (var note in provenance.ProcessingNotes)
        {
            details.Append(Selectable(Ui.Muted(note, "caption-text")));
        }

        details.Append(Ui.Muted(FuriganaNote, "caption-text"));

        var expander = Gtk.Expander.New("Edition and Processing");
        expander.SetChild(details);

        return expander;
    }

    private static Gtk.Label Selectable(Gtk.Label label)
    {
        label.SetSelectable(true);

        return label;
    }
}
