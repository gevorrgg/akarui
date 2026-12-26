using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class LessonBrowserTests
{
    [Fact]
    public async Task RevisitingASelectionReusesOnlyCurrentUnsearchedPages()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var now = EngineTestSetup.ScenarioStart;
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => now);
        using var connection = engine;
        var lessons = await engine.GetLessonsAsync("hiragana");
        var cards = await engine.GetCardsAsync("hiragana", 5, "all");
        Assert.NotSame(lessons, await engine.GetLessonsAsync("katakana"));
        Assert.NotSame(cards, await engine.GetCardsAsync("hiragana", 5, "unseen"));
        Assert.NotSame(await engine.GetLessonsAsync("hiragana", "kya"), await engine.GetLessonsAsync("hiragana", "kya"));
        Assert.Same(lessons, await engine.GetLessonsAsync("hiragana"));
        Assert.Same(cards, await engine.GetCardsAsync("hiragana", 5, "all"));

        var marking = engine.SendAsync("character.mark-known", new { symbol = "あ" });
        var followingRead = engine.GetCardsAsync("hiragana", 5, "all");
        await marking;
        var updated = await followingRead;
        Assert.NotSame(cards, updated);
        Assert.True(Assert.Single(updated.Tiles, tile => tile.Symbol == "あ").IsIntroduced);
        Assert.Equal(1, (await engine.GetLessonsAsync("hiragana")).Levels![0].LearnedCount);
        now += 60_000;
        Assert.NotSame(updated, await engine.GetCardsAsync("hiragana", 5, "all"));
    }

    [Fact]
    public async Task SwitchingKeepsTheOldListUntilTheLastRequestedScriptIsReady()
    {
        var kanji = new DeckLibrary(Levels: [new DeckLevel(5, "JLPT N5", [])]);
        var hiragana = new TaskCompletionSource<DeckLibrary>();
        var katakana = new TaskCompletionSource<DeckLibrary>();
        var browser = new LessonBrowser((script, _) => script switch
        {
            "hiragana" => hiragana.Task,
            "katakana" => katakana.Task,
            _ => Task.FromResult(kanji),
        });
        Assert.True(await browser.LoadAsync("kanji"));

        var first = browser.LoadAsync("hiragana");
        var last = browser.LoadAsync("katakana");
        Assert.True(browser.IsLoading);
        Assert.Same(kanji, browser.Library);

        katakana.SetResult(new DeckLibrary(IsKana: true));
        Assert.True(await last);
        hiragana.SetResult(new DeckLibrary(IsKana: true));
        Assert.False(await first);
        Assert.Equal("katakana", browser.ShownScript);
        Assert.False(browser.IsLoading);
        Assert.True(await browser.LoadAsync("kanji"));
        Assert.Same(kanji, browser.Library);
    }

    [Fact]
    public async Task SearchCannotReappearAfterSwitchingAwayAndBack()
    {
        var search = new TaskCompletionSource<DeckLibrary>();
        var browser = new LessonBrowser((script, query) => query.Length == 0
            ? Task.FromResult(new DeckLibrary(IsKana: script != "kanji"))
            : search.Task);
        await browser.LoadAsync("hiragana");
        var pending = browser.SearchAsync("ga", afterTyping: false);
        await browser.LoadAsync("kanji");
        await browser.LoadAsync("hiragana");
        search.SetResult(new DeckLibrary(Search: "ga", Results: []));

        Assert.Null(await pending);
        Assert.Empty(browser.Library.Search);
    }
}
