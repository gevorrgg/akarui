using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>Both desktop libraries consume this same presentation and local navigation state.</summary>
public sealed class LessonPathTests
{
    [Fact]
    public async Task PathIsTheDefaultOnlyForLessonsAndShowsTheSameCurrentLessonAsLearn()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, home) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var navigation = new LessonNavigation();
        Assert.Equal("path", navigation.Category);
        Assert.Equal(new[] { "My Path", "Kanji", "Hiragana", "Katakana", "Words" },
            LessonNavigation.Categories.Select(choice => choice.Label));
        Assert.DoesNotContain(BrowseState.ScriptChoices, choice => choice.ValueText == "path");

        var path = await engine.GetLessonsAsync(navigation.Category);
        Assert.Equal("Hiragana · 0/104", path.Progress!.Label);
        var sections = path.Levels!;
        Assert.Equal(new[] { 11, 12, 5, 4, 3, 2, 1, 0 }, sections.Select(section => section.Level));
        Assert.Equal("JLPT N5", sections[2].Name);
        Assert.Equal("0%", sections[2].HeaderProgress);
        Assert.Equal("Numbers & Counters", sections[2].Decks[0].TopicHeading);
        Assert.Equal(new[] { "lesson-5-1", "topic-words-counting", "lesson-5-2" },
            sections[2].Decks.Take(3).Select(lesson => lesson.Id));
        var current = Assert.Single(sections, section => section.IsCurrent);
        var rows = LessonListRow.ForLibrary(path, 0, new Dictionary<int, bool>());
        var lesson = rows[LessonListRow.CurrentIndex(rows)].Deck!;
        Assert.True(lesson.IsCurrent);
        Assert.Equal($"{current.Name} · {lesson.Name}", home.LessonName);
        Assert.Equal(lesson, Assert.Single(rows, row => row.Deck?.IsCurrent == true).Deck);
        Assert.StartsWith("Current lesson", DeckWording.RowDetail(lesson, false));
        Assert.DoesNotContain(rows, row => row.Deck?.Script == "kanji");
        var matches = await engine.GetLessonsAsync("path", "Count 1 to 5");
        Assert.Contains(matches.Results!, result => result.Name == "Count 1 to 5");
        var future = LessonListRow.ForLibrary(matches, 0, new Dictionary<int, bool> { [5] = false });
        Assert.Contains(future, row => row.Deck?.Name == "Count 1 to 5");
        Assert.DoesNotContain(future, row => row.IsTopic);
        Assert.Equal(0, database.CountReviews());
        Assert.Empty(database.LoadProgress().Characters);
        Assert.Same(home, await engine.GetHomeAsync());

        await engine.SendAsync("marks.set", new { id = "character:あ", field = "saved", value = true });
        Assert.Same(path, await engine.GetLessonsAsync("path"));
        await engine.SendAsync("kana.mark-known", new { script = "hiragana" });
        await engine.SendAsync("kana.mark-known", new { script = "katakana" });
        var advanced = await engine.GetLessonsAsync("path");
        var level = Assert.Single(advanced.Levels!, section => section.IsCurrent);
        Assert.Equal(5, level.Level);
        Assert.Equal(104, advanced.Levels![0].LearnedCount);
        Assert.Equal(104, advanced.Levels![1].LearnedCount);
        Assert.All(advanced.Levels![0].Decks.Where(deck => deck.IsKana), deck =>
        {
            Assert.True(deck.IsMarkedKnown);
            Assert.StartsWith("Marked as known", DeckWording.RowDetail(deck, false));
        });
        var alphabet = await engine.GetLessonsAsync("hiragana");
        Assert.Equal("104 / 104", alphabet.Progress!.Label);
        Assert.Equal(new[] { "71/71", "33/33" }, alphabet.Levels!.Select(group => group.HeaderProgress));
        var active = Assert.Single(level.Decks, lesson => lesson.IsCurrent);
        var positioned = navigation.Prepare(advanced, new DevicePreferences());
        Assert.Equal(active.Id, positioned.Rows[positioned.Index].Deck!.Id);
        Assert.Equal("Numbers & Counters", positioned.Rows[positioned.Index - 1].Title);
        Assert.Contains(active.Id, (await engine.GetLessonsAsync("kanji")).Levels![0].Decks.Select(deck => deck.Id));
    }

    [Fact]
    public async Task CurrentWordRowOpensOnlyTheReadableTurnWhileWordsRetainsTheWholeLesson()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        await engine.SendAsync("kana.mark-known", new { script = "hiragana" });
        await engine.SendAsync("kana.mark-known", new { script = "katakana" });
        foreach (var symbol in new[] { "学", "生" }) await engine.SendAsync("character.mark-known", new { symbol });

        var home = await engine.GetHomeAsync();
        var path = await engine.GetLessonsAsync("path");
        var current = Assert.Single(path.Levels!.SelectMany(level => level.Decks), lesson => lesson.IsCurrent);
        var turn = await engine.SendAsync<DeckDetail>("deck", new { id = current.DetailId });
        Assert.Equal("word:学生", home.NextWordId);
        Assert.Equal(home.NextWordId, Assert.Single(turn.WordIds!));
        Assert.Equal("学生", Assert.Single(PeekText.WordLines(turn)).Spelling);

        var words = await engine.GetLessonsAsync("words");
        var full = Assert.Single(words.Levels!.SelectMany(level => level.Decks), lesson => lesson.Id == current.Id);
        var library = await engine.SendAsync<DeckDetail>("deck", new { id = full.DetailId });
        Assert.Contains("word:学校", library.WordIds!);
        Assert.Contains("word:学生", library.WordIds!);
        Assert.Empty(database.LoadProgress().Words);

        var session = new StudySession(engine);
        var introduction = await session.StartAsync(focus: new SessionFocus(WordDeckId: turn.Id));
        Assert.True(introduction.IsWordIntroduction);
        Assert.Equal(home.NextWordId, introduction.Mark!.Id);
        Assert.Equal(0, database.CountReviews());
    }

    [Fact]
    public void LevelToggleAndScrollIncludeStaticTopicLabelsButOnlyLessonsOpen()
    {
        var numbers = new DeckSummary("digits", "Count", 5, 0, 0, 0, TopicHeading: "Numbers & Counters");
        var words = new DeckSummary("counters", "Counting things", 5, 0, 0, 0, Script: "words",
            PathTurnId: "course-一つ", IsCurrent: true);
        var nature = new DeckSummary("land", "Sun, Moon and Land", 4, 0, 0, 0, TopicHeading: "Nature");
        var page = new DeckLibrary(Script: "path", Levels:
        [
            new(5, "JLPT N5", [numbers, words, nature], IsCurrent: true),
            new(4, "JLPT N4", [numbers with { Id = "large-numbers" }]),
        ]);
        var navigation = new LessonNavigation();
        var preferences = new DevicePreferences();
        var viewport = navigation.Prepare(page, preferences);
        var rows = viewport.Rows;
        Assert.Equal("lesson:counters", rows[viewport.Index].Id);
        Assert.Equal("course-一つ", rows[viewport.Index].Deck!.DetailId);
        Assert.Equal("counters", (words with { PathTurnId = null }).DetailId);
        Assert.Equal(new[] { "Numbers & Counters", "Nature" }, rows.Where(row => row.IsTopic).Select(row => row.Title));
        Assert.Null(rows[1].Section);
        Assert.Null(rows[1].Deck);
        Assert.Throws<InvalidOperationException>(() => rows[1].Toggle(rows));
        var anchor = rows[4].Id;
        navigation.Remember(page, anchor, -6, null);
        var restored = navigation.Prepare(page, preferences);
        Assert.Equal(anchor, restored.Rows[restored.Index].Id);
        Assert.Equal(-6, restored.Top);
        var original = rows.Select(row => row.Id).ToArray();
        Assert.Equal((1, 5), rows[0].Toggle(rows));
        Assert.Equal(new[] { "section:5", "section:4" }, rows.Select(row => row.Id));
        Assert.Equal((1, 5), rows[0].Toggle(rows));
        Assert.Equal(original, rows.Select(row => row.Id));
        rows[^1].Toggle(rows);
        Assert.Equal(rows.Count, rows.Select(row => row.Id).Distinct().Count());
    }

    [Fact]
    public void ReversingAnAnimatedDisclosureNeverCreatesDuplicateRowsOrHundredsOfControls()
    {
        var lessons = Enumerable.Range(0, 1000).Select(index =>
            new DeckSummary($"lesson-{index}", "Count", 5, 0, 0, 0, TopicHeading: index == 0 ? "Numbers" : null)).ToList();
        var page = new DeckLibrary(Script: "path", Levels: [new(5, "JLPT N5", lessons), new(4, "JLPT N4", [])]);
        var rows = new LessonNavigation().Prepare(page, new DevicePreferences()).Rows;
        var heading = rows[0];
        var prefix = heading.VisiblePrefix(720);
        Assert.InRange(prefix.Count, 2, 24);
        Assert.True(prefix[0].IsTopic);
        heading.ChangeDisclosure();
        heading.ChangeDisclosure();
        Assert.Equal((1, 0), heading.ApplyDisclosure(rows));
        Assert.Equal(2, rows.Count);
        heading.ChangeDisclosure();
        Assert.Equal((1, 1001), heading.ApplyDisclosure(rows));
        Assert.Equal((1, 0), heading.ApplyDisclosure(rows));
        Assert.Equal(prefix.Select(row => row.Id), rows.Skip(1).Take(prefix.Count).Select(row => row.Id));
        Assert.Equal((1, 1001), heading.Toggle(rows));
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public async Task CourseCountSurvivesShelfAndSearchChangesWithoutCountingTheSameLessonTwice()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var fresh = Assert.IsType<OverallCourseProgress>((await engine.GetLessonsAsync("path")).Overall);
        Assert.Equal("0%", fresh.Label);
        await engine.SendAsync("kana.mark-known", new { script = "hiragana" });
        var kana = await engine.GetLessonsAsync("hiragana");
        var overall = Assert.IsType<OverallCourseProgress>(kana.Overall);
        Assert.Equal(fresh.Total, overall.Total);
        Assert.Equal(kana.Levels!.Sum(group => group.Decks.Count), overall.Completed);
        Assert.True(overall.Percent is > 0 and < 1);
        Assert.NotEqual("0%", overall.Label);
        Assert.Contains(overall.Detail, overall.Announcement);
        foreach (var shelf in LessonNavigation.Categories)
        {
            Assert.Equal(overall, (await engine.GetLessonsAsync(shelf.ValueText)).Overall);
            Assert.Equal(overall, (await engine.GetLessonsAsync(shelf.ValueText, "zzzzzzzzz")).Overall);
        }
        Assert.Empty(database.LoadProgress().Words);
        Assert.Equal(0, database.CountReviews());
    }

    [Fact]
    public void OpeningFollowsLearnThenRestoresAnchorsAndOnlyFollowsRealVisibleAdvances()
    {
        var navigation = new LessonNavigation();
        var preferences = new DevicePreferences { PathExpansion = new() { [11] = false } };
        var current = new DeckSummary("a", "A", 5, 0, 0, 0, IsCurrent: true);
        var next = new DeckSummary("numbers", "Counting", 5, 0, 0, 0);
        var page = new DeckLibrary(Script: "path", Levels:
        [
            new(11, "Hiragana", [current], IsCurrent: true),
            new(5, "JLPT N5", [next]),
        ]);
        var first = navigation.Prepare(page, preferences);
        Assert.Equal(current, first.Rows[first.Index].Deck);
        Assert.Equal(200, first.TargetTop(600));
        navigation.Remember(page, "lesson:a", -17, current.Id);
        var search = page with { Search = "count", Results = [next], Levels = null };
        navigation.Remember(search, "lesson:numbers", -5, null);
        Assert.Equal(-5, navigation.Prepare(search, preferences).TargetTop(600));
        var restored = navigation.Prepare(page, preferences);
        Assert.Equal("lesson:a", restored.Rows[restored.Index].Id);
        Assert.Equal(-17, restored.Top);
        var later = page with { Levels =
        [
            new(11, "Hiragana", [current with { IsCurrent = false }]),
            new(5, "JLPT N5", [next with { IsCurrent = true }], IsCurrent: true),
        ] };
        var following = navigation.Prepare(later, preferences);
        Assert.Equal(next.Id, following.Rows[following.Index].Deck!.Id);
        Assert.Null(following.Top);
        navigation.Remember(later, "section:11", 0, null);
        var browsing = navigation.Prepare(page, preferences);
        Assert.Equal("section:11", browsing.Rows[browsing.Index].Id);
        Assert.Equal(0, browsing.Top);
    }

    [Fact]
    public void EverySectionDisclosesIndependentlyWithoutReplacingTheListOrMixingTheTwoAlphabets()
    {
        using var scratch = new ScratchDirectory();
        var file = scratch.PathOf("device.json");
        var preferences = new DevicePreferences();
        var tabs = new LessonNavigation { Category = "hiragana", Search = "a" };
        var lesson = new DeckSummary("a", "A", 5, 5, 0, 0, State: "complete");
        var alphabet = new DeckLibrary(Script: "hiragana", IsKana: true,
            Levels: [new(6, "Basic", [lesson]), new(8, "Combined", [])]);
        var viewport = tabs.Prepare(alphabet, preferences);
        var basic = viewport.Rows[0];
        Assert.Equal(3, viewport.Rows.Count);
        Assert.StartsWith("Completed", DeckWording.RowDetail(lesson, false));
        basic.Toggle(viewport.Rows);
        Assert.Same(basic, viewport.Rows[0]);
        Assert.Equal(2, viewport.Rows.Count);
        tabs.SaveExpansion(alphabet, basic, preferences).Save(file);
        var restored = DevicePreferences.Load(file);
        var reopened = new LessonNavigation();
        Assert.False(reopened.Prepare(alphabet, restored).Rows[0].IsExpanded);
        Assert.True(reopened.Prepare(alphabet with { Script = "katakana" }, restored).Rows[0].IsExpanded);
        tabs.Category = "words";
        Assert.Empty(tabs.Search);
        tabs.Search = "utsukushii";
        tabs.Category = "hiragana";
        Assert.Equal("a", tabs.Search);
        tabs.Category = "words";
        Assert.Equal("utsukushii", tabs.Search);
    }

    [Fact]
    public async Task ThemesAreOrdinarySectionsAndSearchIncludesTheirWords()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var library = await engine.GetLessonsAsync("words");
        var rows = LessonListRow.ForLibrary(library, 0, new Dictionary<int, bool>());
        Assert.Equal(library.Levels!.Count, rows.Count(row => row.Section is not null));
        Assert.DoesNotContain(rows, row => row.Title == "My Lessons");
        Assert.True(rows[0].IsExpanded);
        Assert.True(rows.Count(row => row.IsExpanded) < library.Levels!.Count);
        Assert.True(library.Levels!.Count >= 100);
        Assert.Contains("Words", library.Progress!.Label);
        var greetings = Assert.Single(rows, row => row.Title == "Basic greetings").Deck!;
        var lesson = await engine.SendAsync<DeckDetail>("deck", new { id = greetings.Id });
        var words = lesson.Words!;
        Assert.Contains(words, word => word.Text == greetings.RowPreview);
        var compact = DeckWording.RowDetail(greetings, false);
        Assert.DoesNotContain("こんにちは", compact);
        Assert.NotEmpty(greetings.Description);
        Assert.Contains(greetings.Description, compact);
        Assert.Contains("5 words", compact);
        var lines = PeekText.WordLines(lesson).ToArray();
        Assert.Equal(words.Count, lines.Length);
        foreach (var (word, line) in words.Zip(lines))
        {
            Assert.Equal(word.Text, line.Spelling);
            Assert.Contains(word.Meaning, line.Translation);
        }
        var longer = greetings with { Preview = "ありがとうございます" };
        Assert.Equal(longer.Preview, longer.RowPreview);
        Assert.True(longer.PreviewSize * longer.Preview.Length <= 70);
        var byName = await engine.GetLessonsAsync("words", "Greetings");
        Assert.Contains(byName.Results!, result => result.Name == "Basic greetings");
        var byRomaji = await engine.GetLessonsAsync("words", "utsukushii");
        var byJapanese = await engine.GetLessonsAsync("words", "美しい");
        var byMeaning = await engine.GetLessonsAsync("words", "beautiful");
        Assert.NotEmpty(byJapanese.Results!);
        var expected = byJapanese.Results!.First().Id;
        Assert.Contains(byRomaji.Results!, result => result.Id == expected);
        Assert.Contains(byMeaning.Results!, result => result.Id == expected);
    }
}
