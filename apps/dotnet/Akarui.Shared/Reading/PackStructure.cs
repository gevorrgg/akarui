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
        public List<ReadingRange> Sentences { get; } = [];
        public int SentenceCount => Sentences.Count;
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

        var sentenceCount = reader.Next();
        var end = 0;
        for (var index = 0; index < sentenceCount; index++)
        {
            var start = end + reader.Next();
            end = start + reader.Next();
            decoded.Sentences.Add(new ReadingRange(start, end));
        }

        end = 0;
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

            void AddPiece(int start, int end, ReadingForm? form, IReadOnlyList<Ruby> ruby)
            {
                if (end <= start)
                {
                    return;
                }

                var pieceText = Text(start, end - start);
                // A source reading may cover several tokens. Never attribute just the first lemma
                // (including its marks or translation) to the combined surface.
                var pronunciation = ruby.Count == 1 && ruby[0].IsFromSource && ruby[0].Offset == 0 && ruby[0].Length == pieceText.Length
                    ? ruby[0].Reading : form?.Pronunciation;
                pieces.Add(new ReadingPiece(
                    pieceNumber, pieceText, ruby, form?.VocabularyId, ReaderProfile.KanjiIn(pieceText), start,
                    pronunciation, pronunciation == form?.Pronunciation ? form?.Romaji : null, form?.Meaning));
                pieceNumber += 1;
            }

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
                    }

                    var reading = explicitIndex < explicitReadings.Count ? explicitReadings[explicitIndex] : "";
                    ruby.Add(new Ruby(annotation.Start - token.Start, annotation.Length, reading, annotation.Confidence == 0));
                    explicitIndex += 1;
                }

                var form = lastToken == tokenIndex ? forms.GetValueOrDefault(token.Form) : null;
                if (ruby.Count == 0 && form is not null)
                {
                    ruby = form.Ruby.ToList();
                }

                AddPiece(token.Start, Math.Min(pieceEnd, paragraphEnd), form, ruby);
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
