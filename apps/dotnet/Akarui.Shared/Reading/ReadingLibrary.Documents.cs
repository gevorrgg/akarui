using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Akarui.Shared.Reading;

/// <summary>Opening a text: its words, its paragraphs with readings, and where it comes from.</summary>
public sealed partial class ReadingLibrary
{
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

    public Task<ReadingDocument> DocumentAsync(string uid, bool hiragana = false) => RunAsync(() =>
    {
        var projected = hiragana && hasHiraganaReadings;
        var summary = SummaryNow(uid, projected)
            ?? throw new InvalidOperationException(projected ? "No hiragana reading is available for this text." : "This text is no longer in the library.");
        byte[] body = [];
        byte[] structure = [];
        byte[] readings = [];
        string? translation = null;
        string? alignments = null;

        QueryMarked("SELECT * FROM text_content WHERE text_id = ?", [summary.Id], row =>
        {
            // The optional alignment column was appended to the original eight-column table.
            body = PackDecoding.Inflate(Blob(row, 1));
            structure = PackDecoding.Inflate(Blob(row, 3));
            readings = PackDecoding.Inflate(Blob(row, 5));
            translation = OptionalText(row, 7);
            alignments = row.FieldCount > 8 ? OptionalText(row, 8) : null;
        });

        var text = Encoding.UTF8.GetString(body);
        var readingList = Encoding.UTF8.GetString(readings).Split('\u001F');
        var decoded = PackStructure.Decode(structure);
        var forms = LoadForms(decoded.Tokens.Select(token => token.Form).Where(form => form >= 0).ToHashSet());
        var paragraphs = PackStructure.BuildParagraphs(text, decoded, readingList, forms);

        if (projected)
        {
            string? replacements = null;
            QueryMarked("SELECT projection FROM hiragana_readings WHERE text_id = ?", [summary.Id], row => replacements = OptionalText(row, 0));
            paragraphs = HiraganaPresentation.Apply(paragraphs, replacements ?? throw new InvalidOperationException("The hiragana reading is missing."));
        }

        return new ReadingDocument(
            Summary: summary,
            Paragraphs: paragraphs,
            SentenceCount: decoded.SentenceCount,
            Provenance: Provenance(summary.Id),
            Keywords: Keywords(summary.Id),
            Categories: CategoriesNow(summary.Id),
            Translation: translation,
            Passages: new ReadingPassages(text, decoded.Sentences, alignments, projected ? paragraphs : null));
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
            QueryMarked($"SELECT * FROM forms WHERE id IN ({marks})", chunk.Cast<object>().ToList(), row =>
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

                forms[row.GetInt32(0)] = new ReadingForm(
                    OptionalInt(row, 1), OptionalText(row, 2) ?? "", ruby, OptionalInt(row, 4),
                    row.FieldCount > 5 ? OptionalText(row, 5) : null,
                    row.FieldCount > 6 ? OptionalText(row, 6) : null,
                    row.FieldCount > 7 ? OptionalText(row, 7) : null);
            });
        }

        return forms;
    }
}
