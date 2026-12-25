using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>Japanese text with its readings written small above the kanji.</summary>
public static class Furigana
{
    /// <summary>A word on one line; with wraps, a sentence that continues on the next line.</summary>
    public static Gtk.Widget Create(IReadOnlyList<FuriganaSegment> segments, Theme theme, double size, bool showsReadings = true, bool hidesTargetReading = false, bool wraps = false)
    {
        if (wraps)
        {
            var flow = Ui.WrappingRow(0);

            foreach (var segment in segments)
            {
                flow.Append(CreateSegment(segment, theme, size, showsReadings, hidesTargetReading));
            }

            return flow;
        }

        var row = Ui.Row(0);
        row.SetValign(Gtk.Align.Center);

        foreach (var segment in segments)
        {
            row.Append(CreateSegment(segment, theme, size, showsReadings, hidesTargetReading));
        }

        return row;
    }

    private static Gtk.Box CreateSegment(FuriganaSegment segment, Theme theme, double size, bool showsReadings, bool hidesTargetReading)
    {
        var hasReading = segment.Reading is not null;
        var hidesThisReading = segment.IsTarget && hidesTargetReading;
        var showsThisReading = showsReadings && hasReading && !hidesThisReading;
        var readingText = showsThisReading ? segment.Reading! : " ";

        var reading = Ui.Japanese(readingText, theme, size * 0.45, "muted");
        reading.SetWrap(false);

        var colorClass = segment.IsTarget ? "accent-text" : null;
        var text = Ui.Japanese(segment.Text, theme, size, colorClass);
        text.SetWrap(false);

        return Ui.Column(0, reading, text);
    }
}

/// <summary>
/// The card of a character: the character itself, its meaning, one on'yomi and one kun'yomi with
/// their sound, and a few words. What it shows follows the card settings, which the engine applies.
/// </summary>
public static class CharacterCardView
{
    public static Gtk.Box Create(CardPresentation card, AppState app, int wordLimit = 3)
    {
        var theme = app.Theme;
        var column = Ui.Column(theme.Gap);

        column.Append(CreateSymbolOrPicture(card, theme));

        if (card.ShowsMeaning && card.Meaning != "")
        {
            column.Append(Ui.Centered(Ui.Text(card.Meaning, "title-text")));
        }

        if (card.Picture is { Hint: var hint })
        {
            column.Append(Ui.Centered(Ui.Muted(hint)));
        }

        if (card.Breakdown is { } breakdown)
        {
            column.Append(KanjiBreakdownView.Create(breakdown, theme));
        }

        if (card.Kana is KanaPresentation kana)
        {
            column.Append(CreateKanaLine(kana, card, app));
        }

        if (card.ShowsReadings)
        {
            foreach (var reading in card.Readings)
            {
                column.Append(CreateReadingRow(reading, card.ShowsRomaji, app));
            }
        }

        var shownWords = card.Words.Take(wordLimit).ToList();

        if (shownWords.Count > 0)
        {
            column.Append(Ui.Divider());

            foreach (var word in shownWords)
            {
                column.Append(CreateWordRow(word, app));
            }
        }

        if (card.Facts != "")
        {
            column.Append(Ui.Centered(Ui.Muted(card.Facts, "caption-text")));
        }

        return column;
    }

    /// <summary>The character large. A picture already has the character drawn on it, so it takes the place of the plain one.</summary>
    private static Gtk.Widget CreateSymbolOrPicture(CardPresentation card, Theme theme)
    {
        if (card.Picture is { } picture)
        {
            var drawing = KanjiPictureView.Create(card.Symbol, picture, theme, theme.CharacterSize);
            drawing.SetHalign(Gtk.Align.Center);

            return drawing;
        }

        var symbol = Ui.Japanese(card.Symbol, theme, theme.CharacterSize);
        symbol.SetHalign(Gtk.Align.Center);

        return symbol;
    }

    private static Gtk.Box CreateKanaLine(KanaPresentation kana, CardPresentation card, AppState app)
    {
        var romaji = Ui.Text(kana.Romaji, "title-text");
        var counterpart = Ui.Muted($"{kana.CounterpartLabel} {kana.Counterpart}");
        var speaker = SpeakerButton(card.MainSound, $"Play {kana.Romaji}", app);

        var line = Ui.Row(12, romaji, counterpart, speaker);
        line.SetHalign(Gtk.Align.Center);
        romaji.SetValign(Gtk.Align.Center);
        counterpart.SetValign(Gtk.Align.Center);

        return line;
    }

    /// <summary>"On'yomi  ニチ  nichi  ▶" — the okurigana of a kun'yomi in a lighter colour.</summary>
    public static Gtk.Box CreateReadingRow(ReadingPresentation reading, bool showsRomaji, AppState app)
    {
        var theme = app.Theme;

        var label = Ui.Muted(reading.Label, "caption-text");
        label.SetSizeRequest(96, -1);
        label.SetValign(Gtk.Align.Center);

        var readingColumn = Ui.Column(0, CreateReadingText(reading, theme, Ui.TitleSize));
        readingColumn.SetHexpand(true);
        readingColumn.SetValign(Gtk.Align.Center);

        if (showsRomaji)
        {
            readingColumn.Append(Ui.Muted(reading.Romaji, "caption-text"));
        }

        var speaker = SpeakerButton(reading.Spoken, $"Play {reading.Label}", app);
        var row = Ui.Row(14, label, readingColumn, speaker);
        row.SetSizeRequest(-1, theme.Colors.IsCompact ? 42 : 52);

        return row;
    }

    public static Gtk.Label CreateReadingText(ReadingPresentation reading, Theme theme, double size)
    {
        var fontDescription = Ui.FontDescription(theme.CharacterFamily, size);
        var stem = Ui.Escape(reading.Stem);
        var okurigana = Ui.Escape(reading.Okurigana);
        var mutedColor = theme.Colors.Muted;
        var markup = $"<span font_desc=\"{fontDescription}\">{stem}<span foreground=\"{mutedColor}\">{okurigana}</span></span>";

        var label = Gtk.Label.New(null);
        label.SetMarkup(markup);
        label.SetXalign(0);

        return label;
    }

    public static Gtk.Box CreateWordRow(WordPresentation word, AppState app)
    {
        var theme = app.Theme;
        var japanese = Furigana.Create(word.Segments, theme, Ui.TitleSize);

        var meaning = Ui.Muted(word.Meaning);
        meaning.SetHexpand(true);
        meaning.SetValign(Gtk.Align.Center);

        var speaker = SpeakerButton(word.Reading, $"Play {word.Text}", app);

        return Ui.Row(14, japanese, meaning, speaker);
    }

    /// <summary>
    /// Plays Japanese text. Without a Japanese voice on this computer the button is disabled and
    /// says why, rather than doing nothing.
    /// </summary>
    public static Gtk.Button SpeakerButton(string spokenText, string name, AppState app)
    {
        var button = Ui.IconButton(Ui.Icons.Speaker, name, () => app.Say(spokenText));
        button.AddCssClass("speaker");
        button.SetValign(Gtk.Align.Center);

        if (!app.Speech.IsAvailable)
        {
            button.SetSensitive(false);
            button.SetTooltipText("No Japanese voice is installed. See Settings → Sound.");
        }

        return button;
    }
}

/// <summary>Recent days of study as small squares, darker on busier days.</summary>
public static class ActivitySquaresView
{
    private const int SquareSize = 12;
    private const int SquareGap = 3;

    public static Gtk.Box Create(ActivitySquares activity, Theme theme)
    {
        var weekCount = activity.Weeks.Count;
        var width = weekCount * (SquareSize + SquareGap);
        var height = 7 * (SquareSize + SquareGap);

        var area = Gtk.DrawingArea.New();
        area.SetContentWidth(width);
        area.SetContentHeight(height);
        area.SetHalign(Gtk.Align.Center);
        area.SetTooltipText(activity.StreakText);
        area.SetDrawFunc((_, context, _, _) => DrawSquares(context, activity, theme));

        var streak = Ui.Centered(Ui.Muted(activity.StreakText, "caption-text"));

        return Ui.Column(8, area, streak);
    }

    private static void DrawSquares(Cairo.Context context, ActivitySquares activity, Theme theme)
    {
        for (var weekIndex = 0; weekIndex < activity.Weeks.Count; weekIndex++)
        {
            var week = activity.Weeks[weekIndex];

            for (var dayIndex = 0; dayIndex < week.Count; dayIndex++)
            {
                if (week[dayIndex].IsOutside)
                {
                    continue;
                }

                var left = weekIndex * (SquareSize + SquareGap);
                var top = dayIndex * (SquareSize + SquareGap);
                theme.ActivityShade(week[dayIndex].Shade).Use(context);
                DrawRoundedSquare(context, left, top, SquareSize, 3);
                context.Fill();
            }
        }
    }

    public static void DrawRoundedSquare(Cairo.Context context, double left, double top, double size, double radius)
    {
        var right = left + size;
        var bottom = top + size;
        context.NewSubPath();
        context.Arc(right - radius, top + radius, radius, -Math.PI / 2, 0);
        context.Arc(right - radius, bottom - radius, radius, 0, Math.PI / 2);
        context.Arc(left + radius, bottom - radius, radius, Math.PI / 2, Math.PI);
        context.Arc(left + radius, top + radius, radius, Math.PI, 3 * Math.PI / 2);
        context.ClosePath();
    }
}
