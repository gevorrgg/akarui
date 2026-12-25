using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Controls;

/// <summary>Japanese text with its readings written small above the kanji.</summary>
public static class Furigana
{
    public static WrapPanel Create(IReadOnlyList<FuriganaSegment> segments, Theme theme, double size, bool showsReadings = true, bool hidesTargetReading = false)
    {
        var panel = new WrapPanel { Spacing = 0 };

        foreach (var segment in segments)
        {
            panel.Children.Add(CreateSegment(segment, theme, size, showsReadings, hidesTargetReading));
        }

        return panel;
    }

    private static StackPanel CreateSegment(FuriganaSegment segment, Theme theme, double size, bool showsReadings, bool hidesTargetReading)
    {
        var color = segment.IsTarget ? theme.Accent : theme.Ink;
        var hasReading = segment.Reading is not null;
        var hidesThisReading = segment.IsTarget && hidesTargetReading;
        var showsThisReading = showsReadings && hasReading && !hidesThisReading;
        var readingText = showsThisReading ? segment.Reading! : " ";

        var reading = Ui.Japanese(readingText, theme, size * 0.45, theme.Muted);
        reading.HorizontalAlignment = HorizontalAlignment.Center;
        reading.TextWrapping = TextWrapping.NoWrap;

        var text = Ui.Japanese(segment.Text, theme, size, color);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.TextWrapping = TextWrapping.NoWrap;

        return Ui.Column(0, reading, text);
    }
}

/// <summary>
/// The card of a character: the character itself, its meaning, one on'yomi and one kun'yomi with
/// their sound, and a few words. What it shows follows the card settings, which the engine applies.
/// </summary>
public static class CharacterCardView
{
    public static StackPanel Create(CardPresentation card, AppState app, int wordLimit = 3)
    {
        var theme = app.Theme;
        var column = Ui.Column(theme.Gap);

        column.Children.Add(CreateSymbolOrPicture(card, theme));

        if (card.ShowsMeaning && card.Meaning != "")
        {
            var meaning = Ui.Text(card.Meaning, theme, Ui.TitleSize);
            meaning.HorizontalAlignment = HorizontalAlignment.Center;
            meaning.TextAlignment = TextAlignment.Center;
            meaning.FontWeight = FontWeights.SemiBold;
            column.Children.Add(meaning);
        }

        if (card.Picture is { Hint: var hint })
        {
            column.Children.Add(Ui.Centered(Ui.Muted(hint, theme)));
        }

        if (card.Breakdown is { } breakdown)
        {
            column.Children.Add(KanjiBreakdownView.Create(breakdown, theme));
        }

        if (card.Kana is KanaPresentation kana)
        {
            column.Children.Add(CreateKanaLine(kana, card, app));
        }

        if (card.ShowsReadings)
        {
            foreach (var reading in card.Readings)
            {
                column.Children.Add(CreateReadingRow(reading, card.ShowsRomaji, app));
            }
        }

        var shownWords = card.Words.Take(wordLimit).ToList();

        if (shownWords.Count > 0)
        {
            column.Children.Add(Ui.Divider(theme));

            foreach (var word in shownWords)
            {
                column.Children.Add(CreateWordRow(word, app));
            }
        }

        if (card.Facts != "")
        {
            var facts = Ui.Muted(card.Facts, theme, Ui.CaptionSize);
            facts.HorizontalAlignment = HorizontalAlignment.Center;
            column.Children.Add(facts);
        }

        return column;
    }

    /// <summary>The character large. A picture already has the character drawn on it, so it takes the place of the plain one.</summary>
    private static FrameworkElement CreateSymbolOrPicture(CardPresentation card, Theme theme)
    {
        if (card.Picture is { } picture)
        {
            return Ui.Centered(KanjiPictureView.Create(card.Symbol, picture, theme, theme.CharacterSize));
        }

        var symbol = Ui.Japanese(card.Symbol, theme, theme.CharacterSize);
        symbol.HorizontalAlignment = HorizontalAlignment.Center;
        symbol.LineHeight = theme.CharacterSize * 1.15;

        return symbol;
    }

    private static Grid CreateKanaLine(KanaPresentation kana, CardPresentation card, AppState app)
    {
        var theme = app.Theme;
        var line = new Grid { ColumnSpacing = 12, HorizontalAlignment = HorizontalAlignment.Center };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var romaji = Ui.Text(kana.Romaji, theme, Ui.TitleSize);
        romaji.VerticalAlignment = VerticalAlignment.Center;
        var counterpart = Ui.Muted($"{kana.CounterpartLabel} {kana.Counterpart}", theme);
        counterpart.VerticalAlignment = VerticalAlignment.Center;
        var speaker = SpeakerButton(card.MainSound, $"Play {kana.Romaji}", app);

        Grid.SetColumn(counterpart, 1);
        Grid.SetColumn(speaker, 2);
        line.Children.Add(romaji);
        line.Children.Add(counterpart);
        line.Children.Add(speaker);

        return line;
    }

    /// <summary>"On'yomi  ニチ  nichi  ▶" — the okurigana of a kun'yomi in a lighter colour.</summary>
    public static Grid CreateReadingRow(ReadingPresentation reading, bool showsRomaji, AppState app)
    {
        var theme = app.Theme;
        var row = new Grid { ColumnSpacing = 14, MinHeight = theme.RowHeight };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = Ui.Muted(reading.Label, theme, Ui.CaptionSize);
        label.VerticalAlignment = VerticalAlignment.Center;

        var readingText = CreateReadingText(reading, theme, Ui.TitleSize);
        var readingColumn = Ui.Column(0, readingText);
        readingColumn.VerticalAlignment = VerticalAlignment.Center;

        if (showsRomaji)
        {
            readingColumn.Children.Add(Ui.Muted(reading.Romaji, theme, Ui.CaptionSize));
        }

        var speaker = SpeakerButton(reading.Spoken, $"Play {reading.Label}", app);
        speaker.VerticalAlignment = VerticalAlignment.Center;

        Grid.SetColumn(readingColumn, 1);
        Grid.SetColumn(speaker, 2);
        row.Children.Add(label);
        row.Children.Add(readingColumn);
        row.Children.Add(speaker);

        return row;
    }

    public static TextBlock CreateReadingText(ReadingPresentation reading, Theme theme, double size)
    {
        var text = Ui.Japanese("", theme, size);
        text.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = reading.Stem });

        if (reading.Okurigana != "")
        {
            var okurigana = new Microsoft.UI.Xaml.Documents.Run
            {
                Text = reading.Okurigana,
                Foreground = new SolidColorBrush(theme.Muted),
            };

            text.Inlines.Add(okurigana);
        }

        return text;
    }

    public static Grid CreateWordRow(WordPresentation word, AppState app)
    {
        var theme = app.Theme;
        var row = new Grid { ColumnSpacing = 14 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var japanese = Furigana.Create(word.Segments, theme, Ui.TitleSize);
        japanese.VerticalAlignment = VerticalAlignment.Center;

        var meaning = Ui.Muted(word.Meaning, theme);
        meaning.VerticalAlignment = VerticalAlignment.Center;

        var speaker = SpeakerButton(word.Reading, $"Play {word.Text}", app);
        speaker.VerticalAlignment = VerticalAlignment.Center;

        Grid.SetColumn(meaning, 1);
        Grid.SetColumn(speaker, 2);
        row.Children.Add(japanese);
        row.Children.Add(meaning);
        row.Children.Add(speaker);

        return row;
    }

    /// <summary>
    /// Plays Japanese text. Without a Japanese voice on this computer the button is disabled and
    /// says why, rather than doing nothing.
    /// </summary>
    public static Button SpeakerButton(string spokenText, string name, AppState app)
    {
        var button = Ui.IconButton(Glyphs.Speaker, name, (_, _) => app.Say(spokenText), 36);
        button.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.BorderThickness = new Thickness(0);
        button.Foreground = new SolidColorBrush(app.Theme.Accent);

        if (!app.Speech.IsAvailable)
        {
            button.IsEnabled = false;
            ToolTipService.SetToolTip(button, "No Japanese voice is installed. Add one in Settings → Sound.");
        }

        return button;
    }
}
