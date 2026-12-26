namespace Akarui.Shared.Protocol;

// The deck library (see engine/interface/commands/decks.ts and the deck commands in spec/ENGINE-PROTOCOL.md).
// A deck is only a list of characters: their progress is the same wherever they appear.

/// <summary>The heading, example and explanation for the lesson editor of one script.</summary>
public sealed record DeckEditorFields(string Label, string Placeholder, string Hint);

/// <summary>A deck in the library or among search results.</summary>
public sealed record DeckSummary(
    string Id,
    string Name,
    int Count,
    int LearnedCount,
    int LearningCount,
    /// <summary>How many of its kanji are in the study list ("My list").</summary>
    int StudyCount,
    string Description = "",
    bool IsCustom = false,
    /// <summary>"JLPT N4", or "My lesson".</summary>
    string LevelName = "",
    string Preview = "",
    /// <summary>In search results: the kanji whose meaning matched.</summary>
    string Matches = "",
    /// <summary>The next new character of the learning plan is in this lesson.</summary>
    bool IsNext = false,
    bool IsKana = false,
    string? CountText = null,
    string Script = "kanji",
    string State = "new",
    int DueCount = 0,
    string ActionLabel = "",
    IReadOnlyList<string>? DifficultSymbols = null)
{
    public bool IsInStudy => !IsKana && Count > 0 && StudyCount == Count;

    /// <summary>The engine already fits a kana preview to the row, keeping combined sounds intact.</summary>
    public string RowPreview => IsKana ? Preview : string.Concat(Preview.EnumerateRunes().Take(3).Select(rune => rune.ToString()));
}

/// <summary>One kanji level or kana group of the library, with its lessons.</summary>
public sealed record DeckLevel(
    int Level,
    string Name,
    IReadOnlyList<DeckSummary> Decks,
    string Description = "",
    /// <summary>Learned, as Cards counts it, of the level's kanji, each once.</summary>
    int? LearnedCount = null,
    int? TotalCount = null);

/// <summary>The answer to decks: the library, or, after a search, what matched.</summary>
public sealed record DeckLibrary(
    string Search = "",
    IReadOnlyList<DeckLevel>? Levels = null,
    IReadOnlyList<DeckSummary>? Custom = null,
    IReadOnlyList<DeckSummary>? Results = null,
    bool IsKana = false,
    string Script = "kanji",
    DeckEditorFields? Editor = null)
{
    /// <summary>Open kana at the next row's group without using or replacing the saved JLPT level.</summary>
    public int InitialLevel(int savedKanjiLevel)
    {
        if (!IsKana)
        {
            return savedKanjiLevel;
        }

        var nextGroup = Levels?.FirstOrDefault(group => group.Decks.Any(deck => deck.IsNext));

        return nextGroup?.Level ?? Levels?.FirstOrDefault()?.Level ?? 0;
    }
}

/// <summary>One tile per character, including each combined kana sound.</summary>
public sealed record DeckKanji(
    string Symbol,
    /// <summary>"new", "learning" or "learned", as Cards counts them (learned is Strong there).</summary>
    string State,
    string Meaning = "",
    string KunReading = "",
    string OnReading = "",
    int StarCount = 0,
    int MostStars = 0);

/// <summary>The answer to deck and to the commands that change one.</summary>
public sealed record DeckDetail(
    string Id,
    string Name,
    int Count,
    int LearnedCount,
    int LearningCount,
    int StudyCount,
    IReadOnlyList<DeckKanji> Kanji,
    string Script,
    DeckEditorFields Editor,
    string Description = "",
    bool IsCustom = false,
    /// <summary>Common words that use its kanji.</summary>
    IReadOnlyList<WordPresentation>? Words = null,
    /// <summary>What the stars under each kanji stand for.</summary>
    string StarsExplanation = "",
    bool IsKana = false,
    string? CountText = null,
    IReadOnlyList<int>? KanaRowLengths = null,
    string State = "new",
    int DueCount = 0,
    string ActionLabel = "",
    IReadOnlyList<string>? DifficultSymbols = null)
{
    public bool IsInStudy => !IsKana && Count > 0 && StudyCount == Count;

    /// <summary>Pass complete sounds to session.start; splitting a text would turn きゃ into two cards.</summary>
    public IReadOnlyList<string> LessonSymbols => Kanji.Select(character => character.Symbol).ToList();

    /// <summary>Separate kana sounds when editing or removing a tile; keep a combined sound intact.</summary>
    public string EditorText(string? excluding = null) =>
        string.Join(IsKana ? " " : "", LessonSymbols.Where(symbol => symbol != excluding));

    /// <summary>Wrap each row of a kana family independently. Kanji still flow as one list.</summary>
    public IEnumerable<IEnumerable<DeckKanji>> TileRows()
    {
        if (KanaRowLengths is not { Count: > 0 } lengths || lengths.Sum() != Kanji.Count)
        {
            yield return Kanji;
            yield break;
        }

        var start = 0;

        foreach (var length in lengths)
        {
            yield return Kanji.Skip(start).Take(length);
            start += length;
        }
    }

    /// <summary>Some of its kanji are being learned or learned, so some of them have an outline.</summary>
    public bool HasStartedKanji => LearnedCount + LearningCount > 0;
}
