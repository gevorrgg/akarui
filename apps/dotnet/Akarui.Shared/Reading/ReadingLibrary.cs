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
public sealed class ReadingLibrary : IDisposable
{
    public const string PackFileName = "akarui-reading.sqlite";

    private const string SummaryColumns = "id, uid, title, subtitle, title_english, author, origin, estimated_level, assigned_level, difficulty, " +
        "characters, reading_minutes, unique_kanji, primary_category, excerpt";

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
        Excerpt: OptionalText(row, 14) ?? "");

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

    private static (List<string> Conditions, List<object> Values) Conditions(ReadingLevel? level, string? category, ReadingScript script)
    {
        var conditions = new List<string>();
        var values = new List<object>();

        if (level is ReadingLevel chosenLevel)
        {
            conditions.Add("estimated_level = ?");
            values.Add(chosenLevel.Raw());
        }

        if (category is not null)
        {
            conditions.Add("id IN (SELECT text_id FROM text_categories WHERE category = ?)");
            values.Add(category);
        }

        if (script.Condition() is string scriptCondition)
        {
            conditions.Add(scriptCondition);
        }

        return (conditions, values);
    }

    /// <summary>One page of the library, easiest first, or of search results, best first.</summary>
    public Task<Page> PageAsync(ReadingFilter filter, int offset, int limit) => RunAsync(() =>
    {
        var search = filter.Search.Trim();

        if (search.Length > 0)
        {
            var ranked = SearchTextIds(search);
            var allowed = FilteredIds(filter.Level, filter.Category, filter.Script, ranked);
            var pageIds = allowed.Skip(offset).Take(limit).ToList();
            var summaries = SummariesNow(pageIds);

            return new Page(pageIds.Where(summaries.ContainsKey).Select(id => summaries[id]).ToList(), allowed.Count);
        }

        var (conditions, values) = Conditions(filter.Level, filter.Category, filter.Script);
        var whereClause = conditions.Count == 0 ? "" : "WHERE " + string.Join(" AND ", conditions);
        var total = 0;
        QueryMarked($"SELECT COUNT(*) FROM texts {whereClause}", values, row => total = row.GetInt32(0));

        var texts = new List<ReadingTextSummary>();
        // Ids follow difficulty, easiest first (see the build).
        QueryMarked($"SELECT {SummaryColumns} FROM texts {whereClause} ORDER BY id LIMIT ? OFFSET ?", [.. values, limit, offset], row => texts.Add(ReadSummary(row)));

        return new Page(texts, total);
    });

    private Dictionary<int, ReadingTextSummary> SummariesNow(IReadOnlyList<int> ids)
    {
        var found = new Dictionary<int, ReadingTextSummary>();

        foreach (var chunk in ids.Chunk(500))
        {
            var marks = string.Join(",", chunk.Select(_ => "?"));
            QueryMarked($"SELECT {SummaryColumns} FROM texts WHERE id IN ({marks})", chunk.Cast<object>().ToList(), row =>
            {
                var summary = ReadSummary(row);
                found[summary.Id] = summary;
            });
        }

        return found;
    }

    private ReadingTextSummary? SummaryNow(string uid)
    {
        ReadingTextSummary? found = null;
        QueryMarked($"SELECT {SummaryColumns} FROM texts WHERE uid = ?", [uid], row => found = ReadSummary(row));

        return found;
    }

    public Task<ReadingTextSummary?> SummaryAsync(string uid) => RunAsync(() => SummaryNow(uid));

    private List<int> FilteredIds(ReadingLevel? level, string? category, ReadingScript script, List<int> ranked)
    {
        if (level is null && category is null && script == ReadingScript.Any)
        {
            return ranked;
        }

        var (conditions, values) = Conditions(level, category, script);
        var allowed = new HashSet<int>();
        QueryMarked("SELECT id FROM texts WHERE " + string.Join(" AND ", conditions), values, row => allowed.Add(row.GetInt32(0)));

        return ranked.Where(allowed.Contains).ToList();
    }

    // Search: titles and authors, then the words and kanji the texts contain.

    /// <summary>
    /// Texts that match every part of the search (parts are separated by spaces), best first: a match
    /// in the title or author first, then by how often the words or kanji occur.
    /// </summary>
    private List<int> SearchTextIds(string search)
    {
        LoadKanji();
        var parts = search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var scores = new Dictionary<int, double>();
        var isFirstPart = true;

        foreach (var part in parts)
        {
            var partScores = new Dictionary<int, double>();
            var pattern = $"%{part}%";

            void Add(int id, double score) => partScores[id] = partScores.GetValueOrDefault(id) + score;

            QueryMarked("SELECT id FROM texts WHERE title LIKE ? OR author LIKE ? OR title_english LIKE ? OR subtitle LIKE ? OR author_reading LIKE ?",
                [pattern, pattern, pattern, pattern, pattern], row => Add(row.GetInt32(0), 1_000_000));

            foreach (var vocabularyId in MatchingVocabulary(part))
            {
                foreach (var (id, count) in Postings("vocabulary_postings", "vocabulary_id", vocabularyId))
                {
                    Add(id, count);
                }
            }

            // A lone kanji, or kanji the words did not catch, are searched as characters.
            var kanji = ReaderProfile.KanjiIn(part);
            var isOneCharacter = part.EnumerateRunes().Count() == 1;

            if (isOneCharacter || partScores.Count == 0)
            {
                foreach (var symbol in kanji)
                {
                    if (!kanjiIds.TryGetValue(symbol, out var kanjiId))
                    {
                        continue;
                    }

                    foreach (var (id, count) in Postings("kanji_postings", "kanji_id", kanjiId))
                    {
                        Add(id, (double)count / Math.Max(1, kanji.Count));
                    }
                }
            }

            if (isFirstPart)
            {
                scores = partScores;
                isFirstPart = false;
            }
            else
            {
                scores = scores.Where(entry => partScores.ContainsKey(entry.Key))
                    .ToDictionary(entry => entry.Key, entry => entry.Value + partScores[entry.Key]);
            }
        }

        return scores.OrderByDescending(entry => entry.Value).ThenBy(entry => entry.Key).Select(entry => entry.Key).ToList();
    }

    /// <summary>Words whose dictionary form, reading or a written form is the search, then those that begin with it.</summary>
    private List<int> MatchingVocabulary(string part)
    {
        var ids = new List<int>();
        var seen = new HashSet<int>();

        void Add(int id)
        {
            if (seen.Add(id))
            {
                ids.Add(id);
            }
        }

        QueryMarked("SELECT id FROM vocabulary WHERE lemma = ? OR reading = ? ORDER BY occurrences DESC LIMIT 30", [part, ReaderProfile.ToHiragana(part)], row => Add(row.GetInt32(0)));
        QueryMarked("SELECT DISTINCT vocabulary_id FROM forms WHERE surface = ? AND vocabulary_id IS NOT NULL LIMIT 30", [part], row => Add(row.GetInt32(0)));

        if (ids.Count == 0 && part.EnumerateRunes().Count() >= 2)
        {
            QueryMarked("SELECT id FROM vocabulary WHERE lemma >= ? AND lemma < ? ORDER BY occurrences DESC LIMIT 20", [part, part + "\uDBFF\uDFFF"], row => Add(row.GetInt32(0)));
        }

        return ids;
    }

    private List<(int Id, int Count)> Postings(string table, string column, int id)
    {
        byte[]? data = null;
        QueryMarked($"SELECT texts FROM {table} WHERE {column} = ?", [id], row => data = Blob(row, 0));

        return data is null ? [] : PackDecoding.Counts(data);
    }

    // Profiles, for the share of known kanji and for Quick Reading

    public Task<IReadOnlyDictionary<int, TextProfile>> ProfilesAsync(IReadOnlyList<int> ids, bool withVocabulary) => RunAsync<IReadOnlyDictionary<int, TextProfile>>(() =>
    {
        LoadKanji();
        var profiles = new Dictionary<int, TextProfile>();
        var columns = withVocabulary ? "text_id, kanji, vocabulary" : "text_id, kanji";

        foreach (var chunk in ids.Chunk(500))
        {
            var marks = string.Join(",", chunk.Select(_ => "?"));
            QueryMarked($"SELECT {columns} FROM text_profiles WHERE text_id IN ({marks})", chunk.Cast<object>().ToList(), row =>
            {
                var kanji = PackDecoding.Counts(Blob(row, 1)).Select(pair => (kanjiSymbols.GetValueOrDefault(pair.Id, ""), pair.Count)).ToList();
                var vocabulary = withVocabulary ? PackDecoding.Counts(Blob(row, 2)) : [];
                profiles[row.GetInt32(0)] = new TextProfile(kanji, vocabulary);
            });
        }

        return profiles;
    });

    /// <summary>Every content word's kanji and how common it is, read once.</summary>
    public Task<IReadOnlyDictionary<int, VocabularyFacts>> VocabularyFactsTableAsync() => RunAsync<IReadOnlyDictionary<int, VocabularyFacts>>(() =>
    {
        if (vocabularyFacts is null)
        {
            var facts = new Dictionary<int, VocabularyFacts>();
            QueryMarked("SELECT id, kanji, is_akarui_word, is_common, is_kana_only FROM vocabulary WHERE is_content_word = 1", [], row =>
            {
                var kanji = OptionalText(row, 1) ?? "";
                facts[row.GetInt32(0)] = new VocabularyFacts(ReaderProfile.KanjiIn(kanji), row.GetInt32(2) == 1, row.GetInt32(3) == 1, row.GetInt32(4) == 1);
            });
            vocabularyFacts = facts;
        }

        return vocabularyFacts;
    });

    /// <summary>Quick Reading's candidates: texts of these levels, in this length and topic, nearest the target difficulty first.</summary>
    public Task<IReadOnlyList<ReadingTextSummary>> CandidatesAsync(
        IEnumerable<ReadingLevel> levels,
        (int First, int Last)? minutes,
        string? category,
        ReadingScript script,
        double targetDifficulty,
        int limit) => RunAsync<IReadOnlyList<ReadingTextSummary>>(() =>
    {
        var conditions = new List<string> { $"estimated_level IN ({string.Join(",", levels.Select(level => level.Raw()))})" };
        var values = new List<object>();

        if (minutes is var (first, last))
        {
            conditions.Add("reading_minutes BETWEEN ? AND ?");
            values.Add(first);
            values.Add(last);
        }

        if (category is not null)
        {
            conditions.Add("id IN (SELECT text_id FROM text_categories WHERE category = ?)");
            values.Add(category);
        }

        if (script.Condition() is string scriptCondition)
        {
            conditions.Add(scriptCondition);
        }

        var texts = new List<ReadingTextSummary>();
        var sql = $"SELECT {SummaryColumns} FROM texts WHERE {string.Join(" AND ", conditions)} ORDER BY ABS(difficulty - ?), id LIMIT ?";
        QueryMarked(sql, [.. values, targetDifficulty, limit], row => texts.Add(ReadSummary(row)));

        return texts;
    });

    private List<string> CategoriesNow(int id)
    {
        var categories = new List<string>();
        QueryMarked("SELECT category FROM text_categories WHERE text_id = ?", [id], row => categories.Add(row.GetString(0)));

        return categories;
    }

    public Task<IReadOnlyList<string>> CategoriesOfTextAsync(int id) => RunAsync<IReadOnlyList<string>>(() => CategoriesNow(id));

    // Opening a text

    public Task<ReadingVocabulary?> VocabularyAsync(int id) => RunAsync(() =>
    {
        ReadingVocabulary? found = null;
        QueryMarked("SELECT id, lemma, reading, part_of_speech, gloss, is_akarui_word, is_common, kanji FROM vocabulary WHERE id = ?", [id], row =>
        {
            found = new ReadingVocabulary(
                Id: row.GetInt32(0),
                Lemma: row.GetString(1),
                Reading: OptionalText(row, 2),
                PartOfSpeech: OptionalText(row, 3) ?? "",
                Gloss: OptionalText(row, 4),
                IsAkaruiWord: row.GetInt32(5) == 1,
                IsCommon: row.GetInt32(6) == 1,
                Kanji: ReaderProfile.KanjiIn(OptionalText(row, 7) ?? ""));
        });

        return found;
    });

    public Task<ReadingDocument> DocumentAsync(string uid) => RunAsync(() =>
    {
        var summary = SummaryNow(uid) ?? throw new InvalidOperationException("This text is no longer in the library.");
        byte[] body = [];
        byte[] structure = [];
        byte[] readings = [];
        string? translation = null;

        QueryMarked("SELECT body, structure, readings, translation FROM text_content WHERE text_id = ?", [summary.Id], row =>
        {
            body = PackDecoding.Inflate(Blob(row, 0));
            structure = PackDecoding.Inflate(Blob(row, 1));
            readings = PackDecoding.Inflate(Blob(row, 2));
            translation = OptionalText(row, 3);
        });

        var text = Encoding.UTF8.GetString(body);
        var readingList = Encoding.UTF8.GetString(readings).Split('\u001F');
        var decoded = PackStructure.Decode(structure);
        var forms = LoadForms(decoded.Tokens.Select(token => token.Form).Where(form => form >= 0).ToHashSet());
        var paragraphs = PackStructure.BuildParagraphs(text, decoded, readingList, forms);

        return new ReadingDocument(
            Summary: summary,
            Paragraphs: paragraphs,
            SentenceCount: decoded.SentenceCount,
            Provenance: Provenance(summary.Id),
            Keywords: Keywords(summary.Id),
            Categories: CategoriesNow(summary.Id),
            Translation: translation);
    });

    private List<string> Keywords(int id)
    {
        var keywords = new List<string>();
        QueryMarked("SELECT keywords FROM texts WHERE id = ?", [id], row =>
            keywords = (OptionalText(row, 0) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList());

        return keywords;
    }

    private ReadingProvenance Provenance(int id)
    {
        ReadingProvenance? provenance = null;
        const string sql = """
            SELECT s.name, s.url, t.source_url, t.licence, t.attribution, t.origin, t.publication, t.processing_notes, t.imported_at,
                   t.difficulty, t.difficulty_version, t.assigned_level, s.notes
            FROM texts t JOIN sources s ON s.id = t.source_id WHERE t.id = ?
            """;

        QueryMarked(sql, [id], row =>
        {
            var publication = new Dictionary<string, string>();
            var notes = new List<string>();

            try
            {
                using var json = JsonDocument.Parse(OptionalText(row, 6) ?? "{}");

                foreach (var property in json.RootElement.EnumerateObject())
                {
                    var value = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.GetRawText();

                    if (!string.IsNullOrEmpty(value))
                    {
                        publication[property.Name] = value;
                    }
                }
            }
            catch (JsonException)
            {
                // A publication record that does not parse is left out; the source and licence remain.
            }

            try
            {
                using var json = JsonDocument.Parse(OptionalText(row, 7) ?? "[]");
                notes.AddRange(json.RootElement.EnumerateArray().Select(note => note.GetString() ?? "").Where(note => note.Length > 0));
            }
            catch (JsonException)
            {
                // As above.
            }

            if (OptionalText(row, 12) is string sourceNotes)
            {
                notes.Add(sourceNotes);
            }

            var assigned = row.IsDBNull(11) ? null : ReadingLevels.FromRaw(row.GetInt32(11));
            var difficultyNote = $"Difficulty {Math.Round(row.GetDouble(9), MidpointRounding.AwayFromZero)} of 100 (AKARUI estimate, version {row.GetInt32(10)})" +
                (assigned is ReadingLevel level ? $"; written for {level.Label()}" : "");

            provenance = new ReadingProvenance(
                SourceName: OptionalText(row, 0) ?? "",
                SourceUrl: OptionalText(row, 1) ?? "",
                TextUrl: OptionalText(row, 2) ?? "",
                Licence: OptionalText(row, 3) ?? "",
                Attribution: OptionalText(row, 4) ?? "",
                Origin: OptionalText(row, 5) ?? "",
                Publication: publication,
                ProcessingNotes: notes,
                ImportedAt: OptionalText(row, 8) ?? "",
                DifficultyNote: difficultyNote);
        });

        return provenance ?? throw new InvalidOperationException("The text's source is missing from the library.");
    }

    private Dictionary<int, ReadingForm> LoadForms(HashSet<int> ids)
    {
        var forms = new Dictionary<int, ReadingForm>();

        foreach (var chunk in ids.Chunk(500))
        {
            var marks = string.Join(",", chunk.Select(_ => "?"));
            QueryMarked($"SELECT id, vocabulary_id, surface, ruby, confidence FROM forms WHERE id IN ({marks})", chunk.Cast<object>().ToList(), row =>
            {
                var ruby = new List<Ruby>();

                foreach (var part in (OptionalText(row, 3) ?? "").Split(';'))
                {
                    var fields = part.Split(',', 3);

                    if (fields.Length == 3 && int.TryParse(fields[0], out var offset) && int.TryParse(fields[1], out var length))
                    {
                        ruby.Add(new Ruby(offset, length, fields[2]));
                    }
                }

                forms[row.GetInt32(0)] = new ReadingForm(OptionalInt(row, 1), OptionalText(row, 2) ?? "", ruby, OptionalInt(row, 4));
            });
        }

        return forms;
    }
}

/// <summary>Raw DEFLATE and unsigned LEB128 numbers, the two encodings of the pack (see tools/reading/pipeline/pack.ts).</summary>
public static class PackDecoding
{
    public static byte[] Inflate(byte[]? data)
    {
        if (data is null || data.Length == 0)
        {
            return [];
        }

        using var input = new MemoryStream(data);
        using var inflater = new DeflateStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream(data.Length * 4);
        inflater.CopyTo(output);

        return output.ToArray();
    }

    /// <summary>N, then N × (id gap, count): the profiles and postings of the pack.</summary>
    public static List<(int Id, int Count)> Counts(byte[]? compressed)
    {
        var reader = new VarintReader(Inflate(compressed));
        var total = reader.Next();
        var pairs = new List<(int, int)>(total);
        var id = 0;

        for (var index = 0; index < total; index++)
        {
            id += reader.Next();
            pairs.Add((id, reader.Next()));
        }

        return pairs;
    }
}

/// <summary>Unsigned LEB128, seven bits at a time, lowest first.</summary>
public sealed class VarintReader(byte[] bytes)
{
    private int position;

    public int Next()
    {
        var value = 0;
        var shift = 0;

        while (position < bytes.Length)
        {
            var current = bytes[position];
            position += 1;
            value |= (current & 0x7F) << shift;

            if ((current & 0x80) == 0)
            {
                break;
            }

            shift += 7;
        }

        return value;
    }
}

/// <summary>The structure blob of a text (see tools/reading/pipeline/pack.ts) and how it becomes paragraphs.</summary>
public static class PackStructure
{
    public sealed record Paragraph(int Length, bool IsHeading);

    public sealed record Token(int Start, int Length, int Form);

    public sealed record ExplicitRuby(int Start, int Length, int Confidence);

    public sealed class Decoded
    {
        public List<Paragraph> Paragraphs { get; } = [];
        public int SentenceCount { get; set; }
        public List<Token> Tokens { get; } = [];
        public List<ExplicitRuby> ExplicitRuby { get; } = [];
    }

    public static Decoded Decode(byte[] data)
    {
        var reader = new VarintReader(data);
        var decoded = new Decoded();
        reader.Next();

        var paragraphCount = reader.Next();

        for (var index = 0; index < paragraphCount; index++)
        {
            var value = reader.Next();
            decoded.Paragraphs.Add(new Paragraph(value / 2, value % 2 == 1));
        }

        decoded.SentenceCount = reader.Next();

        for (var index = 0; index < decoded.SentenceCount; index++)
        {
            reader.Next();
            reader.Next();
        }

        var end = 0;
        var tokenCount = reader.Next();

        for (var index = 0; index < tokenCount; index++)
        {
            var start = end + reader.Next();
            var length = reader.Next();
            decoded.Tokens.Add(new Token(start, length, reader.Next() - 1));
            end = start + length;
        }

        end = 0;
        var rubyCount = reader.Next();

        for (var index = 0; index < rubyCount; index++)
        {
            var start = end + reader.Next();
            var length = reader.Next();
            decoded.ExplicitRuby.Add(new ExplicitRuby(start, length, reader.Next()));
            end = start + length;
        }

        return decoded;
    }

    /// <summary>
    /// Splits the body into paragraphs of pieces. A piece is a word, except that words under one furigana
    /// of their own (a number compound, or a reading the source gives over two words) are joined, so that
    /// the reading sits over all of them. Offsets are UTF-16 units, as .NET strings count them.
    /// </summary>
    public static List<ReadingParagraph> BuildParagraphs(string units, Decoded decoded, IReadOnlyList<string> explicitReadings, IReadOnlyDictionary<int, ReadingForm> forms)
    {
        string Text(int start, int length)
        {
            var end = Math.Min(units.Length, start + length);

            return start < end ? units[start..end] : "";
        }

        var paragraphs = new List<ReadingParagraph>();
        var tokens = decoded.Tokens;
        var explicitRuby = decoded.ExplicitRuby;
        var tokenIndex = 0;
        var rubyIndex = 0;
        var paragraphStart = 0;
        var pieceNumber = 0;

        for (var paragraphNumber = 0; paragraphNumber < decoded.Paragraphs.Count; paragraphNumber++)
        {
            var paragraph = decoded.Paragraphs[paragraphNumber];
            var paragraphEnd = paragraphStart + paragraph.Length;
            var pieces = new List<ReadingPiece>();
            var position = paragraphStart;

            void AddPiece(int start, int end, int? vocabularyId, IReadOnlyList<Ruby> ruby)
            {
                if (end <= start)
                {
                    return;
                }

                var pieceText = Text(start, end - start);
                pieces.Add(new ReadingPiece(pieceNumber, pieceText, ruby, vocabularyId, ReaderProfile.KanjiIn(pieceText)));
                pieceNumber += 1;
            }

            int? VocabularyOf(int form) => form >= 0 && forms.TryGetValue(form, out var found) ? found.VocabularyId : null;

            while (tokenIndex < tokens.Count && tokens[tokenIndex].Start < paragraphEnd)
            {
                var token = tokens[tokenIndex];

                if (token.Start > position)
                {
                    AddPiece(position, token.Start, null, []);
                }

                while (rubyIndex < explicitRuby.Count && explicitRuby[rubyIndex].Start + explicitRuby[rubyIndex].Length <= token.Start)
                {
                    rubyIndex += 1;
                }

                var pieceEnd = token.Start + token.Length;
                var pieceVocabulary = VocabularyOf(token.Form);
                var ruby = new List<Ruby>();
                var lastToken = tokenIndex;
                var explicitIndex = rubyIndex;

                // Furigana of its own over this word: take in every word it covers.
                while (explicitIndex < explicitRuby.Count && explicitRuby[explicitIndex].Start < pieceEnd)
                {
                    var annotation = explicitRuby[explicitIndex];
                    pieceEnd = Math.Max(pieceEnd, annotation.Start + annotation.Length);

                    while (lastToken + 1 < tokens.Count && tokens[lastToken + 1].Start < pieceEnd)
                    {
                        lastToken += 1;
                        pieceEnd = Math.Max(pieceEnd, tokens[lastToken].Start + tokens[lastToken].Length);
                        pieceVocabulary ??= VocabularyOf(tokens[lastToken].Form);
                    }

                    var reading = explicitIndex < explicitReadings.Count ? explicitReadings[explicitIndex] : "";
                    ruby.Add(new Ruby(annotation.Start - token.Start, annotation.Length, reading, annotation.Confidence == 0));
                    explicitIndex += 1;
                }

                if (ruby.Count == 0 && token.Form >= 0 && forms.TryGetValue(token.Form, out var form))
                {
                    ruby = form.Ruby.ToList();
                }

                AddPiece(token.Start, Math.Min(pieceEnd, paragraphEnd), pieceVocabulary, ruby);
                position = Math.Min(pieceEnd, paragraphEnd);
                tokenIndex = lastToken + 1;
                rubyIndex = explicitIndex;
            }

            if (position < paragraphEnd)
            {
                AddPiece(position, paragraphEnd, null, []);
            }

            paragraphs.Add(new ReadingParagraph(paragraphNumber, paragraph.IsHeading, pieces));
            paragraphStart = paragraphEnd + 1;
        }

        return paragraphs;
    }
}
