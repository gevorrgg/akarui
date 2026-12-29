using System.Text.Json;
using Akarui.Shared.Protocol;

namespace Akarui.Shared.Reading;

/// <summary>Measured familiarity and the subset currently eligible for practice are distinct.</summary>
public sealed record TextPractice(int StrongKanji, int KanjiCount, int KnownWords, int WordCount, IReadOnlyList<string> EligibleWords);

/// <summary>
/// What the Reading page and the reader share: the library, the history, and what the learner knows
/// (from the engine, so "known" means the same as in Cards). Opened the first time Reading is shown.
/// </summary>
public sealed class ReadingState(string historyPath) : IDisposable
{
    private readonly SemaphoreSlim opening = new(1, 1);
    private ReadingHistory? history;

    public QuickReadingSession Suggestions { get; } = new();
    public ReadingLibrary? Library { get; private set; }
    public ReaderProfile Profile { get; private set; } = ReaderProfile.Empty;
    public ReadingHistory.Snapshot HistorySnapshot { get; private set; } = new([]);
    public IReadOnlyList<ReadingCategory> Categories { get; private set; } = [];
    public int TextCount { get; private set; }
    public string? Problem { get; private set; }

    /// <summary>A text to open as soon as Reading is shown: from the command line (--read).</summary>
    public string? PendingText { get; set; }

    /// <summary>Raised after the history changed, so lists showing it reload.</summary>
    public event Action? HistoryChanged;

    public async Task OpenAsync()
    {
        await opening.WaitAsync();

        try
        {
            if (Library is not null || Problem is not null)
            {
                return;
            }

            var packPath = ReadingLibrary.FindBundledPack();

            if (packPath is null)
            {
                Problem = "The reading library is missing from this installation of AKARUI.";

                return;
            }

            var opened = await ReadingLibrary.OpenAsync(packPath);
            history = await Task.Run(() => ReadingHistory.Open(historyPath));
            Categories = await opened.CategoriesAsync();
            TextCount = await opened.TextCountAsync();
            Library = opened;
            await ReloadHistoryAsync();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            Problem = $"The reading library cannot be opened: {error.Message}";
        }
        finally
        {
            opening.Release();
        }
    }

    private sealed record ProfileResult(IReadOnlyList<ProfileCharacter> Characters, double StrongStrength, IReadOnlyList<string>? KnownWords);

    private sealed record ProfileCharacter(string Symbol, double Strength);

    /// <summary>The learner's characters and their strength, as the engine has them now.</summary>
    public async Task ReloadProfileAsync(EngineConnection engine)
    {
        try
        {
            var result = await engine.SendAsync<ProfileResult>("reading.profile");
            var strengths = new Dictionary<string, double>();

            foreach (var character in result.Characters)
            {
                strengths[character.Symbol] = Math.Max(strengths.GetValueOrDefault(character.Symbol), character.Strength);
            }

            Profile = new ReaderProfile(strengths, result.StrongStrength, result.KnownWords);
        }
        catch (Exception error) when (error is EngineException or JsonException)
        {
            // The texts still open; known kanji are simply not marked.
        }
    }

    /// <summary>Optional, lightweight post-study suggestion. Do not decompress bodies or load the vocabulary table.</summary>
    public async Task<ReadingTextSummary?> SuggestAfterStudyAsync(
        EngineConnection engine, IReadOnlyList<string> symbols, IReadOnlyList<string> words)
    {
        if (symbols.Count == 0 && words.Count == 0)
        {
            return null;
        }

        try
        {
            await OpenAsync();
            if (Library is not { } library)
            {
                return null;
            }

            await ReloadProfileAsync(engine);
            return await SuggestAfterStudyAsync(engine, library, Profile, HistorySnapshot, [.. words, .. symbols]);
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException or EngineException or JsonException)
        {
            // A missing or unreadable optional pack must not prevent showing a completed session.
            return null;
        }
    }

    private sealed record ReadingSuggestion(int Index, IReadOnlyList<string> Matches);

    /// <summary>
    /// Keep the pack and local history on the device. Only the engine decides whether a passage
    /// matches the session and is readable. The index refers to the exact order sent to the engine.
    /// </summary>
    public static async Task<ReadingTextSummary?> SuggestAfterStudyAsync(EngineConnection engine, ReadingLibrary library,
        ReaderProfile profile, ReadingHistory.Snapshot history, IReadOnlyList<string> studied)
    {
        var level = QuickReading.LearnerLevel(profile.StrongKanjiCount);
        HashSet<ReadingLevel> levels = [level, ReadingLevels.FromStep(level.Step() - 1), ReadingLevel.Beginner];
        var texts = await library.CandidatesAsync(levels, (1, 5), null, ReadingScript.Any, QuickReading.TargetDifficulty(level), 60)
            .ConfigureAwait(false);
        var unopened = texts.Where(text => !history.ByUid.ContainsKey(text.Uid)).ToList();

        if (unopened.Count == 0)
        {
            return null;
        }

        var profiles = await library.ProfilesAsync(unopened.Select(text => text.Id).ToList(), withVocabulary: false)
            .ConfigureAwait(false);
        var candidates = unopened.Where(text => profiles.ContainsKey(text.Id)).ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        var suggestion = await engine.SendAsync<ReadingSuggestion>("reading.suggest", new
        {
            studied,
            excerpts = candidates.Select(text => text.Excerpt).ToArray(),
            kanjiShares = candidates.Select(text => QuickReading.KanjiShare(profiles[text.Id], profile).Share).ToArray(),
        }).ConfigureAwait(false);

        return suggestion.Index >= 0 && suggestion.Index < candidates.Count ? candidates[suggestion.Index] : null;
    }

    /// <summary>Ask the engine to filter the selected text's vocabulary, never the entire library.</summary>
    public async Task<TextPractice?> PracticeWordsAsync(EngineConnection engine, ReadingTextSummary text)
    {
        if (Library is not { } library)
        {
            return null;
        }

        var contents = await library.ProfilesAsync([text.Id], withVocabulary: true);
        if (!contents.TryGetValue(text.Id, out var profile))
        {
            return null;
        }

        var words = await library.StudyWordsAsync(profile);
        var eligible = words.Count == 0 ? [] : (await engine.SendAsync<SelectedWords>("reading.practice", new { words })).Words;
        var strong = profile.Kanji.Count(kanji => Profile.IsStrong(kanji.Symbol));

        return new TextPractice(strong, profile.Kanji.Count, words.Count(Profile.KnownWords.Contains), words.Count, eligible);
    }

    public async Task ReloadHistoryAsync()
    {
        HistorySnapshot = history is null ? new([]) : await history.SnapshotAsync();
        HistoryChanged?.Invoke();
    }

    public async Task RecordOpeningAsync(ReadingTextSummary summary)
    {
        if (history is not null)
        {
            await history.RecordOpeningAsync(summary.Uid, summary.Title);
        }

        await ReloadHistoryAsync();
    }

    public async Task SetFinishedAsync(string uid, bool isFinished)
    {
        if (history is not null)
        {
            await history.SetFinishedAsync(uid, isFinished);
        }

        await ReloadHistoryAsync();
    }

    public async Task RecordPositionAsync(string uid, int paragraph)
    {
        if (history is not null)
        {
            await history.RecordPositionAsync(uid, paragraph);
        }
    }

    public ReadingHistory.Entry? Entry(string uid) => HistorySnapshot.ByUid.GetValueOrDefault(uid);

    public string? CategoryName(string? id) => id is null ? null : Categories.FirstOrDefault(category => category.Id == id)?.Name;

    public void Dispose()
    {
        Library?.Dispose();
        history?.Dispose();
        opening.Dispose();
    }
}
