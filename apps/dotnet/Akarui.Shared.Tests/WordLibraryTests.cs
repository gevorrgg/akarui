using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>Exercise the real desktop protocol, its cache and a temporary SQLite database.</summary>
public sealed class WordLibraryTests
{
    [Fact]
    public void SidebarAndShortcutsUseTheSameRouteKeysWithoutAddingAWordTab()
    {
        Assert.Equal(new[] { "learn", "decks", "cards", "exercises", "reading", "progress", "settings" },
            DesktopPages.Ordered.Select(page => page.Name));
        Assert.Equal(new[] { "Learn", "Lessons", "Cards", "Exercises", "Reading", "Progress", "Settings" },
            DesktopPages.Ordered.Select(page => page.Title));
    }

    [Theory]
    [InlineData("topic-words-adjectives", "美しい", "うつくしい")]
    [InlineData("topic-words-polite", "ありがとう", "")]
    public async Task CardsAndLessonsProvideTheSameWordForAHeldPreviewWithoutStudyingIt(
        string id, string text, string separateReading)
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, home) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var library = await new CardBrowser(engine).LoadAsync(new ExamCategory("words", 5, "all", text));
        var entry = Assert.Single(library!.Entries!, row => row.Text == text);
        var lesson = await engine.SendAsync<DeckDetail>("deck", new { id });
        var example = Assert.Single(lesson.Words!, word => word.Text == text);
        var lessonEntry = WordLessonDraft.FromPresentation(example);
        Assert.Equal(entry.Mark, lessonEntry.Mark);
        Assert.Equal("word:" + text, entry.Mark.Id);
        Assert.Equal(separateReading, entry.SeparateReading);
        Assert.Equal(separateReading, lessonEntry.SeparateReading);
        Assert.NotEmpty(entry.Meaning);
        Assert.StartsWith(entry.Meaning, lessonEntry.Meaning);
        Assert.Same(home, await engine.GetHomeAsync());
        Assert.Empty(database.LoadProgress().Words);
        Assert.Equal(0, database.CountReviews());
    }

    [Fact]
    public async Task WordsArePagedAndSavedIsAnIndependentFilterEvenWhileTyping()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var browser = new CardBrowser(engine);
        Assert.Equal(new[] { "kanji", "hiragana", "katakana", "words" },
            BrowseState.ScriptChoices.Select(choice => choice.ValueText));

        var words = new ExamCategory("words", 5, "all", "");
        var first = Assert.IsType<BrowseState>(await browser.LoadAsync(words));
        Assert.True(first.IsWords);
        Assert.Empty(first.Tiles);
        Assert.Equal(CardBrowser.PageSize, first.Entries!.Count);
        Assert.True(first.ResultCount > first.Entries.Count);
        Assert.Equal(new[] { "All", "Learning", "Strong", "Not started" }, first.Filters.Select(choice => choice.Label));
        var next = Assert.IsType<BrowseState>(await browser.LoadAsync(words, offset: CardBrowser.PageSize));
        Assert.Equal(CardBrowser.PageSize, browser.Offset);
        Assert.DoesNotContain(next.Entries!, entry => first.Entries.Contains(entry));

        var saved = words with { SavedOnly = true };
        var empty = Assert.IsType<BrowseState>(await browser.LoadAsync(saved));
        Assert.Empty(empty.Entries!);
        Assert.NotEmpty(empty.EmptyText);
        Assert.False(browser.CanStartExam);
        Assert.Same(first, await browser.LoadAsync(words));

        var stale = browser.LoadAsync(words with { Search = "美" }, afterTyping: true);
        var selection = saved with { Filter = "unseen", Search = "utsukushii" };
        Assert.Empty((await browser.LoadAsync(selection))!.Entries!);
        Assert.Null(await stale);
        var match = await browser.LoadAsync(selection with { SavedOnly = false });
        var word = Assert.Single(match!.Entries!, entry => entry.Text == "美しい");
        Assert.Equal("うつくしい", word.SeparateReading);
        var editor = new MarkEditor(engine, word.Mark);
        await editor.ToggleSavedAsync();
        var narrowed = Assert.IsType<BrowseState>(await browser.LoadAsync(selection));
        Assert.Equal(selection, ExamCategory.From(narrowed));
        Assert.Equal("美しい", Assert.Single(narrowed.Entries!).Text);
        Assert.True(browser.CanStartExam);
        var detail = await engine.SendAsync<WordPresentation>("word.detail", new { id = word.Mark.Id });
        Assert.True(detail.Mark!.Saved);
        Assert.Contains(detail.Kanji!, part => part.Symbol == "美");
        Assert.NotEmpty(detail.Skills!);
        Assert.Empty((await engine.GetCardsAsync("kanji", 5, "all", savedOnly: true)).Tiles);
        await editor.ToggleSavedAsync();
        Assert.Equal(0, (await browser.LoadAsync(selection))!.ResultCount);
        Assert.Empty(database.LoadProgress().Words);
        Assert.Equal(0, database.CountReviews());
    }

    [Fact]
    public async Task TheFirstVocabularyTurnMatchesLearnAndDoesNotTeachTheSpellingOfAnUnknownKanji()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, fresh) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        Assert.Null(fresh.NextWordId);
        foreach (var sign in "あいうえお")
        {
            await engine.SendAsync("character.mark-known", new { symbol = sign.ToString() });
        }

        var home = await engine.GetHomeAsync();
        Assert.Equal("hiragana", home.Script);
        Assert.Equal("いいえ", home.NextSymbol);
        Assert.Equal("word:いいえ", home.NextWordId);
        var course = (await engine.GetLessonsAsync("path")).Levels!.First();
        var current = Assert.Single(course.Decks, lesson => lesson.IsCurrent);
        Assert.True(current.IsWords);
        Assert.Contains(home.NextSymbol, current.Preview);
        Assert.Equal(home.NextSymbol, current.RowPreview);
        Assert.Equal($"Words · {current.Name}", home.LessonName);
        Assert.Equal(5, course.LearnedCount);
        Assert.Equal(104, course.TotalCount);
        var preview = await engine.SendAsync<DeckDetail>("deck", new { id = current.Id });
        Assert.Contains(home.NextWordId, preview.WordIds!);
        Assert.Empty(database.LoadProgress().Words);
        var session = new StudySession(engine);
        var introduction = await session.StartAsync();
        Assert.True(introduction.IsWordIntroduction);
        Assert.Equal(home.NextWordId, introduction.Mark!.Id);
        var question = await session.ContinueAsync();
        Assert.True(question.IsQuestion);
        Assert.Equal(introduction.Mark, question.Mark);
        await session.GiveUpAsync();
        var repeated = await session.ContinueAsync();
        Assert.True(repeated.IsWordIntroduction);
        Assert.Equal(home.NextWordId, repeated.Mark!.Id);
        Assert.Equal(0, database.CountReviews());
        Assert.DoesNotContain(database.LoadProgress().Characters, sign => sign.GetProperty("symbol").GetString() == "愛");
    }

    [Fact]
    public async Task LessonDraftSavesOrderedReferencesAndResumesAfterRestartWithoutChangingTheStudyRoute()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, before) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        string lessonId;
        using (engine)
        {
            var library = await engine.GetLessonsAsync("words");
            Assert.Equal("words", library.Script);
            var greetings = Assert.Single(library.Levels!, level => level.Name == "Greetings");
            Assert.Contains(greetings.Decks, lesson => lesson.Name == "Basic greetings");
            Assert.DoesNotContain(library.Levels!, level => level.Name is "Your Course" or "My Course" or "Topics");
            Assert.DoesNotContain(library.Levels!.SelectMany(level => level.Decks), lesson => lesson.Id.StartsWith("course-"));

            var draft = new WordLessonDraft(engine);
            Assert.True(await draft.FindAsync("美しい"));
            Assert.False(draft.HasChanges("", ""));
            var first = Assert.Single(draft.Results!.Entries!, entry => entry.Text == "美しい");
            draft.Add(first);
            draft.Add(first);
            Assert.Single(draft.Selected);
            Assert.True(await draft.FindAsync("ありがとう"));
            var second = Assert.Single(draft.Results!.Entries!, entry => entry.Text == "ありがとう");
            Assert.Empty(second.SeparateReading);
            Assert.Equal(second.Meaning, second.Caption);
            draft.Add(second);
            draft.Move(second, -1);
            var lesson = await draft.SaveAsync("My words", "Keep the dictionary links");
            Assert.True(lesson.IsWords);
            Assert.Empty(lesson.Kanji);
            Assert.Equal(new[] { second.Mark.Id, first.Mark.Id }, lesson.WordIds);
            lessonId = lesson.Id;
            var edit = new WordLessonDraft(engine, lesson);
            Assert.False(edit.HasChanges(lesson.Name, lesson.Description));
            edit.Remove(edit.Selected[1]);
            Assert.True(edit.HasChanges(lesson.Name, lesson.Description));
            var edited = await edit.SaveAsync("Edited", lesson.Description);
            Assert.Equal(second.Mark.Id, Assert.Single(edited.WordIds!));
            await engine.SendAsync("deck.add-word", new { id = lessonId, wordId = first.Mark.Id });
            await engine.SendAsync("deck.add-word", new { id = lessonId, wordId = first.Mark.Id });
            Assert.Empty(database.LoadProgress().Words);
        }

        var (reopened, after) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = reopened;
        Assert.Equal(before.Script, after.Script);
        var restored = Assert.Single((await reopened.GetLessonsAsync("words")).Custom!);
        Assert.Equal("Edited", restored.Name);
        Assert.Equal(2, restored.Count);
        var detail = await reopened.SendAsync<DeckDetail>("deck", new { id = lessonId });
        Assert.Equal(new[] { "ありがとう", "美しい" }, detail.Words!.Select(word => word.Text));
        var session = new StudySession(reopened);
        var step = await session.StartAsync(focus: new SessionFocus(WordDeckId: lessonId));
        Assert.True(step.IsWordIntroduction);
        Assert.Contains(step.Word!.Text, detail.Words!.Select(word => word.Text));
        var question = await session.ContinueAsync();
        Assert.Equal(step.Mark, question.Mark);
        Assert.True(question.IsQuestion);
        Assert.Equal(0, database.CountReviews());
        await session.CloseAsync();
        await reopened.SendAsync("deck.delete", new { id = lessonId });
        Assert.Empty((await reopened.GetLessonsAsync("words")).Custom!);
        Assert.Equal(before.Script, (await reopened.GetHomeAsync()).Script);
    }

    [Fact]
    public async Task WordWritingExamHidesHintsAndStopsDrawingWhenTheQuestionCloses()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        await engine.SendAsync("marks.set", new { id = "word:学校", field = "saved", value = true });
        var request = new ExamRequest("words", 5, "all", "", "writing", 1, SavedOnly: true);
        var session = new StudySession(engine);
        var step = await session.StartAsync(focus: new SessionFocus(Exam: request));
        Assert.True(step.IsExam);
        Assert.IsType<WordDrawingQuestion>(step.Question);
        var sequence = new WordDrawingSequence(step);
        Assert.False(sequence.OffersReading);
        Assert.True(new WordDrawingSequence(step with { IsExam = false }).OffersReading);
        var first = Assert.IsType<DrawingState>(await sequence.StartPadAsync(engine));
        Assert.Equal("学", first.Symbol);
        Assert.False(first.AllowsHints);
        Assert.False(first.ShowsDirection);
        Assert.False(first.IsTraced);
        Assert.True(first.IsFreehand);
        Assert.Null((await engine.SendAsync<HintResult>("drawing.hint")).HintStrokeIndex);
        Assert.Null(await sequence.StartPadAsync(engine));
        var written = await engine.SendAsync<FreehandResult>("drawing.check", new { strokes = first.Strokes.Points });
        Assert.True(sequence.TryFinishPart(0, written.Drawing));
        Assert.False(sequence.MayRevealPart(0));
        Assert.False(sequence.TryFinishPart(0, written.Drawing));
        Assert.False(sequence.IsComplete);
        sequence.Stop();
        await session.GiveUpAsync();
        await session.ContinueAsync();
        Assert.False(sequence.TryFinishPart(1, written.Drawing));
        Assert.Null(await sequence.StartPadAsync(engine));
        Assert.Empty(database.LoadProgress().Words);
        Assert.Equal(0, database.CountReviews());
    }

    [Fact]
    public async Task SavedExamUsesTheWholeSelectionAndDoesNotTeachAnUnseenWord()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var browser = new CardBrowser(engine);
        var selection = new ExamCategory("words", 5, "unseen", "美", SavedOnly: true);
        const string wordId = "word:美しい";
        await engine.SendAsync("marks.set", new { id = wordId, field = "saved", value = true });
        var page = Assert.IsType<BrowseState>(await browser.LoadAsync(selection));
        var category = ExamCategory.From(page);
        Assert.Equal(selection, category);
        var options = await browser.GetOptionsAsync(category);
        Assert.Equal(1, options.Count);
        var request = options.Prepare(category, "mixed", 0);
        Assert.True(request!.SavedOnly);
        var session = new StudySession(engine);
        var first = await session.StartAsync(focus: new SessionFocus(Exam: request));
        Assert.True(first.IsExam);
        Assert.True(first.IsQuestion);
        Assert.Null(first.Mark);
        await session.GiveUpAsync();
        var result = (await session.ContinueAsync()).Summary!.Exam!;
        Assert.Equal(wordId, Assert.Single(result.Mistakes).WordId);
        Assert.Contains(result.ScoreText, (await browser.LoadAsync(selection))!.LastExamText);
        Assert.Equal(0, database.CountReviews());
        Assert.Empty(database.LoadProgress().Words);
        var practice = await session.StartAsync(focus: new SessionFocus(ExamMistakes: true));
        Assert.False(practice.IsExam);
        Assert.Equal(wordId, practice.Mark!.Id);
    }
}
