using Microsoft.Data.Sqlite;

namespace Akarui.Shared.Reading;

/// <summary>
/// What the learner has read: when each text was opened, how far they got, and whether they finished
/// it. Kept beside the progress but in a file of its own (reading-history.sqlite), so that the progress
/// tables every platform shares stay as they are. Texts are named by their uid, which stays the same
/// when the library is rebuilt. The same table as the Mac's, iPhone's and Android's.
/// </summary>
public sealed class ReadingHistory : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly SemaphoreSlim oneAtATime = new(1, 1);

    public sealed record Entry(
        string Uid,
        string Title,
        DateTimeOffset FirstOpenedAt,
        DateTimeOffset LastOpenedAt,
        int OpenCount,
        /// <summary>The paragraph the learner last had in view.</summary>
        int Paragraph,
        DateTimeOffset? FinishedAt);

    /// <summary>Continue Reading uses the newest entries; badges and recommendations need every text.</summary>
    public sealed class Snapshot(IReadOnlyList<Entry> newestFirst)
    {
        public IReadOnlyList<Entry> NewestFirst { get; } = newestFirst;
        public int FinishedCount { get; } = newestFirst.Count(entry => entry.FinishedAt is not null);
        public int InProgressCount => NewestFirst.Count - FinishedCount;
        public string CountText => $"{InProgressCount} in progress · {FinishedCount} finished";
        public IReadOnlyDictionary<string, Entry> ByUid { get; } = newestFirst.ToDictionary(entry => entry.Uid);
    }

    private ReadingHistory(SqliteConnection connection)
    {
        this.connection = connection;
    }

    public static ReadingHistory Open(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS history (
                uid TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                first_opened_at REAL NOT NULL,
                last_opened_at REAL NOT NULL,
                open_count INTEGER NOT NULL,
                paragraph INTEGER NOT NULL DEFAULT 0,
                finished_at REAL
            );
            CREATE INDEX IF NOT EXISTS history_by_time ON history (last_opened_at);
            """;
        command.ExecuteNonQuery();

        return new ReadingHistory(connection);
    }

    public void Dispose()
    {
        connection.Dispose();
        oneAtATime.Dispose();
    }

    /// <summary>Seconds since 1970, as the Apple apps store them.</summary>
    private static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

    private static DateTimeOffset FromSeconds(double seconds) => DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));

    private async Task<T> RunAsync<T>(Func<T> work)
    {
        await oneAtATime.WaitAsync();

        try
        {
            return await Task.Run(work);
        }
        finally
        {
            oneAtATime.Release();
        }
    }

    private int Execute(string sql, params (string Name, object? Value)[] values)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;

        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command.ExecuteNonQuery();
    }

    public Task RecordOpeningAsync(string uid, string title) => RunAsync(() =>
    {
        var time = Now();

        return Execute("""
            INSERT INTO history (uid, title, first_opened_at, last_opened_at, open_count) VALUES ($uid, $title, $time, $time, 1)
            ON CONFLICT(uid) DO UPDATE SET last_opened_at = $time, open_count = open_count + 1, title = $title
            """, ("$uid", uid), ("$title", title), ("$time", time));
    });

    public Task RecordPositionAsync(string uid, int paragraph) => RunAsync(() =>
        Execute("UPDATE history SET paragraph = $paragraph WHERE uid = $uid", ("$paragraph", paragraph), ("$uid", uid)));

    public Task SetFinishedAsync(string uid, bool isFinished) => RunAsync(() =>
        Execute("UPDATE history SET finished_at = $time WHERE uid = $uid", ("$time", isFinished ? Now() : null), ("$uid", uid)));

    public Task<Snapshot> SnapshotAsync() => RunAsync(() =>
    {
        var entries = new List<Entry>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT uid, title, first_opened_at, last_opened_at, open_count, paragraph, finished_at FROM history ORDER BY last_opened_at DESC, uid";
        using var row = command.ExecuteReader();

        while (row.Read())
        {
            entries.Add(new Entry(
                Uid: row.GetString(0),
                Title: row.GetString(1),
                FirstOpenedAt: FromSeconds(row.GetDouble(2)),
                LastOpenedAt: FromSeconds(row.GetDouble(3)),
                OpenCount: row.GetInt32(4),
                Paragraph: row.GetInt32(5),
                FinishedAt: row.IsDBNull(6) ? null : FromSeconds(row.GetDouble(6))));
        }

        return new Snapshot(entries);
    });
}
