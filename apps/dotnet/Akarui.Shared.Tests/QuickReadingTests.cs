using Akarui.Shared.Reading;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>A tiny, deterministic pack: two exact matches, one nearby level, and a forbidden script.</summary>
public sealed class QuickReadingTests
{
    private static Task<ReadingLibrary> MakeLibraryAsync(ScratchDirectory scratch)
    {
        var path = scratch.PathOf("pack.sqlite");
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE samples (id INTEGER PRIMARY KEY, estimated_level INTEGER, script TEXT);
            INSERT INTO samples VALUES (1, 6, 'hiragana'), (2, 6, 'hiragana'), (3, 5, 'hiragana'), (4, 6, NULL);
            CREATE VIEW texts AS SELECT id, CAST(id AS TEXT) AS uid, 'Example' AS title, NULL AS subtitle,
                NULL AS title_english, '' AS author, '' AS origin, estimated_level, NULL AS assigned_level,
                6.0 AS difficulty, 40 AS characters, 2 AS reading_minutes, 0 AS unique_kanji,
                'food' AS primary_category, CASE WHEN id <= 2 THEN 'きゃく' WHEN id = 4 THEN 'あいうえお、かきくけこ。' ELSE '' END AS excerpt, script FROM samples;
            CREATE VIEW text_categories AS SELECT id AS text_id, primary_category AS category FROM texts;
            -- Uncompressed DEFLATE block: two kanji, first occurring 17 times and the second 3 times.
            CREATE VIEW text_profiles AS SELECT id AS text_id,
                CASE WHEN id = 4 THEN X'010500FAFF0201110103' ELSE X'' END AS kanji, X'' AS vocabulary FROM samples;
            CREATE TABLE kanji (id, symbol, akarui_level);
            INSERT INTO kanji VALUES (1, '水', 5), (2, '日', 5);
            CREATE TABLE vocabulary (id, kanji, is_akarui_word, is_common, is_kana_only, is_content_word);
            """;
        command.ExecuteNonQuery();

        return ReadingLibrary.OpenAsync(path);
    }

    [Fact]
    public async Task OnlyExhaustedFiltersAreRelaxedAndScriptIsNeverDropped()
    {
        using var scratch = new ScratchDirectory();
        using var library = await MakeLibraryAsync(scratch);
        var settings = new QuickReadingSettings("food", ReadingLevel.Beginner, QuickReadingLength.Short, ReadingScript.Hiragana);
        Task<QuickReadingChoice?> ChooseAsync(HashSet<int> skipped) =>
            QuickReading.ChooseAsync(library, ReaderProfile.Empty, new ReadingHistory.Snapshot([]), settings, skipped);

        var lastMatch = await ChooseAsync([1]);
        Assert.NotNull(lastMatch);
        Assert.Equal(2, lastMatch.Text.Id);
        Assert.Empty(lastMatch.Relaxed);
        var fallback = await ChooseAsync([1, 2]);
        Assert.NotNull(fallback);
        Assert.Equal(3, fallback.Text.Id);
        Assert.Equal("level", Assert.Single(fallback.Relaxed));
        Assert.Null(await ChooseAsync([1, 2, 3]));
    }

    [Fact]
    public async Task SuggestionsRequireNewMaterialAndAnUnopenedText()
    {
        using var scratch = new ScratchDirectory();
        using var library = await MakeLibraryAsync(scratch);
        using var history = ReadingHistory.Open(scratch.PathOf("history.sqlite"));
        await history.RecordOpeningAsync("1", "First");
        var snapshot = await history.SnapshotAsync();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (connection, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var engine = connection;
        await engine.SendAsync("character.mark-known", new { symbol = "きゃ" });
        await engine.SendAsync("character.mark-known", new { symbol = "く" });
        var match = await ReadingState.SuggestAfterStudyAsync(engine, library, ReaderProfile.Empty, snapshot, ["きゃ"]);
        Assert.Equal("2", match?.Uid);
        Assert.Null(await ReadingState.SuggestAfterStudyAsync(engine, library, ReaderProfile.Empty, snapshot, ["キャ"]));
        await history.RecordOpeningAsync("2", "Second");
        await history.SetFinishedAsync("2", true);
        snapshot = await history.SnapshotAsync();
        Assert.Equal(1, snapshot.FinishedCount);
        Assert.Equal(1, snapshot.InProgressCount);
        Assert.Null(await ReadingState.SuggestAfterStudyAsync(engine, library, ReaderProfile.Empty, snapshot, ["きゃく"]));
    }

    [Fact]
    public async Task OneFamiliarVowelIsNotEnoughToRecommendAnEntireText()
    {
        using var scratch = new ScratchDirectory();
        using var library = await MakeLibraryAsync(scratch);
        var history = new ReadingHistory.Snapshot([]);
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (connection, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var engine = connection;
        await engine.SendAsync("character.mark-known", new { symbol = "あ" });
        var signs = new Dictionary<string, double> { ["水"] = 0.8 };
        Task<ReadingTextSummary?> SuggestAsync() =>
            ReadingState.SuggestAfterStudyAsync(engine, library, new ReaderProfile(signs, 0.8), history, ["あ"]);

        Assert.Null(await SuggestAsync());
        foreach (var sign in "いうえおかきく")
        {
            await engine.SendAsync("character.mark-known", new { symbol = sign.ToString() });
        }

        Assert.Null(await SuggestAsync()); // Only eight of the ten signs, ignoring punctuation.
        await engine.SendAsync("character.mark-known", new { symbol = "け" });
        signs["水"] = 0.7;
        Assert.Null(await SuggestAsync()); // Nine signs, but less than 85% weighted kanji coverage.
        signs["水"] = 0.8;
        Assert.Equal(4, (await SuggestAsync())?.Id); // Exactly 90% of signs and 85% of kanji.
    }

    [Fact]
    public async Task OldReadMarkerAndRankingSurviveTwoHundredNewerTexts()
    {
        using var scratch = new ScratchDirectory();
        using var history = ReadingHistory.Open(scratch.PathOf("history.sqlite"));
        await history.RecordOpeningAsync("1", "First");
        await history.SetFinishedAsync("1", true);
        for (var index = 1; index <= 200; index++)
        {
            await history.RecordOpeningAsync($"other-{index}", "Other");
        }

        var snapshot = await history.SnapshotAsync();
        Assert.Equal(201, snapshot.NewestFirst.Count);
        Assert.NotNull(snapshot.ByUid["1"].FinishedAt);
        using var library = await MakeLibraryAsync(scratch);
        var settings = new QuickReadingSettings(Level: ReadingLevel.Beginner, Script: ReadingScript.Hiragana);
        var choice = await QuickReading.ChooseAsync(library, ReaderProfile.Empty, snapshot, settings, new HashSet<int>());
        Assert.NotNull(choice);
        Assert.Equal(2, choice.Text.Id);
    }
}
