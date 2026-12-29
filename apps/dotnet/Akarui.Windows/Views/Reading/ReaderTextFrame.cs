using System.Globalization;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views.Reading;

/// <summary>
/// What the reader shows around a text: the header above it (title, author, level, length, categories)
/// and the footer below it (Mark as Read, the translation, the source and how the edition was processed).
/// </summary>
public static class ReaderTextFrame
{
    private const string FuriganaNote = "Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.";

    /// <summary>The title in large type, the subtitle, a line of facts with the level, and the categories.</summary>
    public static StackPanel Header(ReadingDocument opened, ReadingState reading, Theme theme, double textSize)
    {
        var summary = opened.Summary;
        var heading = Ui.Japanese(summary.Title, theme, textSize * 1.6);
        heading.IsTextSelectionEnabled = true;
        var header = Ui.Column(8, heading);

        if (summary.Subtitle is string subtitle)
        {
            header.Children.Add(Ui.Japanese(subtitle, theme, textSize, theme.Muted));
        }

        var facts = Ui.Muted(FactsLine(summary), theme);
        facts.IsTextSelectionEnabled = true;
        facts.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(Ui.Row(10, ReadingView.LevelBadge(summary.Level, theme), facts));

        var categories = opened.Categories.Select(reading.CategoryName).Where(name => name is not null).ToList();

        if (categories.Count > 0)
        {
            header.Children.Add(Ui.Muted(string.Join(" · ", categories), theme, Ui.CaptionSize));
        }

        header.Margin = new Thickness(0, 0, 0, 8);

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
            summary.IsHiraganaMode ? null : $"{summary.Characters.ToString("N0", CultureInfo.CurrentCulture)} characters",
        };

        return string.Join(" · ", facts.Where(fact => !string.IsNullOrEmpty(fact)));
    }

    /// <summary>A line, Mark as Read (kept in the host the reader fills), the translation, the source and the edition notes.</summary>
    /// <param name="markAsReadHost">Where the reader shows Mark as Read; it changes when the text is marked.</param>
    public static StackPanel Footer(ReadingDocument opened, UIElement markAsReadHost, Theme theme)
    {
        var footer = Ui.Column(12, Ui.Divider(theme));
        footer.Margin = new Thickness(0, 24, 0, 0);
        footer.Children.Add(markAsReadHost);

        if (opened.Translation is string translation)
        {
            footer.Children.Add(Ui.Heading("Translation", theme, Ui.BodySize));
            footer.Children.Add(Selectable(Ui.Text(translation, theme)));
        }

        footer.Children.Add(SourceSection(opened.Provenance, theme));
        footer.Children.Add(EditionAndProcessing(opened.Provenance, theme));

        return footer;
    }

    /// <summary>Who made the text, under which licence, a link to it, and how hard the edition is.</summary>
    private static StackPanel SourceSection(ReadingProvenance provenance, Theme theme)
    {
        var source = Ui.Column(4, Ui.Heading("Source", theme, Ui.BodySize));
        source.Children.Add(Selectable(Ui.Text(provenance.Attribution, theme)));
        source.Children.Add(Selectable(Ui.Muted(provenance.Licence, theme)));

        var isWebLink = Uri.TryCreate(provenance.TextUrl, UriKind.Absolute, out var link) && link.Scheme.StartsWith("http", StringComparison.Ordinal);

        if (isWebLink)
        {
            source.Children.Add(new HyperlinkButton { Content = provenance.SourceName, NavigateUri = link, Padding = new Thickness(0, 4, 0, 4) });
        }

        source.Children.Add(Ui.Muted(provenance.DifficultyNote, theme));

        return source;
    }

    /// <summary>The publication details (the colophon last), the processing notes and where the furigana come from, folded away.</summary>
    private static Expander EditionAndProcessing(ReadingProvenance provenance, Theme theme)
    {
        var details = Ui.Column(6);

        foreach (var (key, value) in provenance.Publication.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (key != "colophon")
            {
                details.Children.Add(Selectable(Ui.Muted($"{key}: {value}", theme, Ui.CaptionSize)));
            }
        }

        if (provenance.Publication.TryGetValue("colophon", out var colophon))
        {
            details.Children.Add(Selectable(Ui.Muted(colophon, theme, Ui.CaptionSize)));
        }

        foreach (var note in provenance.ProcessingNotes)
        {
            details.Children.Add(Selectable(Ui.Muted(note, theme, Ui.CaptionSize)));
        }

        details.Children.Add(Ui.Muted(FuriganaNote, theme, Ui.CaptionSize));

        return new Expander
        {
            Header = "Edition and Processing",
            Content = details,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
    }

    private static TextBlock Selectable(TextBlock text)
    {
        text.IsTextSelectionEnabled = true;

        return text;
    }
}
