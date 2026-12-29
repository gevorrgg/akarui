using System.Text;

namespace Akarui.Shared.Reading;

/// <summary>
/// AKARUI's reading levels, the same numbers as kanji levels with 6 for kana only. These are AKARUI's
/// estimates (or the level a text was written for), never an official JLPT classification.
/// </summary>
public enum ReadingLevel
{
    Beginner,
    N5,
    N4,
    N3,
    N2,
    N1,
    Advanced,
}

public static class ReadingLevels
{
    public static readonly IReadOnlyList<ReadingLevel> All = Enum.GetValues<ReadingLevel>();

    /// <summary>The number the pack stores: 6 for kana only, 5 to 1 for N5 to N1, 0 for beyond.</summary>
    public static int Raw(this ReadingLevel level) => 6 - (int)level;

    /// <summary>0 for the easiest, 6 for the hardest: for distances and ordering.</summary>
    public static int Step(this ReadingLevel level) => (int)level;

    public static string Label(this ReadingLevel level) => level.ToString();

    public static ReadingLevel? FromRaw(long? raw) => raw is >= 0 and <= 6 ? (ReadingLevel)(6 - (int)raw.Value) : null;

    public static ReadingLevel FromStep(int step) => (ReadingLevel)Math.Clamp(step, 0, All.Count - 1);
}

/// <summary>One text in a list: everything shown without opening it.</summary>
public sealed record ReadingTextSummary(
    int Id,
    string Uid,
    string Title,
    string? Subtitle,
    string? TitleEnglish,
    string Author,
    string Origin,
    ReadingLevel Level,
    ReadingLevel? AssignedLevel,
    double Difficulty,
    int Characters,
    int ReadingMinutes,
    int UniqueKanji,
    string? PrimaryCategory,
    string Excerpt,
    ReadingLevel? HiraganaLevel = null)
{
    /// <summary>The source level and kanji counts stay intact even when a reading is projected.</summary>
    public bool IsHiraganaMode => HiraganaLevel is not null;
}

/// <summary>Which writing a text may use: any, hiragana alone, or hiragana and katakana without kanji.</summary>
public enum ReadingScript
{
    Any,
    Hiragana,
    Kana,
}

public static class ReadingScripts
{
    public static string Raw(this ReadingScript script) => script.ToString().ToLowerInvariant();

    public static string Label(this ReadingScript script) => script switch
    {
        ReadingScript.Hiragana => "Hiragana Only",
        ReadingScript.Kana => "Hiragana and Katakana",
        _ => "Any Script",
    };

    public static string? Condition(this ReadingScript script) => script switch
    {
        ReadingScript.Hiragana => "script = 'hiragana'",
        ReadingScript.Kana => "script IN ('hiragana', 'kana')",
        _ => null,
    };

    public static ReadingScript FromRaw(string? raw) => raw switch
    {
        "hiragana" => ReadingScript.Hiragana,
        "kana" => ReadingScript.Kana,
        _ => ReadingScript.Any,
    };
}

/// <summary>What the library list shows: a search, a level, a category, a script.</summary>
public sealed record ReadingFilter(string Search = "", ReadingLevel? Level = null, string? Category = null, ReadingScript Script = ReadingScript.Any);

public sealed record ReadingCategory(string Id, string Name, int TextCount);

/// <summary>Where a text comes from and under which terms, as the pack records it.</summary>
public sealed record ReadingProvenance(
    string SourceName,
    string SourceUrl,
    string TextUrl,
    string Licence,
    string Attribution,
    string Origin,
    IReadOnlyDictionary<string, string> Publication,
    IReadOnlyList<string> ProcessingNotes,
    string ImportedAt,
    string DifficultyNote);

/// <summary>Furigana over part of a piece: offsets in UTF-16 units within the piece.</summary>
public sealed record Ruby(int Offset, int Length, string Reading, bool IsFromSource = false);

/// <summary>A word as it is written in one place, with its own furigana.</summary>
public sealed record ReadingForm(
    int? VocabularyId, string Surface, IReadOnlyList<Ruby> Ruby, int? Confidence,
    string? Pronunciation = null, string? Romaji = null, string? Meaning = null);

public sealed record ReadingVocabulary(
    int Id,
    string Lemma,
    string? Reading,
    string PartOfSpeech,
    string? Gloss,
    bool IsAkaruiWord,
    bool IsCommon,
    IReadOnlyList<string> Kanji);

/// <summary>One piece of a paragraph as the reader draws it: a word (or punctuation) and its furigana.</summary>
public sealed record ReadingPiece(
    int Id, string Text, IReadOnlyList<Ruby> Ruby, int? VocabularyId, IReadOnlyList<string> Kanji,
    int Start, string? Pronunciation, string? Romaji, string? Meaning, string? OriginalText = null)
{
    /// <summary>The displayed form can be much longer than the original spelling in the pack.</summary>
    public ReadingRange Range => new(Start, Start + (OriginalText ?? Text).Length);
    public string Speech => string.IsNullOrWhiteSpace(Pronunciation) ? Text : Pronunciation;
    public bool IsWord => VocabularyId is not null || Kanji.Count > 0 || Pronunciation is not null || Meaning is not null || Text.Any(char.IsLetterOrDigit);
}

public sealed record ReadingParagraph(int Id, bool IsHeading, IReadOnlyList<ReadingPiece> Pieces)
{
    public bool IsBlank => Pieces.Count == 0;
}

/// <summary>An opened text: its paragraphs in pieces, ready to draw.</summary>
public sealed record ReadingDocument(
    ReadingTextSummary Summary,
    IReadOnlyList<ReadingParagraph> Paragraphs,
    int SentenceCount,
    ReadingProvenance Provenance,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> Categories,
    string? Translation,
    ReadingPassages Passages);

/// <summary>What the learner knows, from the engine (reading.profile).</summary>
public sealed class ReaderProfile(IReadOnlyDictionary<string, double> strengths, double strongStrength, IReadOnlyList<string>? knownWords = null)
{
    public static readonly ReaderProfile Empty = new(new Dictionary<string, double>(), 0.8);

    private int? strongKanjiCount;

    public IReadOnlyDictionary<string, double> Strengths { get; } = strengths;
    public double StrongStrength { get; } = strongStrength;
    public IReadOnlySet<string> KnownWords { get; } = new HashSet<string>(knownWords ?? [], StringComparer.Ordinal);

    public bool IsStrong(string symbol) => Strengths.TryGetValue(symbol, out var strength) && strength >= StrongStrength;

    /// <summary>1 for a learned kanji, a share of that while it is being learned, 0 for one never met.</summary>
    public double Familiarity(string symbol)
    {
        if (!Strengths.TryGetValue(symbol, out var strength))
        {
            return 0;
        }

        return strength >= StrongStrength ? 1 : 0.4 + 0.6 * strength / StrongStrength;
    }

    public int StrongKanjiCount => strongKanjiCount ??= Strengths.Count(entry =>
        entry.Value >= StrongStrength && IsKanji(char.ConvertToUtf32(entry.Key, 0)));

    public static bool IsKanji(int codePoint) =>
        codePoint is >= 0x4E00 and <= 0x9FFF or >= 0x3400 and <= 0x4DBF or >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x3134F;

    /// <summary>The distinct kanji of a text, in order.</summary>
    public static IReadOnlyList<string> KanjiIn(string text)
    {
        var found = new List<string>();
        var seen = new HashSet<string>();

        foreach (var rune in text.EnumerateRunes())
        {
            if (IsKanji(rune.Value))
            {
                var symbol = rune.ToString();

                if (seen.Add(symbol))
                {
                    found.Add(symbol);
                }
            }
        }

        return found;
    }

    /// <summary>Katakana to hiragana, as readings are stored.</summary>
    public static string ToHiragana(string text)
    {
        var builder = new StringBuilder(text.Length);

        foreach (var character in text)
        {
            builder.Append(character is >= '\u30A1' and <= '\u30F6' ? (char)(character - 0x60) : character);
        }

        return builder.ToString();
    }
}
