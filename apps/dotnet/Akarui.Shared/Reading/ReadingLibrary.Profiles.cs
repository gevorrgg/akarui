using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Akarui.Shared.Reading;

/// <summary>What each text contains, for the share of known kanji and for choosing a text in Quick Reading.</summary>
public sealed partial class ReadingLibrary
{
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

    /// <summary>The selected text only: all distinct content words, without omissions on long texts.</summary>
    public Task<IReadOnlyList<string>> StudyWordsAsync(TextProfile profile) => RunAsync<IReadOnlyList<string>>(() =>
    {
        var lemmas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var chunk in profile.Vocabulary.Chunk(400))
        {
            var marks = string.Join(",", chunk.Select(_ => "?"));
            QueryMarked($"SELECT DISTINCT lemma FROM vocabulary WHERE is_content_word = 1 AND id IN ({marks})",
                chunk.Select(entry => (object)entry.Id).ToList(), row => lemmas.Add(row.GetString(0)));
        }

        return lemmas.ToList();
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
        var projected = ProjectsHiragana(script);
        var accepted = string.Join(",", levels.Select(level => level.Raw()));
        var conditions = new List<string>
        {
            projected ? $"(estimated_level IN ({accepted}) OR display_level IN ({accepted}))" : $"estimated_level IN ({accepted})",
        };
        var values = new List<object>();

        if (minutes is var (first, last))
        {
            conditions.Add(projected ? "display_minutes BETWEEN ? AND ?" : "reading_minutes BETWEEN ? AND ?");
            values.Add(first);
            values.Add(last);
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

        var texts = new List<ReadingTextSummary>();
        var sql = $"SELECT {Columns(projected)} FROM {TextSource(projected)} WHERE {string.Join(" AND ", conditions)} ORDER BY ABS(difficulty - ?), id LIMIT ?";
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
}
