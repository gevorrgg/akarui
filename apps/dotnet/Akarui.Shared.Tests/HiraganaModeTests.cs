using System.IO.Compression;
using System.Text;
using Akarui.Shared.Reading;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>The reading aid changes what is displayed, not the work, the learner or the source offsets.</summary>
public sealed class HiraganaModeTests
{
    [Fact]
    public async Task LibraryAndQuickReadingUseEditionMinutesButKeepOriginalLevelAndKnowledge()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("reading.sqlite");
        CreatePack(path);
        using var library = await ReadingLibrary.OpenAsync(path);
        var filter = new ReadingFilter(Level: ReadingLevel.Beginner, Script: ReadingScript.Hiragana);
        var edition = Assert.Single((await library.PageAsync(filter, 0, 10)).Texts);
        Assert.Equal("かさ", edition.Title);
        Assert.Equal("かさ を ください。", edition.Excerpt);
        Assert.Equal(24, edition.ReadingMinutes);
        Assert.Equal(ReadingLevel.N4, edition.Level);
        Assert.Equal(ReadingLevel.Beginner, edition.HiraganaLevel);
        Assert.Equal(edition, Assert.Single((await library.PageAsync(filter with { Search = "かさ" }, 0, 10)).Texts));
        Assert.Equal(edition, Assert.Single((await library.PageAsync(filter with { Level = ReadingLevel.N4 }, 0, 10)).Texts));
        Assert.Empty((await library.PageAsync(filter with { Script = ReadingScript.Any }, 0, 10)).Texts);

        Task<QuickReadingChoice?> Choose(QuickReadingSettings settings) =>
            QuickReading.ChooseAsync(library, ReaderProfile.Empty, new ReadingHistory.Snapshot([]), settings, new HashSet<string>());

        var longReading = new QuickReadingSettings(Length: QuickReadingLength.Long, Script: ReadingScript.Hiragana);
        var choice = Assert.IsType<QuickReadingChoice>(await Choose(longReading));
        Assert.Equal(edition, choice.Text);
        Assert.Equal(0, choice.KnownKanjiShare);
        Assert.Equal("傘", Assert.Single(choice.NewKanji));
        Assert.False(choice.IsHarderThanWanted);
        Assert.Null(await Choose(longReading with { Script = ReadingScript.Any }));
        Assert.Null(await Choose(longReading with { Length = QuickReadingLength.Medium }));
    }

    [Fact]
    public async Task ExpandedSpellingPreservesSentenceAndFragmentBoundariesAndUnchangedParticles()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("reading.sqlite");
        CreatePack(path);
        using var library = await ReadingLibrary.OpenAsync(path);
        var assisted = await library.DocumentAsync("request", hiragana: true);
        var pieces = Assert.Single(assisted.Paragraphs).Pieces;
        var umbrella = Assert.Single(pieces, piece => piece.VocabularyId == 42);
        Assert.Equal("傘", umbrella.OriginalText);
        Assert.Equal("かさ", umbrella.Text);
        Assert.Equal("かさ", umbrella.Speech);
        Assert.Equal("kasa", umbrella.Romaji);
        Assert.Equal(new ReadingRange(0, 1), umbrella.Range);
        Assert.Equal("umbrella", assisted.Passages.Translation(umbrella.Range));
        Assert.All(pieces, piece => Assert.Empty(piece.Ruby));
        Assert.Equal("お", Assert.Single(pieces, piece => piece.Text == "を").Speech);
        var request = Assert.Single(pieces, piece => piece.Text == "ください");
        Assert.Equal(new ReadingRange(4, 8), request.Range);
        var sentence = assisted.Passages.SentenceAt(request);
        Assert.Equal("かさ を ください。", assisted.Passages.Text(sentence));
        Assert.Equal("Please give me an umbrella.", assisted.Passages.Translation(sentence));
        var original = await library.DocumentAsync("request");
        Assert.Equal(assisted.Summary.Uid, original.Summary.Uid);
        Assert.Equal("傘", original.Summary.Title);
        Assert.Equal(12, original.Summary.ReadingMinutes);
        Assert.Equal("傘 を ください。", original.Passages.Text(sentence));
        Assert.Single(original.Paragraphs[0].Pieces[0].Ruby);
    }

    [Fact]
    public void ContinueReadingRemembersEachEditionWithoutForkingHistory()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("device.json");
        var preferences = new ReadingPreferences().WithHiraganaMode("a", true).WithHiraganaMode("b", true);
        new DevicePreferences { Reading = preferences.WithHiraganaMode("a", false) }.Save(path);
        var restored = DevicePreferences.Load(path).Reading;
        Assert.Equal("b", Assert.Single(restored.HiraganaTextUids));
        Assert.Same(restored, restored.WithHiraganaMode("b", true));
    }

    private static void CreatePack(string path)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE VIEW texts AS SELECT 1 AS id, 'request' AS uid, '傘' AS title, NULL AS subtitle, NULL AS title_english,
                '' AS author, '' AS author_reading, '' AS origin, 4 AS estimated_level, 4 AS assigned_level, 28.0 AS difficulty,
                9 AS characters, 12 AS reading_minutes, 1 AS unique_kanji, NULL AS primary_category, '傘 を ください。' AS excerpt,
                '' AS keywords, 1 AS source_id, '' AS source_url, '' AS licence, '' AS attribution, NULL AS publication,
                NULL AS processing_notes, '' AS imported_at, 1 AS difficulty_version, NULL AS script;
            CREATE VIEW sources AS SELECT 1 AS id, 'Test' AS name, '' AS url, NULL AS notes;
            CREATE TABLE text_categories (text_id, category);
            CREATE TABLE kanji (id, symbol, akarui_level);
            INSERT INTO kanji VALUES (1, '傘', 4);
            CREATE TABLE vocabulary (id, kanji, is_akarui_word, is_common, is_kana_only, is_content_word, lemma, reading, occurrences);
            CREATE TABLE text_profiles (text_id, kanji, vocabulary);
            INSERT INTO text_profiles VALUES (1, $kanji, X'');
            CREATE TABLE text_content (text_id, body, body_bytes, structure, structure_bytes, readings, readings_bytes, translation, alignments);
            INSERT INTO text_content VALUES (1, $body, 0, $structure, 0, X'', 0, NULL,
                '[{"start":0,"end":8,"translation":"Please give me an umbrella.","sentence":true},
                  {"start":0,"end":1,"translation":"umbrella","sentence":false}]');
            CREATE TABLE forms (id, vocabulary_id, surface, ruby, confidence, pronunciation, romaji, meaning);
            INSERT INTO forms VALUES (1, 42, '傘', '0,1,かさ', 1, 'かさ', 'kasa', 'umbrella'),
                                     (2, 43, 'を', NULL, 1, 'お', 'o', NULL),
                                     (3, 44, 'ください', NULL, 1, 'ください', 'kudasai', 'please give me …');
            CREATE TABLE hiragana_readings (text_id INTEGER PRIMARY KEY, level, minutes, title, excerpt, projection);
            INSERT INTO hiragana_readings VALUES (1, 6, 24, 'かさ', 'かさ を ください。', '{"0":{"text":"かさ","romaji":"kasa"}}');
            """;
        command.Parameters.AddWithValue("$body", Compressed(Encoding.UTF8.GetBytes("傘 を ください。")));
        command.Parameters.AddWithValue("$structure", Compressed([1, 1, 18, 1, 0, 9, 3, 0, 1, 2, 1, 1, 3, 1, 4, 4, 0]));
        command.Parameters.AddWithValue("$kanji", Compressed([1, 1, 1]));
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
