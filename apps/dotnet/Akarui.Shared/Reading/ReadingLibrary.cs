using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Akarui.Shared.Reading;

/// <summary>
/// The reading library: the bundled pack (content-packs/reading/akarui-reading.sqlite, built by
/// npm run reading), opened read-only next to the app. One query runs at a time, away from the
/// interface; lists, filters and searches read only the small indexed tables, and a text's body is
/// read and decoded when it is opened. The same rules as the Mac, iPhone and Android apps.
/// </summary>
/// <remarks>
/// This file opens the pack and lists texts; ReadingLibrary.Search finds texts, ReadingLibrary.Profiles
/// tells what each text contains, and ReadingLibrary.Documents opens a text. PackDecoding and
/// PackStructure read the pack's compact formats.
/// </remarks>
public sealed partial class ReadingLibrary : IDisposable
{
    public const string PackFileName = "akarui-reading.sqlite";

    private const string SummaryColumns = "id, uid, title, subtitle, title_english, author, origin, estimated_level, assigned_level, difficulty, " +
        "characters, reading_minutes, unique_kanji, primary_category, excerpt";

    // SQLite flattens this projection. No list query fetches the per-piece replacement map.
    private const string HiraganaTexts = """
        (SELECT texts.*, h.level AS display_level, h.minutes AS display_minutes,
                h.title AS display_title, h.excerpt AS display_excerpt
         FROM texts JOIN hiragana_readings h ON h.text_id = texts.id)
        """;
    private const string HiraganaColumns = "id, uid, display_title, NULL, title_english, author, origin, estimated_level, assigned_level, difficulty, " +
        "characters, display_minutes, unique_kanji, primary_category, display_excerpt, display_level";

    private readonly bool hasHiraganaReadings;
    private readonly SqliteConnection connection;
    private readonly SemaphoreSlim oneAtATime = new(1, 1);
    private readonly Dictionary<int, string> kanjiSymbols = [];
    private readonly Dictionary<string, int> kanjiIds = [];
    private readonly Dictionary<string, int> akaruiKanjiLevels = [];
    private Dictionary<int, VocabularyFacts>? vocabularyFacts;
    private List<ReadingCategory>? cachedCategories;

    /// <summary>What Quick Reading needs to know of each word to judge whether the learner can read it.</summary>
    public sealed record VocabularyFacts(IReadOnlyList<string> Kanji, bool IsAkaruiWord, bool IsCommon, bool IsKanaOnly);

    public sealed record TextProfile(IReadOnlyList<(string Symbol, int Count)> Kanji, IReadOnlyList<(int Id, int Count)> Vocabulary);

    public sealed record Page(IReadOnlyList<ReadingTextSummary> Texts, int Total);

    private ReadingLibrary(SqliteConnection connection)
    {
        this.connection = connection;
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'hiragana_readings'";
        hasHiraganaReadings = command.ExecuteScalar() is not null;
    }

    /// <summary>The pack beside the app (Content/akarui-reading.sqlite), or null when it is not there.</summary>
    public static string? FindBundledPack()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Content", PackFileName);

        return File.Exists(path) ? path : null;
    }

    public static async Task<ReadingLibrary> OpenAsync(string path)
    {
        return await Task.Run(() =>
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Private,
                Pooling = false,
            };
            var connection = new SqliteConnection(builder.ToString());
            connection.Open();

            return new ReadingLibrary(connection);
        });
    }

    public void Dispose()
    {
        connection.Dispose();
        oneAtATime.Dispose();
    }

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

    private void Query(string sql, IReadOnlyList<object> values, Action<SqliteDataReader> readRow)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;

        for (var index = 0; index < values.Count; index++)
        {
            command.Parameters.AddWithValue($"$p{index}", values[index]);
        }

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            readRow(reader);
        }
    }

    /// <summary>The SQL with each ? numbered, as Microsoft.Data.Sqlite names parameters.</summary>
    private void QueryMarked(string sql, IReadOnlyList<object> values, Action<SqliteDataReader> readRow)
    {
        var numbered = new StringBuilder(sql.Length + 16);
        var number = 0;

        foreach (var character in sql)
        {
            if (character == '?')
            {
                numbered.Append("$p").Append(number);
                number += 1;
            }
            else
            {
                numbered.Append(character);
            }
        }

        Query(numbered.ToString(), values, readRow);
    }

    private static string? OptionalText(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetString(column);

    private static int? OptionalInt(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetInt32(column);

    private static byte[] Blob(SqliteDataReader row, int column) => row.IsDBNull(column) ? [] : (byte[])row.GetValue(column);

    private static ReadingTextSummary ReadSummary(SqliteDataReader row) => new(
        Id: row.GetInt32(0),
        Uid: row.GetString(1),
        Title: row.GetString(2),
        Subtitle: OptionalText(row, 3),
        TitleEnglish: OptionalText(row, 4),
        Author: OptionalText(row, 5) ?? "",
        Origin: OptionalText(row, 6) ?? "",
        Level: ReadingLevels.FromRaw(row.GetInt32(7)) ?? ReadingLevel.Advanced,
        AssignedLevel: row.IsDBNull(8) ? null : ReadingLevels.FromRaw(row.GetInt32(8)),
        Difficulty: row.GetDouble(9),
        Characters: row.GetInt32(10),
        ReadingMinutes: row.GetInt32(11),
        UniqueKanji: row.GetInt32(12),
        PrimaryCategory: OptionalText(row, 13),
        Excerpt: OptionalText(row, 14) ?? "",
        HiraganaLevel: row.FieldCount > 15 ? ReadingLevels.FromRaw(row.GetInt32(15)) : null);

    // Facts about the pack

    public Task<int> TextCountAsync() => RunAsync(() =>
    {
        var count = 0;
        QueryMarked("SELECT COUNT(*) FROM texts", [], row => count = row.GetInt32(0));

        return count;
    });

    public Task<IReadOnlyList<ReadingCategory>> CategoriesAsync() => RunAsync<IReadOnlyList<ReadingCategory>>(() =>
    {
        if (cachedCategories is null)
        {
            var categories = new List<ReadingCategory>();
            QueryMarked("SELECT id, name, text_count FROM categories WHERE text_count > 0 ORDER BY name", [], row =>
                categories.Add(new ReadingCategory(row.GetString(0), row.GetString(1), row.GetInt32(2))));
            cachedCategories = categories;
        }

        return cachedCategories;
    });

    private void LoadKanji()
    {
        if (kanjiSymbols.Count > 0)
        {
            return;
        }

        QueryMarked("SELECT id, symbol, akarui_level FROM kanji", [], row =>
        {
            var id = row.GetInt32(0);
            var symbol = row.GetString(1);
            kanjiSymbols[id] = symbol;
            kanjiIds[symbol] = id;

            if (!row.IsDBNull(2))
            {
                akaruiKanjiLevels[symbol] = row.GetInt32(2);
            }
        });
    }

    /// <summary>Whether AKARUI teaches this kanji, so that it has a character page and can be studied.</summary>
    public Task<bool> IsAkaruiKanjiAsync(string symbol) => RunAsync(() =>
    {
        LoadKanji();

        return akaruiKanjiLevels.ContainsKey(symbol);
    });

    // Lists

    private bool ProjectsHiragana(ReadingScript script) => hasHiraganaReadings && script == ReadingScript.Hiragana;

    private static string TextSource(bool projected) => projected ? HiraganaTexts : "texts";

    private static string Columns(bool projected) => projected ? HiraganaColumns : SummaryColumns;

    private static (List<string> Conditions, List<object> Values) Conditions(
        ReadingLevel? level, string? category, ReadingScript script, bool projected)
    {
        var conditions = new List<string>();
        var values = new List<object>();

        if (level is ReadingLevel chosenLevel)
        {
            conditions.Add(projected ? "? IN (estimated_level, display_level)" : "estimated_level = ?");
            values.Add(chosenLevel.Raw());
        }

        if (category is not null)
        {
            conditions.Add("id IN (SELECT text_id FROM text_categories WHERE category = ?)");
            values.Add(category);
        }

        if (!projected && script.Condition() is string scriptCondition)
        {
            conditions.Add(scriptCondition);
        }

        return (conditions, values);
    }

    /// <summary>One page of the library, easiest first, or of search results, best first.</summary>
    public Task<Page> PageAsync(ReadingFilter filter, int offset, int limit) => RunAsync(() =>
    {
        var search = filter.Search.Trim();
        var projected = ProjectsHiragana(filter.Script);

        if (search.Length > 0)
        {
            var ranked = SearchTextIds(search, projected);
            var allowed = FilteredIds(filter.Level, filter.Category, filter.Script, ranked);
            var pageIds = allowed.Skip(offset).Take(limit).ToList();
            var summaries = SummariesNow(pageIds, projected);

            return new Page(pageIds.Where(summaries.ContainsKey).Select(id => summaries[id]).ToList(), allowed.Count);
        }

        var (conditions, values) = Conditions(filter.Level, filter.Category, filter.Script, projected);
        var whereClause = conditions.Count == 0 ? "" : "WHERE " + string.Join(" AND ", conditions);
        var total = 0;
        QueryMarked($"SELECT COUNT(*) FROM {TextSource(projected)} {whereClause}", values, row => total = row.GetInt32(0));

        var texts = new List<ReadingTextSummary>();
        // Ids follow difficulty, easiest first (see the build).
        QueryMarked($"SELECT {Columns(projected)} FROM {TextSource(projected)} {whereClause} ORDER BY id LIMIT ? OFFSET ?", [.. values, limit, offset], row => texts.Add(ReadSummary(row)));

        return new Page(texts, total);
    });

    private Dictionary<int, ReadingTextSummary> SummariesNow(IReadOnlyList<int> ids, bool projected)
    {
        var found = new Dictionary<int, ReadingTextSummary>();

        foreach (var chunk in ids.Chunk(500))
        {
            var marks = string.Join(",", chunk.Select(_ => "?"));
            QueryMarked($"SELECT {Columns(projected)} FROM {TextSource(projected)} WHERE id IN ({marks})", chunk.Cast<object>().ToList(), row =>
            {
                var summary = ReadSummary(row);
                found[summary.Id] = summary;
            });
        }

        return found;
    }

    private ReadingTextSummary? SummaryNow(string uid, bool projected = false)
    {
        ReadingTextSummary? found = null;
        QueryMarked($"SELECT {Columns(projected)} FROM {TextSource(projected)} WHERE uid = ?", [uid], row => found = ReadSummary(row));

        return found;
    }

    public Task<ReadingTextSummary?> SummaryAsync(string uid) => RunAsync(() => SummaryNow(uid));

    private List<int> FilteredIds(ReadingLevel? level, string? category, ReadingScript script, List<int> ranked)
    {
        if (level is null && category is null && script == ReadingScript.Any)
        {
            return ranked;
        }

        var projected = ProjectsHiragana(script);
        var (conditions, values) = Conditions(level, category, script, projected);
        var whereClause = conditions.Count == 0 ? "" : "WHERE " + string.Join(" AND ", conditions);
        var allowed = new HashSet<int>();
        QueryMarked($"SELECT id FROM {TextSource(projected)} {whereClause}", values, row => allowed.Add(row.GetInt32(0)));

        return ranked.Where(allowed.Contains).ToList();
    }
}
