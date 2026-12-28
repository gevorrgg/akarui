namespace Akarui.Shared.Protocol;

/// <summary>
/// The words of the short look at a character or a deck while its tile is held down, the same on
/// every desktop and as on the Mac: a line for each kind of reading, and what is known of it.
/// </summary>
public static class PeekText
{
    /// <summary>A long deck shows its first kanji and how many more there are.</summary>
    public const int ShownKanji = 24;
    public const int ShownWords = 6;

    /// <summary>Keep the spelling, its own reading and dictionary meaning in one preview row.</summary>
    public sealed record WordLine(string Spelling, string Translation)
    {
        public double Size => Math.Min(18, Math.Floor(100d / Math.Max(1, Spelling.EnumerateRunes().Count())));
    }

    public static IEnumerable<WordLine> WordLines(DeckDetail detail)
    {
        foreach (var word in (detail.Words ?? []).Take(ShownWords))
        {
            var hasReading = word.Reading.Length > 0 && word.Reading != word.Text;
            var translation = hasReading && word.Meaning.Length > 0
                ? $"{word.Reading} · {word.Meaning}" : hasReading ? word.Reading : word.Meaning;
            yield return new WordLine(word.Text, translation);
        }
    }

    public sealed record ReadingLine(string Label, string Text);

    /// <summary>One line for each kind of reading, the common readings first, at most three.</summary>
    public static IReadOnlyList<ReadingLine> Readings(CardPresentation card)
    {
        var lines = new List<ReadingLine>();

        foreach (var reading in card.Readings)
        {
            if (lines.Any(line => line.Label == reading.Label))
            {
                continue;
            }

            var sameKind = card.Readings.Where(other => other.Label == reading.Label).ToList();
            var common = sameKind.Where(other => !other.IsRare).ToList();
            var shown = (common.Count == 0 ? sameKind : common).Take(3);
            var text = string.Join("、", shown.Select(other => other.Okurigana.Length == 0 ? other.Stem : $"{other.Stem}({other.Okurigana})"));
            lines.Add(new ReadingLine(reading.Label, text));
        }

        return lines;
    }

    /// <summary>"8 strokes · 64% known", or "Not studied yet".</summary>
    public static string CharacterSummary(CharacterDetail detail)
    {
        var parts = new List<string>();
        var strokes = detail.Card.StrokeCount;

        if (strokes > 0)
        {
            parts.Add(strokes == 1 ? "1 stroke" : $"{strokes} strokes");
        }

        if (detail.IsIntroduced && detail.Skills.Count > 0)
        {
            var strength = detail.Skills.Average(skill => skill.Strength);
            parts.Add($"{Math.Round(strength * 100, MidpointRounding.AwayFromZero)}% known");
        }
        else
        {
            parts.Add("Not studied yet");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>"40 kanji (16 more) · 12 learned · 3 learning · in My list"</summary>
    public static string DeckSummary(DeckDetail detail)
    {
        var count = detail.CountText ?? DeckWording.KanjiCount(detail.Count);

        var shown = detail.IsWords ? ShownWords : ShownKanji;
        if (detail.Count > shown)
        {
            count += $" ({detail.Count - shown} more)";
        }

        var parts = new List<string> { count, $"{detail.LearnedCount} learned" };

        if (detail.LearningCount > 0)
        {
            parts.Add($"{detail.LearningCount} learning");
        }

        if (detail.IsInStudy)
        {
            parts.Add("in My list");
        }

        return string.Join(" · ", parts);
    }
}
