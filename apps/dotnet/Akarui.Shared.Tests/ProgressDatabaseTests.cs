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
              { "kind": "save-general", "general": { "version": 3 } },
              { "kind": "add-reviews", "reviews": [ { "symbol": "日", "skill": "meaning", "exerciseId": "e", "score": 1, "reviewedAt": 5 } ] }
            ]
            """));
        }

        using var reopened = ProgressDatabase.Open(path);
        var progress = reopened.LoadProgress();

        Assert.Single(progress.Characters);
        Assert.Equal(3, progress.General!.Value.GetProperty("version").GetInt32());
        Assert.Equal(1, reopened.CountReviews());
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
