using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class DeckTests
{
    [Theory]
    [InlineData("hiragana", "Hiragana", "きゃ", "あ", "katakana")]
    [InlineData("katakana", "Katakana", "キャ", "ア", "hiragana")]
    public async Task CustomKanaLessonsKeepTheirScriptAndWholeSounds(string script, string label, string combined, string vowel, string otherScript)
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var library = await engine.GetLessonsAsync(script);
        Assert.Equal(script, library.Script);
        Assert.Equal(label, library.Editor!.Label);
        Assert.Equal($"Type or paste {script}", library.Editor.Placeholder);
        Assert.Contains(combined, library.Editor.Hint);

        var lesson = await engine.SendAsync<DeckDetail>("deck.create", new
        {
            script, name = "Sounds row", description = "My practice", symbols = "きゃ キャ 学 あ ア きゃ キャ",
        });
        Assert.True(lesson.IsCustom && lesson.IsKana);
        Assert.Equal(library.Editor, lesson.Editor);
        Assert.Equal(new[] { combined, vowel }, lesson.LessonSymbols);
        Assert.Equal($"{combined} {vowel}", lesson.EditorText());
        Assert.DoesNotContain("kanji", DeckWording.DeleteExplanation(lesson));
        var custom = Assert.Single((await engine.GetLessonsAsync(script)).Custom!);
        Assert.Equal("Sounds row", custom.Name);
        Assert.Equal(script, custom.Script);
        Assert.Equal(2, custom.Count);
        Assert.Empty((await engine.GetLessonsAsync(otherScript)).Custom!);
        Assert.Empty((await engine.GetLessonsAsync("kanji")).Custom!);
        var results = await engine.GetLessonsAsync(script, "Sounds");
        Assert.Equal(lesson.Id, Assert.Single(results.Results!).Id);

        var edited = await engine.SendAsync<DeckDetail>("deck.save", new
        {
            id = lesson.Id, script, name = "Combined", symbols = lesson.EditorText(excluding: vowel),
        });
        Assert.Equal(combined, Assert.Single(edited.LessonSymbols));
        Assert.Equal("Combined", Assert.Single((await engine.GetLessonsAsync(script)).Custom!).Name);
        var session = new StudySession(engine);
        Assert.Equal(combined, (await session.StartAsync(edited.LessonSymbols)).Card?.Symbol);
        await session.CloseAsync();
        var empty = await engine.SendAsync<DeckDetail>("deck.save", new { id = lesson.Id, script, symbols = "" });
        Assert.Contains(script, DeckWording.EmptyLesson(empty));
        await engine.SendAsync("deck.delete", new { id = lesson.Id });
        Assert.Empty((await engine.GetLessonsAsync(script)).Custom!);
    }

    [Fact]
    public async Task CardsAndLessonsCanBrowseKanaWithoutChangingTheStudyScript()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var __ = engine;
        await engine.SendAsync("settings.change", new { group = "study", key = "script", value = "kanji" });
        await engine.SendAsync("character.mark-known", new { symbol = "あ" });

        var cards = await engine.SendAsync<BrowseState>("browse", new { script = "hiragana", filter = "unseen" });
        var rows = cards.KanaRows!;
        Assert.Equal("Basic", rows[0].GroupName);
        Assert.Equal("A", rows[0].Name);
        Assert.Equal(new[] { "い", "う", "え", "お" }, rows[0].Symbols);
        Assert.Equal(new[] { "や", "ゆ", "よ" }, rows[7].Symbols);
        Assert.Equal(new[] { "わ", "を", "ん" }, rows[9].Symbols);
        Assert.Equal("Kya", rows[15].Name);
        Assert.Equal(new[] { "きゃ", "きゅ", "きょ" }, rows[15].Symbols);
        Assert.Equal(cards.Tiles.Select(tile => tile.Symbol).Order(), rows.SelectMany(row => row.Symbols).Order());

        var library = await engine.SendAsync<DeckLibrary>("decks", new { script = cards.Script });
        var basic = Assert.Single(library.Levels!, group => group.Name == "Basic");
        var family = Assert.Single(basic.Decks, deck => deck.Name == "Ha + Ba + Pa");
        var detail = await engine.SendAsync<DeckDetail>("deck", new { id = family.Id });
        Assert.Equal(15, detail.Count);
        Assert.Equal(new[] { 5, 5, 5 }, detail.KanaRowLengths);
        Assert.Equal(new[] { "はひふへほ", "ばびぶべぼ", "ぱぴぷぺぽ" },
            detail.TileRows().Select(row => string.Concat(row.Select(tile => tile.Symbol))));
        var found = await engine.SendAsync<DeckLibrary>("decks", new { script = "katakana", search = "キュ" });
        Assert.Equal("キャ", Assert.Single(found.Results!).RowPreview);

        var search = await engine.SendAsync<BrowseState>("browse", new { script = "hiragana", search = "日" });
        Assert.Null(search.KanaRows);
        Assert.Contains(search.Tiles, tile => tile.Symbol == "日");
        Assert.Equal("kanji", (await engine.SendAsync<HomeState>("home")).Script);
    }

    [Fact]
    public async Task KanaLessonsOpenTheNextGroupAndStartWithWholeSounds()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var __ = engine;
        await engine.SendAsync("settings.change", new { group = "study", key = "script", value = "hiragana" });
        await engine.SendAsync("settings.change", new { group = "study", key = "kanaGroups", value = new[] { "combined" } });

        var library = await engine.SendAsync<DeckLibrary>("decks");
        Assert.True(library.IsKana);
        Assert.Equal(8, library.InitialLevel(savedKanjiLevel: 4));
        var groups = library.Levels!;
        Assert.Equal(new[] { 6, 8 }, groups.Select(group => group.Level));
        Assert.Equal(71, groups[0].TotalCount);
        Assert.Equal(33, groups[1].TotalCount);
        Assert.Empty(library.Custom!);

        var results = await engine.SendAsync<DeckLibrary>("decks", new { search = "きゅ" });
        var row = Assert.Single(results.Results!);
        Assert.True(row.IsKana);
        Assert.True(row.IsNext);
        Assert.Equal("きゃ", row.RowPreview);
        Assert.Contains("6 kana", DeckWording.RowDetail(row, showsLevel: true));

        var detail = await engine.SendAsync<DeckDetail>("deck", new { id = row.Id });
        Assert.True(detail.IsKana);
        Assert.Equal(new[] { "きゃ", "きゅ", "きょ", "ぎゃ", "ぎゅ", "ぎょ" }, detail.LessonSymbols);
        Assert.Equal(new[] { 3, 3 }, detail.KanaRowLengths);
        Assert.Equal(new[] { "きゃ", "ぎゃ" }, detail.TileRows().Select(tiles => tiles.First().Symbol));
        Assert.Equal("kya", detail.Kanji[0].Meaning);
        Assert.StartsWith("6 kana", DeckWording.Progress(detail));
        Assert.StartsWith("6 kana", PeekText.DeckSummary(detail));

        var session = new StudySession(engine);
        var first = await session.StartAsync(detail.LessonSymbols);
        Assert.Equal("きゃ", first.Card!.Symbol);
        Assert.Equal("kya", first.Card.Kana!.Romaji);
        Assert.False(first.Card.ShowsSeparateMeaning);
        Assert.NotEmpty(first.Card.MainSound);
        var second = await session.MarkAsKnownAsync();
        Assert.Equal("きゅ", second.Card!.Symbol);
        await session.CloseAsync();

        var updated = await engine.SendAsync<DeckLibrary>("decks");
        Assert.Equal(1, updated.Levels![1].LearnedCount);
        await engine.SendAsync("settings.change", new { group = "study", key = "script", value = "kanji" });
        var kanji = await engine.SendAsync<DeckLibrary>("decks");
        Assert.False(kanji.IsKana);
        Assert.Equal(4, kanji.InitialLevel(savedKanjiLevel: 4));
        Assert.Contains("kanji", DeckWording.RowDetail(kanji.Levels![0].Decks[0], showsLevel: false));
    }

    [Fact]
    public void ACompletedKanaLibraryOpensAtTheFirstGroup()
    {
        var library = new DeckLibrary(Levels: [new DeckLevel(6, "Basic", []), new DeckLevel(8, "Combined", [])], IsKana: true);

        Assert.Equal(6, library.InitialLevel(savedKanjiLevel: 3));
    }
}
