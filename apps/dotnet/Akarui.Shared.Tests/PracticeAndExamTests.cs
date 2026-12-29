using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class PracticeAndExamTests
{
    [Fact]
    public async Task MarkingTheCurrentExerciseAndLastIntroductionKnownCompletesTheLessonWithoutGrading()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var session = new StudySession(engine);
        Assert.Equal("日", (await session.StartAsync(["日", "月"])).Card?.Symbol);
        var exercise = await session.ContinueAsync();
        Assert.True(exercise.IsQuestion && exercise.CanMarkKnown);
        Assert.Equal("月", (await session.MarkAsKnownAsync()).Card?.Symbol);
        var completed = await session.MarkAsKnownAsync();
        Assert.True(completed.IsSummary);
        Assert.False(completed.Summary!.IsEmpty);
        Assert.Empty(completed.Summary.AccuracyText);
        Assert.Equal(0, database.CountReviews());
    }

    [Theory]
    [InlineData(null, "1 of 3")]
    [InlineData(0, "1 of 3")]
    [InlineData(30, "12 s · 1 of 3")]
    public void WordSprintShowsTimeOnlyWhenThereIsALimit(int? seconds, string expected)
    {
        var question = new WordSprintQuestion(3, seconds, []);
        Assert.Equal(expected, question.ProgressText(1, 12));
    }

    [Fact]
    public void PairingReportsTheLeftTileAndTheFirstWrongLabel()
    {
        var board = new PairingSelections(isExam: false);
        Assert.False(board.TryPair("left-1", "left-2", "moon"));
        Assert.False(board.TryPair("left-1", "left-3", "water"));
        Assert.Equal(0, board.Count);
        Assert.True(board.TryPair("left-1", "left-1", "sun"));
        Assert.True(board.TryPair("left-2", "left-2", "moon"));
        var answer = AkaruiJson.ToElement(board.Answer());
        Assert.Equal("left-1", answer.GetProperty("mistakenIds")[0].GetString());
        Assert.Equal("moon", answer.GetProperty("mistakenAnswers").GetProperty("left-1").GetString());
        Assert.False(AkaruiJson.ToElement(Answers.Pairing([])).TryGetProperty("mistakenAnswers", out _));
    }

    [Fact]
    public void ExamLocksChosenTilesWithoutGivingAwayTheSolution()
    {
        var board = new PairingSelections(isExam: true);
        Assert.True(board.TryPair("a", "b", "moon"));
        Assert.True(board.IsUsed("left", "a"));
        Assert.True(board.IsUsed("right", "b"));
        Assert.False(board.IsUsed("right", "a"));
        Assert.False(board.IsUsed("left", "b"));
        Assert.False(board.TryPair("a", "a", "sun"));
        Assert.False(board.TryPair("b", "b", "moon"));
        Assert.True(board.TryPair("b", "a", "sun"));
        Assert.True(board.TryPair("c", "c", "water"));
        Assert.Equal(3, board.Count);
        var answer = AkaruiJson.ToElement(board.Answer());
        var wrong = answer.GetProperty("mistakenAnswers");
        Assert.Equal(2, answer.GetProperty("mistakenIds").GetArrayLength());
        Assert.Equal("moon", wrong.GetProperty("a").GetString());
        Assert.Equal("sun", wrong.GetProperty("b").GetString());
        Assert.False(wrong.TryGetProperty("c", out _));
    }

    [Fact]
    public void EveryPinMoveIsAnInsertionAndUnavailablePinsAreNotLost()
    {
        Practice[] defaults = [
            new("characters", "Characters", true), new("words", "Words", true),
            new("handwriting", "Handwriting", true), new("listening", "Listening", false),
        ];
        var replacement = new Practice("difficult-words", "Difficult Words", true);
        var unavailable = new Practice("saved-words", "Saved Words", false);
        var library = new PracticeLibrary(defaults, [.. defaults, replacement, unavailable], defaults);
        for (var source = 0; source < defaults.Length; source++)
        {
            for (var target = 0; target < defaults.Length; target++)
            {
                var draft = new PracticePins(library);
                var moved = defaults[source];
                draft.Move(moved.Id, target);
                Assert.Equal(moved, draft.Pinned[target]);
                Assert.Equal(defaults.Except([moved]), draft.Pinned.Except([moved]));
                Assert.Equal(new[] { moved, replacement }, draft.ChoicesFor(target));
                draft.Replace(target, unavailable);
                Assert.Equal(moved, draft.Pinned[target]);
                draft.Replace(target, replacement);
                Assert.Equal(replacement, draft.Pinned[target]);
                Assert.Equal(4, draft.Ids.Distinct().Count());
                if (source != 3) Assert.Contains(defaults[3], draft.Pinned);
                draft.RestoreDefaults();
                Assert.True(draft.IsDefault);
                Assert.Equal(defaults, draft.Pinned);
            }
        }
    }

    [Fact]
    public async Task PinsReorderWithoutDuplicatesAndSurviveRestart()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, home) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using (engine)
        {
            Assert.Same(home, await engine.GetHomeAsync());
            Assert.Contains("Hiragana", home.LessonName);
            Assert.Contains(home.NextSymbol, home.LessonPreview);
            Assert.Contains("min", home.SessionText);
            Assert.Equal("Start Learning", home.StartLabel);
            Assert.Equal(new[] { "characters", "words", "handwriting", "listening" }, home.QuickPractice!.Select(pin => pin.Id));

            var library = Assert.IsType<PracticeLibrary>(home.QuickPracticeLibrary);
            Assert.Equal(home.QuickPractice, library.Pinned);
            var draft = new PracticePins(library);
            Assert.True(draft.IsDefault);
            Assert.Contains(draft.Pinned[1], draft.ChoicesFor(1));
            Assert.DoesNotContain(draft.Pinned[2], draft.ChoicesFor(1));
            var difficult = draft.Available.First(choice => choice.Id == "difficult-characters");
            draft.Replace(3, difficult);
            draft.Replace(1, difficult);
            Assert.Equal("words", draft.Ids[1]);
            Assert.False(draft.IsDefault);
            draft.Move("difficult-characters", 0);
            Assert.Equal(new[] { "difficult-characters", "characters", "words", "handwriting" }, draft.Ids);
            await engine.SendAsync("quick.save", new { ids = draft.Ids });
            draft.RestoreDefaults();
            Assert.True(draft.IsDefault);
            Assert.Equal(library.Defaults, draft.Pinned);
            Assert.Equal("difficult-characters", (await engine.GetHomeAsync()).QuickPractice![0].Id);
            var empty = await new StudySession(engine).StartAsync(focus: new SessionFocus(QuickId: "words"));
            Assert.True(empty.Summary?.IsEmpty);

            // Words become possible as early as the first row, but never use an unseen sign.
            foreach (var symbol in new[] { "あ", "い", "う", "え", "お" })
            {
                await engine.SendAsync("character.mark-known", new { symbol });
            }

            var selected = new SelectedWords(["キャラ", "愛", "いいえ", "unknown"]);
            var eligible = await engine.SendAsync<SelectedWords>("reading.practice", selected);
            Assert.Equal("いいえ", Assert.Single(eligible.Words));
            var words = await new StudySession(engine).StartAsync(focus: new SessionFocus(QuickId: "words"));
            Assert.True(words.IsWordIntroduction);
            Assert.NotNull(words.Word);
            Assert.NotEmpty(words.Word.Text);
        }

        var (reopened, restored) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = reopened;
        Assert.Equal(new[] { "difficult-characters", "characters", "words", "handwriting" }, restored.QuickPractice!.Select(pin => pin.Id));
        var reset = await reopened.SendAsync<PracticeLibrary>("quick.save", new { reset = true });
        Assert.Equal(home.QuickPractice, reset.Pinned);
    }

    [Fact]
    public async Task QuickPracticeNeverReplacesTheCourseProfileOnContinue()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, fresh) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using (engine)
        {
            Assert.Equal("smart", fresh.Profile.Id);
            await engine.SendAsync("profile.activate", new { id = "writer" });
            await engine.SendAsync("character.mark-known", new { symbol = "あ" });
            var practice = new StudySession(engine);
            await practice.StartAsync(focus: new SessionFocus(QuickId: "characters"));
            await practice.CloseAsync();
            Assert.Equal("writer", (await engine.GetHomeAsync()).Profile.Id);
        }

        var (restored, continuing) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = restored;
        Assert.Equal("Continue Learning", continuing.StartLabel);
        Assert.Equal("writer", continuing.Profile.Id);
        var course = new StudySession(restored);
        await course.StartAsync();
        await course.CloseAsync();
        Assert.Equal("writer", (await restored.GetHomeAsync()).Profile.Id);
    }

    [Fact]
    public async Task CardsInvalidateAnExamWhileTypingAndRespectTheActualSearchScope()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var browser = new CardBrowser(engine);
        var kana = new ExamCategory("hiragana", 5, "all", "");
        Assert.NotNull(await browser.LoadAsync(kana));
        Assert.True(browser.CanStartExam);

        var typing = browser.LoadAsync(kana with { Search = "あ" }, afterTyping: true);
        Assert.False(browser.CanStartExam);
        var empty = await browser.LoadAsync(kana with { Filter = "strong" });
        Assert.Empty(empty!.Tiles);
        Assert.False(browser.CanStartExam);
        Assert.Null(await typing);

        // Search can show characters from other scripts even though the exam must not include them.
        var outside = await browser.LoadAsync(kana with { Search = "山" });
        Assert.Contains(outside!.Tiles, tile => tile.Symbol == "山");
        Assert.False(browser.CanStartExam);

        var inside = await browser.LoadAsync(new ExamCategory("kanji", 5, "all", "山"));
        Assert.True(browser.CanStartExam);
        var options = await browser.GetOptionsAsync(ExamCategory.From(inside!));
        Assert.True(options.Count > 0);

        var leaving = browser.LoadAsync(kana, afterTyping: true);
        browser.Invalidate();
        Assert.Null(await leaving);
        Assert.False(browser.CanStartExam);
    }

    [Fact]
    public async Task ExamMatchKeepsTheChosenLabelsAndDoesNotWriteStudyReviews()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var session = new StudySession(engine);
        var request = new ExamRequest("hiragana", 5, "all", "", "matching", 1);
        var step = await session.StartAsync(focus: new SessionFocus(Exam: request));
        Assert.True(step.IsExam);
        Assert.Null(step.Mark);
        var board = new PairingSelections(step.IsExam);
        var pairs = Assert.IsType<PairingQuestion>(step.Question).Pairs;
        Assert.True(board.TryPair(pairs[0].Id, pairs[1].Id, pairs[1].Right));
        Assert.True(board.TryPair(pairs[1].Id, pairs[0].Id, pairs[0].Right));

        foreach (var pair in pairs.Skip(2))
        {
            Assert.True(board.TryPair(pair.Id, pair.Id, pair.Right));
        }

        var feedback = await session.AnswerAsync(board.Answer());
        Assert.False(feedback.IsPassed);
        Assert.Null(feedback.Mark);
        var targets = Assert.IsAssignableFrom<IReadOnlyList<MarkedTarget>>(feedback.MarkedTargets);
        Assert.Equal(pairs.Select(pair => pair.Symbol).Order(), targets.Select(target => target.Text).Order());
        await new MarkEditor(engine, targets[0].Mark).ToggleSavedAsync();
        var saved = await engine.SendAsync<CardCollection>("collections", new { kind = "character", filter = "saved" });
        Assert.Equal(targets[0].Text, Assert.Single(saved.Entries).Text);
        var result = (await session.ContinueAsync()).Summary!.Exam!;
        Assert.Equal(0, result.RightCount);
        Assert.Equal(2, result.Mistakes.Count);
        Assert.Contains(new ExamMistake(pairs[0].Symbol, pairs[1].Right, pairs[0].Right), result.Mistakes);
        Assert.Contains(new ExamMistake(pairs[1].Symbol, pairs[0].Right, pairs[1].Right), result.Mistakes);
        Assert.Equal(0, database.CountReviews());
    }

    [Fact]
    public async Task ExamUsesTheSelectedCategoryAndPersistsOnlyItsOwnResults()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var now = EngineTestSetup.ScenarioStart;
        var (engine, before) = await EngineTestSetup.StartAsync(database, () => now);
        var category = new ExamCategory("katakana", 5, "unseen", "");
        using (engine)
        {
            var browse = await engine.GetCardsAsync(category.Script, category.Level, category.Filter);
            Assert.Empty(browse.LastExamText);
            var options = await engine.SendAsync<ExamOptions>("exam.options", category);
            Assert.Contains("Katakana", options.Category);
            Assert.Equal(browse.Tiles.Count, options.Count);
            Assert.Null(options.Prepare(category, "missing", 10));
            Assert.Null(options.Prepare(category, "mixed", -1));
            Assert.NotNull(options.Prepare(category, "mixed", 0));
            Assert.NotNull(options.Prepare(category, "mixed", 10000));
            Assert.Null(options.Prepare(category, "mixed", 10001));
            var request = options.Prepare(category, "recognition", 3);
            Assert.NotNull(request);
            var session = new StudySession(engine);
            var step = await session.StartAsync(focus: new SessionFocus(Exam: request));

            for (var index = 0; index < 3; index++)
            {
                Assert.True(step.IsQuestion);
                Assert.True(step.IsExam);
                Assert.False(step.CanMarkKnown);
                Assert.False(step.IsRetry);
                now += 2000;
                Assert.Null(step.Mark);
                var checkedAnswer = await session.GiveUpAsync();
                Assert.NotNull(checkedAnswer.Mark);
                step = await session.ContinueAsync();
            }

            Assert.True(step.IsSummary);
            var summary = step.Summary!;
            Assert.NotEmpty(summary.DurationText);
            var exam = summary.Exam!;
            Assert.Equal(3, exam.QuestionCount);
            Assert.Equal(0, exam.RightCount);
            Assert.Equal(3, exam.Mistakes.Count);
            Assert.NotEmpty(exam.Skills);
            Assert.All(exam.Mistakes, mistake => Assert.Contains(browse.Tiles, tile => tile.Symbol == mistake.Symbol));
            Assert.Equal(0, database.CountReviews());
            var updated = await engine.GetCardsAsync(category.Script, category.Level, category.Filter);
            Assert.Contains(exam.ScoreText, updated.LastExamText);
            Assert.Equal(browse.Tiles, updated.Tiles);
            Assert.Empty((await engine.GetCardsAsync("hiragana", 5, "all")).LastExamText);
            var retake = await session.StartAsync(focus: new SessionFocus(Retake: true));
            Assert.True(retake.IsQuestion);
            Assert.Equal(3, retake.Progress!.TotalCount);
            await session.CloseAsync();
        }

        var (reopened, after) = await EngineTestSetup.StartAsync(database, () => now);
        using var connection = reopened;
        Assert.Equal(before.Script, after.Script);
        Assert.Equal(before.Today, after.Today);
        Assert.Equal(before.NextSymbol, after.NextSymbol);
        var history = (await reopened.SendAsync<StatisticsState>("statistics")).ExamHistory!;
        Assert.Equal(3, Assert.Single(history).QuestionCount);
        var remembered = await reopened.SendAsync<ExamOptions>("exam.options", category);
        Assert.Equal(3, remembered.QuestionCount);
        Assert.Equal("recognition", remembered.Mode);
    }
}
