using System.IO.Compression;
using System.Text;
using Akarui.Shared.Reading;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>Verify the actual pack decoder as well as the common desktop selection model.</summary>
public sealed class ReadingPassageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OldAndNewPacksKeepTheLemmaAndShowTheTappedForm(bool withAlignments)
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("reading.sqlite");
        CreatePack(path, withAlignments);
        using var library = await ReadingLibrary.OpenAsync(path);
        var document = await library.DocumentAsync("request");
        var piece = Assert.Single(document.Paragraphs[0].Pieces, part => part.VocabularyId.HasValue);
        var word = new ReadingVocabulary(42, "くださる", "くださる", "動詞", "to give", true, true, []);
        var display = WordWording.Describe(piece, word);
        Assert.Equal(word.Id, piece.VocabularyId);
        Assert.Equal("ください", piece.Text);
        Assert.Equal("ください", piece.Speech);
        Assert.Equal(withAlignments ? "kudasai" : null, piece.Romaji);
        Assert.Equal(withAlignments ? "please give me …" : "to give", display.Meaning);
        Assert.Contains("くださる", display.Details);
        Assert.Null(display.Reading);

        var sentence = document.Passages.SentenceAt(piece);
        Assert.Equal("これ を ください。", document.Passages.Text(sentence));
        Assert.Equal(withAlignments ? "Please give me this." : null, document.Passages.Translation(sentence));
        Assert.Null(document.Passages.Translation(piece.Range));
    }

    [Fact]
    public void SelectionsUseTheExactOccurrenceAndDoNotBorrowANeighbouringTranslation()
    {
        const string body = "これ を ください。\nこれ を ください。";
        var passages = new ReadingPassages(body, [], """
            [
              {"start":0,"end":9,"translation":"Please give me this.","sentence":true},
              {"start":11,"end":20,"translation":"This one, please.","sentence":true},
              {"start":11,"end":15,"translation":"this one","sentence":false}
            ]
            """);
        var first = new ReadingPiece(3, "これ", [], 12, [], 11, "これ", "kore", null);
        var last = new ReadingPiece(4, "を", [], 13, [], 14, "お", "o", null);
        var selection = new ReaderSelection();
        Assert.False(selection.Select(passages, first, false));
        Assert.True(selection.Select(passages, first, true));
        Assert.Equal("This one, please.", passages.Translation(selection.Range!.Value));
        Assert.True(selection.Select(passages, last, false));
        Assert.Equal("これ を", passages.Text(selection.Range!.Value));
        Assert.Equal("this one", passages.Translation(selection.Range!.Value));
        Assert.Equal("Please give me this. This one, please.", passages.Translation(new(0, body.Length)));
        Assert.Null(passages.Translation(new(5, 20)));
        selection.Close();
        Assert.Null(selection.Range);
        Assert.False(selection.IsActive);
    }

    [Theory]
    [InlineData("さんびゃくえん")]
    [InlineData("三百円")]
    [InlineData("300円")]
    public void APrejoinedCounterHasOneSurfaceAndOneMeaningEvenWithoutACourseWord(string spelling)
    {
        var decoded = new PackStructure.Decoded();
        decoded.Paragraphs.Add(new(spelling.Length, false));
        decoded.Tokens.Add(new(0, spelling.Length, 1));
        var forms = new Dictionary<int, ReadingForm>
        {
            [1] = new(null, spelling, [], 1, "さんびゃくえん", "sanbyaku en", "300 yen"),
        };
        var paragraph = Assert.Single(PackStructure.BuildParagraphs(spelling, decoded, [], forms));
        var price = Assert.Single(paragraph.Pieces);
        Assert.True(price.IsWord);
        Assert.Equal(new ReadingRange(0, spelling.Length), price.Range);
        Assert.Equal("さんびゃくえん", price.Speech);
        Assert.Equal("sanbyaku en", price.Romaji);
        Assert.Equal("300 yen", WordWording.Describe(price, null).Meaning);
    }

    [Fact]
    public void SourceRubyJoiningSeveralTokensCannotUseTheFirstWordsMarksOrGloss()
    {
        var decoded = new PackStructure.Decoded();
        decoded.Paragraphs.Add(new(3, false));
        decoded.Tokens.Add(new(0, 1, 1));
        decoded.Tokens.Add(new(1, 2, 2));
        decoded.ExplicitRuby.Add(new(0, 3, 0));
        var forms = new Dictionary<int, ReadingForm> { [1] = new(23, "三", [], 1, "さん", "san", "three") };
        var paragraph = Assert.Single(PackStructure.BuildParagraphs("三百円", decoded, ["さんびゃくえん"], forms));
        var joined = Assert.Single(paragraph.Pieces);
        Assert.Equal("三百円", joined.Text);
        Assert.Equal("さんびゃくえん", joined.Speech);
        Assert.Null(joined.VocabularyId);
        Assert.Null(joined.Romaji);
        Assert.Null(joined.Meaning);
        Assert.Contains("No offline translation", WordWording.Describe(joined, null).Meaning);
    }

    private static void CreatePack(string path, bool withAlignments)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE VIEW texts AS SELECT 1 AS id, 'request' AS uid, 'Request' AS title, NULL AS subtitle, NULL AS title_english,
                '' AS author, '' AS origin, 6 AS estimated_level, NULL AS assigned_level, 6.0 AS difficulty,
                10 AS characters, 1 AS reading_minutes, 0 AS unique_kanji, NULL AS primary_category, '' AS excerpt,
                '' AS keywords, 1 AS source_id, '' AS source_url, '' AS licence, '' AS attribution, NULL AS publication,
                NULL AS processing_notes, '' AS imported_at, 1 AS difficulty_version;
            CREATE VIEW sources AS SELECT 1 AS id, 'Test' AS name, '' AS url, NULL AS notes;
            CREATE TABLE text_categories (text_id, category);
            CREATE TABLE text_content (text_id, body, body_bytes, structure, structure_bytes, readings, readings_bytes, translation);
            INSERT INTO text_content VALUES (1, $body, 0, $structure, 0, X'', 0, NULL);
            CREATE TABLE forms (id, vocabulary_id, surface, ruby, confidence);
            INSERT INTO forms VALUES (1, 42, 'ください', NULL, 1);
            """;
        command.Parameters.AddWithValue("$body", Compressed(Encoding.UTF8.GetBytes("これ を ください。")));
        command.Parameters.AddWithValue("$structure", Compressed([1, 1, 20, 1, 0, 10, 1, 5, 4, 2, 0]));
        command.ExecuteNonQuery();

        if (!withAlignments) return;
        command.CommandText = """
            ALTER TABLE forms ADD COLUMN pronunciation TEXT;
            ALTER TABLE forms ADD COLUMN romaji TEXT;
            ALTER TABLE forms ADD COLUMN meaning TEXT;
            UPDATE forms SET pronunciation = 'ください', romaji = 'kudasai', meaning = 'please give me …';
            ALTER TABLE text_content ADD COLUMN alignments TEXT;
            UPDATE text_content SET alignments = '[{"start":0,"end":9,"translation":"Please give me this.","sentence":true}]';
            """;
        command.ExecuteNonQuery();
    }

    private static byte[] Compressed(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var stream = new DeflateStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            stream.Write(bytes);
        }
        return output.ToArray();
    }
}
