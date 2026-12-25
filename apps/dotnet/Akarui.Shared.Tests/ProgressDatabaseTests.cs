using System.Text.Json;
using Akarui.Shared;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class ProgressDatabaseTests
{
    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void ANewDatabaseHasTheCurrentLayoutAndNoProgress()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));

        var progress = database.LoadProgress();

        Assert.Equal(ProgressDatabase.CurrentSchemaVersion, database.SchemaVersion);
        Assert.Empty(progress.Characters);
        Assert.Empty(progress.Words);
        Assert.Null(progress.General);
        Assert.Equal("[]", database.ReadReviewsAsJson());
    }

    [Fact]
    public void ChangesAreSavedAndSurviveReopening()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("progress.sqlite");

        using (var database = ProgressDatabase.Open(path))
        {
            database.Apply(Parse("""
            [
              { "kind": "save-character", "progress": { "symbol": "日", "introducedAt": 1, "learnedAt": null, "memories": {} } },
              { "kind": "save-word", "progress": { "text": "日本", "introducedAt": 1, "memories": {} } },
              { "kind": "save-word", "progress": { "text": "一日", "introducedAt": 1, "memories": {} } },
              { "kind": "delete-word", "text": "一日" },
              { "kind": "save-general", "general": { "version": 3 } },
              { "kind": "add-reviews", "reviews": [ { "symbol": "日", "skill": "meaning", "exerciseId": "e", "score": 1, "reviewedAt": 5 } ] }
            ]
            """));
        }

        using var reopened = ProgressDatabase.Open(path);
        var progress = reopened.LoadProgress();

        Assert.Single(progress.Characters);
        Assert.Equal("日本", Assert.Single(progress.Words).GetProperty("text").GetString());
        Assert.Equal(3, progress.General!.Value.GetProperty("version").GetInt32());
        Assert.Equal(1, reopened.CountReviews());
    }

    [Fact]
    public void ADatabaseFromBeforeWordsWereRememberedOpensWithEverythingInIt()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("progress.sqlite");
        CreateDatabaseOfVersion1(path);

        using var database = ProgressDatabase.Open(path);
        var progress = database.LoadProgress();

        Assert.Equal(ProgressDatabase.CurrentSchemaVersion, database.SchemaVersion);
        Assert.Equal("日", Assert.Single(progress.Characters).GetProperty("symbol").GetString());
        Assert.Equal(3, progress.General!.Value.GetProperty("version").GetInt32());
        Assert.Equal(1, database.CountReviews());
        Assert.Empty(progress.Words);
        Assert.True(File.Exists($"{path}.before-upgrade-from-1"), "A copy is kept before upgrading.");
    }

    /// <summary>The tables exactly as the app created them before version 2.</summary>
    private static void CreateDatabaseOfVersion1(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE characters (symbol TEXT PRIMARY KEY, progress TEXT NOT NULL);
            CREATE TABLE general (id INTEGER PRIMARY KEY CHECK (id = 1), data TEXT NOT NULL);
            CREATE TABLE reviews (id INTEGER PRIMARY KEY AUTOINCREMENT, symbol TEXT NOT NULL, skill TEXT NOT NULL,
                exercise_id TEXT NOT NULL, score REAL NOT NULL, reviewed_at INTEGER NOT NULL);
            CREATE INDEX reviews_by_time ON reviews (reviewed_at);
            INSERT INTO characters VALUES ('日', '{ "symbol": "日", "introducedAt": 1, "learnedAt": null, "memories": {} }');
            INSERT INTO general VALUES (1, '{ "version": 3 }');
            INSERT INTO reviews (symbol, skill, exercise_id, score, reviewed_at) VALUES ('日', 'meaning', 'kanji-meaning', 1, 5);
            PRAGMA user_version = 1;
            """;
        command.ExecuteNonQuery();
    }

    [Fact]
    public void ReplacingEverythingLeavesOnlyWhatTheBackupHolds()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        database.Apply(Parse("""[ { "kind": "save-word", "progress": { "text": "一日" } } ]"""));

        database.Apply(Parse("""
        [ { "kind": "replace-everything", "file": {
            "characters": [ { "symbol": "日" } ], "words": [ { "text": "日本" } ], "general": { "version": 4 }, "reviews": [] } } ]
        """));

        Assert.Equal("日本", Assert.Single(database.LoadProgress().Words).GetProperty("text").GetString());
    }

    [Fact]
    public void AFailedChangeLeavesEverythingAsItWas()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));

        var changes = Parse("""
        [
          { "kind": "save-character", "progress": { "symbol": "日", "introducedAt": 1, "learnedAt": null, "memories": {} } },
          { "kind": "something-unknown" }
        ]
        """);

        Assert.Throws<InvalidOperationException>(() => database.Apply(changes));
        Assert.Empty(database.LoadProgress().Characters);
    }

    [Fact]
    public void ADatabaseFromANewerAppVersionIsNotTouched()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("progress.sqlite");

        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 99";
            command.ExecuteNonQuery();
        }

        var error = Assert.Throws<InvalidOperationException>(() => ProgressDatabase.Open(path));
        Assert.Contains("newer version", error.Message);
    }
}
