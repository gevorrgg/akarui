using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Akarui.Shared.Reading;

/// <summary>Searching the library: titles and authors first, then the words and kanji the texts contain.</summary>
public sealed partial class ReadingLibrary
{
    /// <summary>
    /// Texts that match every part of the search (parts are separated by spaces), best first: a match
    /// in the title or author first, then by how often the words or kanji occur.
    /// </summary>
    private List<int> SearchTextIds(string search, bool projected)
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

            if (projected)
            {
                QueryMarked("SELECT text_id FROM hiragana_readings WHERE title LIKE ?", [pattern], row => Add(row.GetInt32(0), 1_000_000));
            }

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
}
