using System.Globalization;
using System.Text.Json;

namespace Akarui.Shared.Reading;

/// <summary>
/// Apply only the edition's prepared readings, never a guessed mapping of kanji to kana. Keep the
/// original word, dictionary ID and source range so taps and translation refer to the same place.
/// </summary>
public static class HiraganaPresentation
{
    public static List<ReadingParagraph> Apply(IReadOnlyList<ReadingParagraph> paragraphs, string replacements)
    {
        try
        {
            using var document = JsonDocument.Parse(replacements);
            var projection = new Dictionary<int, JsonElement>();
            foreach (var entry in document.RootElement.EnumerateObject())
            {
                if (!int.TryParse(entry.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var position))
                {
                    throw new InvalidOperationException("The hiragana reading has an invalid offset.");
                }
                projection[position] = entry.Value;
            }
            return paragraphs.Select(paragraph => paragraph with
            {
                Pieces = paragraph.Pieces.Select(piece => Present(piece, projection)).ToList(),
            }).ToList();
        }
        catch (JsonException error)
        {
            throw new InvalidOperationException("The hiragana reading is damaged.", error);
        }
    }

    private static ReadingPiece Present(ReadingPiece piece, IReadOnlyDictionary<int, JsonElement> projection)
    {
        if (!projection.TryGetValue(piece.Start, out var replacement))
        {
            // Unchanged particles retain their contextual pronunciation, including は, へ and を.
            return piece.Ruby.Count == 0 ? piece : piece with { Ruby = [] };
        }

        if (!replacement.TryGetProperty("text", out var spelling) || spelling.GetString() is not { Length: > 0 } text)
        {
            throw new InvalidOperationException("The hiragana reading is incomplete.");
        }

        return piece with
        {
            OriginalText = piece.Text,
            Text = text,
            Ruby = [],
            Pronunciation = text,
            Romaji = replacement.TryGetProperty("romaji", out var romanization) ? romanization.GetString() : null,
        };
    }
}
