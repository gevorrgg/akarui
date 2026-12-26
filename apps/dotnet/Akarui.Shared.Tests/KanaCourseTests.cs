using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class KanaCourseTests
{
    [Fact]
    public async Task KnowingEachAlphabetAdvancesTheCourse()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, home) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        Assert.True((await engine.SendAsync<SettingsState>("settings")).Values.Study.FollowsKanaCourse);

        var katakana = await engine.SendAsync<HomeState>("kana.mark-known", new { script = home.KanaToConfirm!.Script });
        Assert.Equal("katakana", katakana.Script);
        Assert.Equal("Automatic: Katakana → Kanji", katakana.AutomaticRoute?.Description);
        Assert.Equal("ア", katakana.NextSymbol);
        var kanji = await engine.SendAsync<HomeState>("kana.mark-known", new { script = katakana.KanaToConfirm!.Script });
        Assert.Equal("kanji", kanji.Script);
        Assert.Null(kanji.AutomaticRoute);
        Assert.Null(kanji.KanaToConfirm);
        Assert.False((await engine.SendAsync<SettingsState>("settings")).Values.Study.FollowsKanaCourse);

        await engine.SendAsync("settings.change", new { group = "study", key = "script", value = "hiragana" });
        var manual = await engine.SendAsync<HomeState>("home");
        Assert.Equal("hiragana", manual.Script);
        Assert.Null(manual.AutomaticRoute);
    }

    [Fact]
    public async Task ManualSelectionPersistsWithoutGrantingKnowledge()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);

        using (engine)
        {
            var settings = await engine.SendAsync<SettingsValues>("settings.change", new { group = "study", key = "script", value = "kanji" });
            Assert.False(settings.Values.Study.FollowsKanaCourse);
        }

        var (reopened, afterSelection) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = reopened;
        Assert.Equal("kanji", afterSelection.Script);
        Assert.Null(afterSelection.AutomaticRoute);
        Assert.False(afterSelection.HasStarted);
        Assert.Empty(database.LoadProgress().Characters);
        var first = await new StudySession(reopened).StartAsync();
        Assert.True(first.Card!.IsKanji);
    }

    [Fact]
    public async Task ConfirmingAnAlphabetAfterManualSelectionAdvancesAndPersists()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);

        using (engine)
        {
            await engine.SendAsync("settings.change", new { group = "study", key = "script", value = "hiragana" });
            var manual = await engine.SendAsync<HomeState>("home");
            Assert.Null(manual.AutomaticRoute);
            var next = await engine.SendAsync<HomeState>("kana.mark-known", new { script = manual.KanaToConfirm!.Script });
            Assert.Equal("katakana", next.Script);
        }

        var (reopened, katakana) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = reopened;
        Assert.Equal("katakana", katakana.Script);
        var kanji = await reopened.SendAsync<HomeState>("kana.mark-known", new { script = katakana.KanaToConfirm!.Script });
        Assert.Equal("kanji", kanji.Script);
        Assert.Null(kanji.KanaToConfirm);
    }
}
