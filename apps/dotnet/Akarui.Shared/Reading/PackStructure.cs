using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Akarui.Shared.Reading;

/// <summary>The structure blob of a text (see tools/reading/pipeline/pack.ts) and how it becomes paragraphs.</summary>
public static class PackStructure
{
    public sealed record Paragraph(int Length, bool IsHeading);

    public sealed record Token(int Start, int Length, int Form);

    public sealed record ExplicitRuby(int Start, int Length, int Confidence);

    public sealed class Decoded
    {
        public List<Paragraph> Paragraphs { get; } = [];
        public int SentenceCount { get; set; }
        public List<Token> Tokens { get; } = [];
        public List<ExplicitRuby> ExplicitRuby { get; } = [];
    }

    public static Decoded Decode(byte[] data)
    {
        var reader = new VarintReader(data);
        var decoded = new Decoded();
        reader.Next();

        var paragraphCount = reader.Next();

        for (var index = 0; index < paragraphCount; index++)
        {
            var value = reader.Next();
            decoded.Paragraphs.Add(new Paragraph(value / 2, value % 2 == 1));
        }

        decoded.SentenceCount = reader.Next();

        for (var index = 0; index < decoded.SentenceCount; index++)
        {
            reader.Next();
            reader.Next();
        }

        var end = 0;
        var tokenCount = reader.Next();

        for (var index = 0; index < tokenCount; index++)
        {
            var start = end + reader.Next();
            var length = reader.Next();
            decoded.Tokens.Add(new Token(start, length, reader.Next() - 1));
            end = start + length;
        }

        end = 0;
        var rubyCount = reader.Next();

        for (var index = 0; index < rubyCount; index++)
        {
            var start = end + reader.Next();
            var length = reader.Next();
            decoded.ExplicitRuby.Add(new ExplicitRuby(start, length, reader.Next()));
            end = start + length;
        }

        return decoded;
    }

    /// <summary>
    /// Splits the body into paragraphs of pieces. A piece is a word, except that words under one furigana
    /// of their own (a number compound, or a reading the source gives over two words) are joined, so that
    /// the reading sits over all of them. Offsets are UTF-16 units, as .NET strings count them.
    /// </summary>
    public static List<ReadingParagraph> BuildParagraphs(string units, Decoded decoded, IReadOnlyList<string> explicitReadings, IReadOnlyDictionary<int, ReadingForm> forms)
    {
        string Text(int start, int length)
        {
            var end = Math.Min(units.Length, start + length);

            return start < end ? units[start..end] : "";
        }

        var paragraphs = new List<ReadingParagraph>();
        var tokens = decoded.Tokens;
        var explicitRuby = decoded.ExplicitRuby;
        var tokenIndex = 0;
        var rubyIndex = 0;
        var paragraphStart = 0;
        var pieceNumber = 0;

        for (var paragraphNumber = 0; paragraphNumber < decoded.Paragraphs.Count; paragraphNumber++)
        {
            var paragraph = decoded.Paragraphs[paragraphNumber];
            var paragraphEnd = paragraphStart + paragraph.Length;
            var pieces = new List<ReadingPiece>();
            var position = paragraphStart;

            void AddPiece(int start, int end, int? vocabularyId, IReadOnlyList<Ruby> ruby)
            {
                if (end <= start)
                {
                    return;
                }

                var pieceText = Text(start, end - start);
                pieces.Add(new ReadingPiece(pieceNumber, pieceText, ruby, vocabularyId, ReaderProfile.KanjiIn(pieceText)));
                pieceNumber += 1;
            }

            int? VocabularyOf(int form) => form >= 0 && forms.TryGetValue(form, out var found) ? found.VocabularyId : null;

            while (tokenIndex < tokens.Count && tokens[tokenIndex].Start < paragraphEnd)
            {
                var token = tokens[tokenIndex];

                if (token.Start > position)
                {
                    AddPiece(position, token.Start, null, []);
                }

                while (rubyIndex < explicitRuby.Count && explicitRuby[rubyIndex].Start + explicitRuby[rubyIndex].Length <= token.Start)
                {
                    rubyIndex += 1;
                }

                var pieceEnd = token.Start + token.Length;
                var pieceVocabulary = VocabularyOf(token.Form);
                var ruby = new List<Ruby>();
                var lastToken = tokenIndex;
                var explicitIndex = rubyIndex;

                // Furigana of its own over this word: take in every word it covers.
                while (explicitIndex < explicitRuby.Count && explicitRuby[explicitIndex].Start < pieceEnd)
                {
                    var annotation = explicitRuby[explicitIndex];
                    pieceEnd = Math.Max(pieceEnd, annotation.Start + annotation.Length);

                    while (lastToken + 1 < tokens.Count && tokens[lastToken + 1].Start < pieceEnd)
                    {
                        lastToken += 1;
                        pieceEnd = Math.Max(pieceEnd, tokens[lastToken].Start + tokens[lastToken].Length);
                        pieceVocabulary ??= VocabularyOf(tokens[lastToken].Form);
                    }

                    var reading = explicitIndex < explicitReadings.Count ? explicitReadings[explicitIndex] : "";
                    ruby.Add(new Ruby(annotation.Start - token.Start, annotation.Length, reading, annotation.Confidence == 0));
                    explicitIndex += 1;
                }

                if (ruby.Count == 0 && token.Form >= 0 && forms.TryGetValue(token.Form, out var form))
                {
                    ruby = form.Ruby.ToList();
                }

                AddPiece(token.Start, Math.Min(pieceEnd, paragraphEnd), pieceVocabulary, ruby);
                position = Math.Min(pieceEnd, paragraphEnd);
                tokenIndex = lastToken + 1;
                rubyIndex = explicitIndex;
            }

            if (position < paragraphEnd)
            {
                AddPiece(position, paragraphEnd, null, []);
            }

            paragraphs.Add(new ReadingParagraph(paragraphNumber, paragraph.IsHeading, pieces));
            paragraphStart = paragraphEnd + 1;
        }

        return paragraphs;
    }
}
