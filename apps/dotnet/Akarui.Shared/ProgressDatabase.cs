using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Akarui.Shared;

/// <summary>
/// Learning progress on this device, in SQLite. It holds no study material: that ships with the app
/// and is updated independently. The layout is the same on every platform (spec/STORAGE.md).
///
/// The engine decides what to save; this class only applies the changes it reports, each batch in
/// one transaction, so progress is never left half-written.
/// </summary>
public sealed class ProgressDatabase : IDisposable
{
    /// <summary>Raise this and add a step to <see cref="Migrations"/> when the tables change.</summary>
    public const int CurrentSchemaVersion = 2;

    private static readonly string[][] Migrations =
    [
        // Version 1: one row per character, one row of general data, and the review history.
        [
            "CREATE TABLE characters (symbol TEXT PRIMARY KEY, progress TEXT NOT NULL)",
            "CREATE TABLE general (id INTEGER PRIMARY KEY CHECK (id = 1), data TEXT NOT NULL)",
            """
            CREATE TABLE reviews (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                symbol TEXT NOT NULL,
                skill TEXT NOT NULL,
                exercise_id TEXT NOT NULL,
                score REAL NOT NULL,
                reviewed_at INTEGER NOT NULL
            )
            """,
            "CREATE INDEX reviews_by_time ON reviews (reviewed_at)",
        ],
        // Version 2: words are remembered too, one row per word.
        [
            "CREATE TABLE words (text TEXT PRIMARY KEY, progress TEXT NOT NULL)",
        ],
    ];

    private readonly SqliteConnection connection;

    private ProgressDatabase(SqliteConnection connection)
    {
        this.connection = connection;
    }

    public string FilePath { get; private init; } = "";

    /// <summary>Opens the database, creating or upgrading it as needed. A copy is kept before every upgrade.</summary>
    public static ProgressDatabase Open(string filePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
        Directory.CreateDirectory(directory);

        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = filePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ToString());

        connection.Open();
        Execute(connection, "PRAGMA journal_mode = WAL");
        Execute(connection, "PRAGMA synchronous = NORMAL");

        var database = new ProgressDatabase(connection) { FilePath = filePath };
        database.Upgrade();

        return database;
    }

    public int SchemaVersion => Convert.ToInt32(QueryScalar("PRAGMA user_version"));

    private void Upgrade()
    {
        var savedVersion = SchemaVersion;

        if (savedVersion > CurrentSchemaVersion)
        {
            throw new InvalidOperationException(
                $"This progress was saved by a newer version of Akarui (storage version {savedVersion}). Update the app to open it.");
        }

        var hasSavedProgress = savedVersion > 0;

        if (hasSavedProgress && savedVersion < CurrentSchemaVersion)
        {
            KeepCopyBeforeUpgrade(savedVersion);
        }

        for (var version = savedVersion + 1; version <= CurrentSchemaVersion; version++)
        {
            using var transaction = connection.BeginTransaction();

            foreach (var statement in Migrations[version - 1])
            {
                Execute(connection, statement, transaction);
            }

            Execute(connection, $"PRAGMA user_version = {version}", transaction);
            transaction.Commit();
        }
    }

    private void KeepCopyBeforeUpgrade(int savedVersion)
    {
        var copyPath = $"{FilePath}.before-upgrade-from-{savedVersion}";
        Execute(connection, "PRAGMA wal_checkpoint(TRUNCATE)");
        File.Copy(FilePath, copyPath, overwrite: true);
    }

    /// <summary>Everything the engine needs at start, except the review history.</summary>
    public SavedProgress LoadProgress()
    {
        var characters = ReadJsonColumn("SELECT progress FROM characters");
        var words = ReadJsonColumn("SELECT progress FROM words");
        var generalText = QueryScalar("SELECT data FROM general WHERE id = 1") as string;
        JsonElement? general = generalText is null ? null : ParseJson(generalText);

        return new SavedProgress(characters, words, general);
    }

    private List<JsonElement> ReadJsonColumn(string query)
    {
        var values = new List<JsonElement>();
        using var command = CreateCommand(query);
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            values.Add(ParseJson(reader.GetString(0)));
        }

        return values;
    }

    /// <summary>The review history as the JSON array the engine reads, oldest first.</summary>
    public string ReadReviewsAsJson()
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartArray();

            using var command = CreateCommand("SELECT symbol, skill, exercise_id, score, reviewed_at FROM reviews ORDER BY id");
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                writer.WriteStartObject();
                writer.WriteString("symbol", reader.GetString(0));
                writer.WriteString("skill", reader.GetString(1));
                writer.WriteString("exerciseId", reader.GetString(2));
                writer.WriteNumber("score", reader.GetDouble(3));
                writer.WriteNumber("reviewedAt", reader.GetInt64(4));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public int CountReviews() => Convert.ToInt32(QueryScalar("SELECT COUNT(*) FROM reviews"));

    /// <summary>Applies the changes of one engine response, all or nothing.</summary>
    public void Apply(JsonElement changes)
    {
        if (changes.GetArrayLength() == 0)
        {
            return;
        }

        using var transaction = connection.BeginTransaction();

        foreach (var change in changes.EnumerateArray())
        {
            ApplyChange(change, transaction);
        }

        transaction.Commit();
    }

    private void ApplyChange(JsonElement change, SqliteTransaction transaction)
    {
        var kind = change.GetProperty("kind").GetString();

        switch (kind)
        {
            case "save-character":
                SaveCharacter(change.GetProperty("progress"), transaction);
                break;
            case "delete-character":
                DeleteCharacter(change.GetProperty("symbol").GetString()!, transaction);
                break;
            case "save-word":
                SaveWord(change.GetProperty("progress"), transaction);
                break;
            case "delete-word":
                DeleteWord(change.GetProperty("text").GetString()!, transaction);
                break;
            case "save-general":
                SaveGeneral(change.GetProperty("general"), transaction);
                break;
            case "add-reviews":
                AddReviews(change.GetProperty("reviews"), transaction);
                break;
            case "replace-everything":
                ReplaceEverything(change.GetProperty("file"), transaction);
                break;
            default:
                throw new InvalidOperationException($"The engine reported an unknown change \"{kind}\".");
        }
    }

    private void SaveCharacter(JsonElement progress, SqliteTransaction transaction)
    {
        using var command = CreateCommand("INSERT OR REPLACE INTO characters (symbol, progress) VALUES ($symbol, $progress)", transaction);
        command.Parameters.AddWithValue("$symbol", progress.GetProperty("symbol").GetString());
        command.Parameters.AddWithValue("$progress", progress.GetRawText());
        command.ExecuteNonQuery();
    }

    private void DeleteCharacter(string symbol, SqliteTransaction transaction)
    {
        using var command = CreateCommand("DELETE FROM characters WHERE symbol = $symbol", transaction);
        command.Parameters.AddWithValue("$symbol", symbol);
        command.ExecuteNonQuery();
    }

    private void SaveWord(JsonElement progress, SqliteTransaction transaction)
    {
        using var command = CreateCommand("INSERT OR REPLACE INTO words (text, progress) VALUES ($text, $progress)", transaction);
        command.Parameters.AddWithValue("$text", progress.GetProperty("text").GetString());
        command.Parameters.AddWithValue("$progress", progress.GetRawText());
        command.ExecuteNonQuery();
    }

    private void DeleteWord(string text, SqliteTransaction transaction)
    {
        using var command = CreateCommand("DELETE FROM words WHERE text = $text", transaction);
        command.Parameters.AddWithValue("$text", text);
        command.ExecuteNonQuery();
    }

    private void SaveGeneral(JsonElement general, SqliteTransaction transaction)
    {
        using var command = CreateCommand("INSERT OR REPLACE INTO general (id, data) VALUES (1, $data)", transaction);
        command.Parameters.AddWithValue("$data", general.GetRawText());
        command.ExecuteNonQuery();
    }

    private void AddReviews(JsonElement reviews, SqliteTransaction transaction)
    {
        using var command = CreateCommand(
            "INSERT INTO reviews (symbol, skill, exercise_id, score, reviewed_at) VALUES ($symbol, $skill, $exercise, $score, $time)",
            transaction);

        var symbol = command.Parameters.Add("$symbol", SqliteType.Text);
        var skill = command.Parameters.Add("$skill", SqliteType.Text);
        var exercise = command.Parameters.Add("$exercise", SqliteType.Text);
        var score = command.Parameters.Add("$score", SqliteType.Real);
        var time = command.Parameters.Add("$time", SqliteType.Integer);

        foreach (var review in reviews.EnumerateArray())
        {
            symbol.Value = review.GetProperty("symbol").GetString();
            skill.Value = review.GetProperty("skill").GetString();
            exercise.Value = review.GetProperty("exerciseId").GetString();
            score.Value = review.GetProperty("score").GetDouble();
            time.Value = review.GetProperty("reviewedAt").GetInt64();
            command.ExecuteNonQuery();
        }
    }

    private void ReplaceEverything(JsonElement file, SqliteTransaction transaction)
    {
        Execute(connection, "DELETE FROM characters", transaction);
        Execute(connection, "DELETE FROM words", transaction);
        Execute(connection, "DELETE FROM reviews", transaction);
        Execute(connection, "DELETE FROM general", transaction);

        foreach (var progress in file.GetProperty("characters").EnumerateArray())
        {
            SaveCharacter(progress, transaction);
        }

        foreach (var progress in file.GetProperty("words").EnumerateArray())
        {
            SaveWord(progress, transaction);
        }

        SaveGeneral(file.GetProperty("general"), transaction);
        AddReviews(file.GetProperty("reviews"), transaction);
    }

    private SqliteCommand CreateCommand(string sql, SqliteTransaction? transaction = null)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;

        return command;
    }

    private object? QueryScalar(string sql)
    {
        using var command = CreateCommand(sql);

        return command.ExecuteScalar();
    }

    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        command.ExecuteNonQuery();
    }

    private static JsonElement ParseJson(string text)
    {
        using var document = JsonDocument.Parse(text);

        return document.RootElement.Clone();
    }

    public void Dispose()
    {
        connection.Dispose();
    }
}

public sealed record SavedProgress(IReadOnlyList<JsonElement> Characters, IReadOnlyList<JsonElement> Words, JsonElement? General);
