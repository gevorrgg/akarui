using System.Diagnostics;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class EngineConnectionTests
{
    [Fact]
    public async Task ASessionSavesProgressThatIsThereAfterRestarting()
    {
        using var scratch = new ScratchDirectory();
        var path = scratch.PathOf("progress.sqlite");
        var now = EngineTestSetup.ScenarioStart;

        using (var database = ProgressDatabase.Open(path))
        {
            var (engine, home) = await EngineTestSetup.StartAsync(database, () => now);
            using var _ = engine;
            Assert.False(home.HasStarted);
            Assert.Equal("hiragana", home.Script);
            Assert.Equal("あ", home.NextSymbol);
            Assert.Equal("Automatic: Hiragana → Katakana → Kanji", home.AutomaticRoute?.Description);

            var session = new StudySession(engine);
            var step = await session.StartAsync();
            Assert.Equal(home.NextSymbol, step.Card?.Symbol);

            // New cards, their two drawings and the quick check are not reviews.
            for (var count = 0; count < 40 && !session.HasEnded && database.CountReviews() == 0; count++)
            {
                now += 5000;
                step = await GoOnAsync(session, step);
            }

            await session.CloseAsync();
        }

        using var reopenedDatabase = ProgressDatabase.Open(path);
        var (reopenedEngine, reopenedHome) = await EngineTestSetup.StartAsync(reopenedDatabase, () => now);
        using var __ = reopenedEngine;

        Assert.True(reopenedHome.HasStarted);
        Assert.NotNull(reopenedHome.AutomaticRoute);
        Assert.True(reopenedDatabase.CountReviews() > 0);
    }

    /// <summary>Looks at a card, or answers a question rightly where that needs no drawing, and continues.</summary>
    private static async Task<SessionStep> GoOnAsync(StudySession session, SessionStep step)
    {
        switch (step.Question)
        {
            case null:
                break;
            case ChoiceQuestion choice:
                await session.AnswerAsync(Answers.Choice(choice.Solution));
                break;
            case TypingQuestion typing:
                await session.AnswerAsync(Answers.Typing(typing.Solution));
                break;
            default:
                await session.GiveUpAsync();
                break;
        }

        return await session.ContinueAsync();
    }

    [Fact]
    public async Task AFailedWriteDiscardsUnsavedProgressBeforeTheNextQueuedRequest()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var __ = engine;
        await engine.SendAsync("character.mark-known", new { symbol = "水" });
        await engine.SendAsync("session.start", new { symbols = new[] { "日" } });

        // Fail the second part of the transaction, after the character itself was written.
        using var connection = new SqliteConnection($"Data Source={database.FilePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TRIGGER prevent_save BEFORE INSERT ON general
            BEGIN SELECT RAISE(ABORT, 'temporary write failure'); END;
            """;
        command.ExecuteNonQuery();

        var failedWrite = engine.SendAsync("character.mark-known", new { symbol = "日" });
        var queuedRead = engine.SendAsync<CharacterDetail>("character", new { symbol = "日" });
        await Assert.ThrowsAsync<SqliteException>(() => failedWrite);
        Assert.False((await queuedRead).IsIntroduced);
        Assert.Equal("水", Assert.Single(database.LoadProgress().Characters).GetProperty("symbol").GetString());
        Assert.Equal(1, (await engine.SendAsync<HomeState>("home")).Today.LearnedCount);
        var sessionError = await Assert.ThrowsAsync<EngineException>(() => engine.SendAsync("session.continue"));
        Assert.Equal("no-session", sessionError.Code);
        var exercises = await engine.SendAsync<ExerciseInfo[]>("exercises");
        Assert.Contains(exercises, exercise => exercise.NeedsAudio && exercise.CanBeHeard);

        command.CommandText = "DROP TRIGGER prevent_save";
        command.ExecuteNonQuery();
        await engine.SendAsync("character.mark-known", new { symbol = "日" });
        Assert.Equal(2, (await engine.SendAsync<HomeState>("home")).Today.LearnedCount);
        Assert.Contains(database.LoadProgress().Characters, character => character.GetProperty("symbol").GetString() == "日");
    }

    [Fact]
    public async Task ACardMarkedToRepeatMoreOftenIsListedUntilItIsUnmarked()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var __ = engine;
        await engine.SendAsync("character.mark-known", new { symbol = "日" });

        var marked = await engine.SendAsync<CharacterDetail>("character.repeat-often", new { symbol = "日", isRepeated = true });
        var repeats = await engine.SendAsync<RepeatsState>("repeats");
        var unmarked = await engine.SendAsync<CharacterDetail>("character.repeat-often", new { symbol = "日", isRepeated = false });

        Assert.True(marked.IsRepeatedOften);
        Assert.Equal("日", Assert.Single(repeats.Marked).Symbol);
        Assert.False(unmarked.IsRepeatedOften);
    }

    [Fact]
    public async Task AnAlphabetMarkedAsKnownIsNotOfferedAgain()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var __ = engine;
        await engine.SendAsync("settings.change", new { group = "study", key = "script", value = "hiragana" });

        var before = await engine.SendAsync<HomeState>("home");
        var after = await engine.SendAsync<HomeState>("kana.mark-known", new { script = before.KanaToConfirm!.Script });

        Assert.Equal("katakana", after.KanaToConfirm?.Script);
        await engine.SendAsync("settings.change", new { group = "study", key = "script", value = "hiragana" });
        Assert.Null((await engine.SendAsync<HomeState>("home")).KanaToConfirm);
        Assert.True(database.LoadProgress().Characters.Count > 40);
    }

    /// <summary>The one question of several drawings: each kanji is drawn in turn, then all are sent together.</summary>
    [Fact]
    public void AWordWrittenByHandIsAnsweredWithAllItsDrawings()
    {
        using var drawing = System.Text.Json.JsonDocument.Parse("""{ "kind": "guided" }""");

        var answer = System.Text.Json.JsonSerializer.Serialize(Answers.WordDrawing([drawing.RootElement], hasSeenReading: true), AkaruiJson.Options);

        Assert.Equal("""{"drawings":[{"kind":"guided"}],"hasSeenReading":true}""", answer.Replace(" ", ""));
    }

    [Fact]
    public async Task EveryKindOfStepCanBeRead()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var now = EngineTestSetup.ScenarioStart;
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => now);
        using var __ = engine;

        var settings = await engine.SendAsync<SettingsState>("settings");
        var statistics = await engine.SendAsync<StatisticsState>("statistics");
        var browse = await engine.SendAsync<BrowseState>("browse", new { script = "kanji", level = 5 });
        var detail = await engine.SendAsync<CharacterDetail>("character", new { symbol = "日" });
        var drawing = await engine.SendAsync<DrawingState>("drawing.start", new { symbol = "日" });

        Assert.Equal("Study", settings.Sections[0].Title);
        Assert.Equal(7, statistics.Forecast.Count);
        Assert.NotEmpty(browse.Tiles);
        Assert.Equal(2, detail.Card.Readings.Count);
        Assert.Equal(4, drawing.Strokes.Points.Count);
    }

    [Fact]
    public async Task FailuresArriveAsEngineExceptionsWithTheirCode()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var __ = engine;

        var error = await Assert.ThrowsAsync<EngineException>(() => engine.SendAsync("session.continue"));

        Assert.Equal("no-session", error.Code);
    }

    [Fact]
    public async Task StartingAndChoosingQuestionsIsQuickEnough()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var now = EngineTestSetup.ScenarioStart;
        var startWatch = Stopwatch.StartNew();
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => now);
        using var __ = engine;
        startWatch.Stop();

        var session = new StudySession(engine);
        var stepWatch = Stopwatch.StartNew();
        var step = await session.StartAsync();
        var slowestStep = stepWatch.Elapsed;

        for (var count = 0; count < 20 && !session.HasEnded; count++)
        {
            now += 5000;
            stepWatch.Restart();
            step = await GoOnAsync(session, step);
            slowestStep = stepWatch.Elapsed > slowestStep ? stepWatch.Elapsed : slowestStep;
        }

        TestContext.Current.SendDiagnosticMessage($"Start: {startWatch.ElapsedMilliseconds} ms, slowest step: {slowestStep.TotalMilliseconds:F0} ms");
        Assert.True(startWatch.Elapsed < TimeSpan.FromSeconds(10), $"Starting took {startWatch.Elapsed}.");
        Assert.True(slowestStep < TimeSpan.FromSeconds(1), $"A step took {slowestStep}.");
    }
}
