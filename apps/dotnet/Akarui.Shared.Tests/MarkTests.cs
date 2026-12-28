using Akarui.Shared.Protocol;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>The desktop clients share the same optimistic controls and SQLite transaction boundary.</summary>
public sealed class MarkTests
{
    [Fact]
    public async Task RapidEditsLeaveTheIntroductionUntouchedAndFollowTheCharacterIntoDrawing()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var session = new StudySession(engine);
        var first = await session.StartAsync();
        var initial = Assert.IsType<MarkState>(first.Mark);
        var buttons = new MarkEditor(engine, initial);
        Assert.False(initial.Difficult);
        Assert.False(initial.Saved);

        var flag = buttons.ToggleDifficultAsync();
        Assert.Equal(initial with { Difficult = true }, buttons.Displayed);
        var save = buttons.ToggleSavedAsync();
        Assert.Equal(initial with { Difficult = true, Saved = true }, buttons.Displayed);
        var clear = buttons.ToggleDifficultAsync();
        await Task.WhenAll(flag, save, clear);
        Assert.Equal(initial with { Saved = true }, buttons.Displayed);
        Assert.Same(first, session.Step);
        Assert.Empty(database.LoadProgress().Characters);
        Assert.Equal(0, database.CountReviews());

        var drawing = await session.ContinueAsync();
        Assert.True(drawing.IsQuestion);
        Assert.Equal(buttons.Displayed, drawing.Mark);
        var answer = await session.GiveUpAsync();
        Assert.Equal(buttons.Displayed, answer.Mark);
        await buttons.ToggleSavedAsync();
        Assert.Equal(initial, buttons.Displayed);
        Assert.Same(answer, session.Feedback);

        var sameTarget = initial with { Difficult = true, Saved = true };
        buttons.ApplyReview(sameTarget);
        buttons.ApplyReview(sameTarget with { Id = "word:美しい", Saved = false });
        Assert.Equal(sameTarget, buttons.Displayed);
        buttons.ApplyReview(sameTarget with { Difficult = false });
        Assert.Equal(initial with { Saved = true }, buttons.Displayed);
    }

    [Fact]
    public async Task WordFlagsAndBookmarksSurviveRestartWithoutMakingTheWordKnown()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        const string text = "美しい";
        MarkState word;
        using (engine)
        {
            var lookup = await engine.SendAsync<MarkLookup>("marks.get", new { kind = "word", text, reading = "うつくしい" });
            word = Assert.IsType<MarkState>(lookup.Mark);
            var buttons = new MarkEditor(engine, word);
            await buttons.ToggleSavedAsync();
            await buttons.ToggleDifficultAsync();
            var detail = await engine.SendAsync<CharacterDetail>("character", new { symbol = "美" });
            Assert.Equal(buttons.Displayed, Assert.Single(detail.Words, entry => entry.Text == text).Mark);
            Assert.False(detail.Mark?.Difficult);
            Assert.False(detail.Mark?.Saved);
            var ids = new[] { "saved-characters", "saved-words", "difficult-characters", "difficult-words" };
            var menu = await engine.SendAsync<PracticeLibrary>("quick.save", new { ids });
            Assert.Equal(ids, menu.Pinned.Select(pin => pin.Id));
            var empty = await new StudySession(engine).StartAsync(focus: new SessionFocus(QuickId: "saved-characters"));
            Assert.True(empty.Summary?.IsEmpty);
            Assert.False(string.IsNullOrEmpty(empty.Summary?.EmptyText));
        }

        var (reopened, home) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = reopened;
        Assert.Equal(4, home.QuickPractice!.Count);
        var cards = new CollectionBrowser(reopened, difficultOnly: false) { FilterIndex = 1, Search = text };
        var stale = cards.LoadAsync(afterTyping: true);
        var saved = Assert.IsType<CardCollection>(await cards.LoadAsync());
        Assert.Null(await stale);
        var entry = Assert.Single(saved.Entries);
        Assert.Equal(word with { Difficult = true, Saved = true }, entry.Mark);
        Assert.Equal(entry.Mark, (await cards.GetWordAsync(entry)).Mark);
        Assert.Equal("saved-words", cards.Practice?.QuickId);
        Assert.Equal(text, cards.Practice?.Search);

        var exercises = new CollectionBrowser(reopened, difficultOnly: true) { Kind = "word", FilterIndex = 1 };
        var marked = Assert.IsType<CardCollection>(await exercises.LoadAsync());
        Assert.Equal(entry, Assert.Single(marked.Entries));
        await new MarkEditor(reopened, entry.Mark).ToggleDifficultAsync();
        Assert.Empty((await exercises.LoadAsync())!.Entries);
        Assert.Null(exercises.Practice);
        Assert.True(Assert.Single((await cards.LoadAsync())!.Entries).Mark.Saved);
        Assert.Empty(database.LoadProgress().Words);
        Assert.Empty(database.LoadProgress().Characters);
        Assert.Equal(0, database.CountReviews());
    }

    [Fact]
    public async Task FailedMarkWriteRestoresTheButtonsAndKeepsTheSessionAlive()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var session = new StudySession(engine);
        var first = await session.StartAsync();
        var initial = Assert.IsType<MarkState>(first.Mark);
        var buttons = new MarkEditor(engine, initial);
        var failures = 0;
        buttons.WriteFailed += () => ++failures;
        using var other = new SqliteConnection($"Data Source={database.FilePath};Pooling=False");
        other.Open();
        using var command = other.CreateCommand();
        command.CommandText = """
            CREATE TRIGGER prevent_save BEFORE INSERT ON general
            BEGIN SELECT RAISE(ABORT, 'temporary write failure'); END;
            """;
        command.ExecuteNonQuery();

        var failed = buttons.ToggleSavedAsync();
        var queued = engine.SendAsync<MarkLookup>("marks.get", new { id = initial.Id });
        await failed;
        Assert.Equal(1, failures);
        Assert.Equal(initial, buttons.Displayed);
        Assert.Equal(initial, (await queued).Mark);

        command.CommandText = "DROP TRIGGER prevent_save";
        command.ExecuteNonQuery();
        await buttons.ToggleDifficultAsync();
        var next = await session.ContinueAsync();
        Assert.Equal(initial with { Difficult = true }, next.Mark);
    }
}
