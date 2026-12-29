using System.Text;
using System.Text.Json;

namespace Akarui.Shared.Reading;

/// <summary>Half-open offsets in the original UTF-16 body, independent of lines and drawn ruby.</summary>
public readonly record struct ReadingRange(int Start, int End)
{
    public bool Overlaps(ReadingRange other) => Start < other.End && other.Start < End;

    public ReadingRange Through(ReadingRange other) => new(Math.Min(Start, other.Start), Math.Max(End, other.End));
}

/// <summary>
/// Resolves selections by position, not by searching for the words again. A translation is valid
/// only for its exact passage or for a sequence of complete sentences with no missing text.
/// </summary>
public sealed class ReadingPassages
{
    public const string Unavailable = "No offline translation is available for this selection.";

    private readonly string body;
    private readonly IReadOnlyList<ReadingPiece> replacements;
    private readonly IReadOnlyList<ReadingRange> sentences;
    private readonly Dictionary<ReadingRange, string> translations = [];
    private readonly List<ReadingRange> translatedSentences = [];

    public ReadingPassages(string body, IReadOnlyList<ReadingRange> sentences, string? alignments,
        IReadOnlyList<ReadingParagraph>? projected = null)
    {
        replacements = projected?.SelectMany(paragraph => paragraph.Pieces).Where(piece => piece.OriginalText is not null).ToList() ?? [];
        this.body = body;
        this.sentences = sentences;
        if (string.IsNullOrWhiteSpace(alignments))
        {
            return;
        }

        try
        {
            using var entries = JsonDocument.Parse(alignments);
            if (entries.RootElement.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var entry in entries.RootElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object ||
                    !entry.TryGetProperty("start", out var first) || first.ValueKind != JsonValueKind.Number || !first.TryGetInt32(out var start) ||
                    !entry.TryGetProperty("end", out var last) || last.ValueKind != JsonValueKind.Number || !last.TryGetInt32(out var end) ||
                    !entry.TryGetProperty("translation", out var english) || english.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(english.GetString()) || start < 0 || start >= end || end > body.Length)
                {
                    continue;
                }

                var range = new ReadingRange(start, end);
                translations.TryAdd(range, english.GetString()!);
                if (entry.TryGetProperty("sentence", out var sentence) && sentence.ValueKind == JsonValueKind.True)
                {
                    translatedSentences.Add(range);
                }
            }
        }
        catch (JsonException)
        {
            // The text remains readable when its optional alignment column is damaged.
        }
    }

    /// <summary>Render the selected text in the visible script, preserving all intervening spaces
    /// and paragraph breaks. Translation lookup below always uses the original source intervals.</summary>
    public string Text(ReadingRange selection)
    {
        if (replacements.Count == 0) return body[selection.Start..selection.End];

        var displayed = new StringBuilder();
        var cursor = selection.Start;
        foreach (var piece in replacements)
        {
            if (piece.Start >= selection.End) break;
            if (!selection.Overlaps(piece.Range)) continue;
            if (cursor < piece.Start) displayed.Append(body, cursor, piece.Start - cursor);
            displayed.Append(piece.Text);
            cursor = piece.Range.End;
        }
        if (cursor < selection.End) displayed.Append(body, cursor, selection.End - cursor);
        return displayed.ToString();
    }

    /// <summary>Include source quotes and punctuation in the highlight; trim them only for lookup.</summary>
    public ReadingRange SentenceAt(ReadingPiece piece)
    {
        foreach (var sentence in sentences.Concat(translatedSentences))
        {
            if (sentence.End <= body.Length && sentence.Overlaps(piece.Range))
            {
                return sentence;
            }
        }

        return piece.Range;
    }

    public string? Translation(ReadingRange selection)
    {
        var range = Trim(selection);
        if (translations.TryGetValue(range, out var exact))
        {
            return exact;
        }

        var cursor = range.Start;
        var complete = new List<string>();
        foreach (var sentence in translatedSentences)
        {
            if (sentence.Start < cursor) continue;
            var gap = Trim(new ReadingRange(cursor, sentence.Start));
            if (sentence.End > range.End || gap.Start != gap.End) break;
            complete.Add(translations[sentence]);
            cursor = sentence.End;
            if (cursor == range.End)
            {
                return string.Join(" ", complete);
            }
        }

        return null;
    }

    private ReadingRange Trim(ReadingRange range)
    {
        static bool Boundary(char character) => char.IsWhiteSpace(character) || char.IsPunctuation(character);
        var (start, end) = range;
        while (start < end && Boundary(body[start])) start++;
        while (start < end && Boundary(body[end - 1])) end--;
        return new(start, end);
    }
}
