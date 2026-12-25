namespace Akarui.Shared.Protocol;

// The deck library (see engine/interface/commands/decks.ts and the deck commands in spec/ENGINE-PROTOCOL.md).
// A deck is only a list of characters: their progress is the same wherever they appear.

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
    /// <summary>The next new kanji of the learning plan is in this lesson.</summary>
    bool IsNext = false)
{
    public bool IsInStudy => Count > 0 && StudyCount == Count;
}

/// <summary>One JLPT level (or Advanced) of the library, with its decks.</summary>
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
    IReadOnlyList<DeckSummary>? Results = null);

/// <summary>A kanji of a deck: what its tile shows.</summary>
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
    string Description = "",
    bool IsCustom = false,
    /// <summary>Common words that use its kanji.</summary>
    IReadOnlyList<WordPresentation>? Words = null,
    /// <summary>What the stars under each kanji stand for.</summary>
    string StarsExplanation = "")
{
    public bool IsInStudy => Count > 0 && StudyCount == Count;

    /// <summary>Some of its kanji are being learned or learned, so some of them have an outline.</summary>
    public bool HasStartedKanji => LearnedCount + LearningCount > 0;
}
