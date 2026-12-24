using System.Text.Json;

namespace Akarui.Shared.Reading;

/// <summary>
/// What the Reading page and the reader share: the library, the history, and what the learner knows
/// (from the engine, so "known" means the same as in Cards). Opened the first time Reading is shown.
/// </summary>
public sealed class ReadingState(string historyPath) : IDisposable
{
    private readonly SemaphoreSlim opening = new(1, 1);
    private ReadingHistory? history;

    public ReadingLibrary? Library { get; private set; }
    public ReaderProfile Profile { get; private set; } = ReaderProfile.Empty;
    public IReadOnlyList<ReadingHistory.Entry> Recent { get; private set; } = [];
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

    private sealed record ProfileResult(IReadOnlyList<ProfileCharacter> Characters, double StrongStrength);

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

            Profile = new ReaderProfile(strengths, result.StrongStrength);
        }
        catch (Exception error) when (error is EngineException or JsonException)
        {
            // The texts still open; known kanji are simply not marked.
        }
    }

    public async Task ReloadHistoryAsync()
    {
        Recent = history is null ? [] : await history.RecentAsync(200);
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

    public ReadingHistory.Entry? Entry(string uid) => Recent.FirstOrDefault(entry => entry.Uid == uid);

    public string? CategoryName(string? id) => id is null ? null : Categories.FirstOrDefault(category => category.Id == id)?.Name;

    public void Dispose()
    {
        Library?.Dispose();
        history?.Dispose();
        opening.Dispose();
    }
}
