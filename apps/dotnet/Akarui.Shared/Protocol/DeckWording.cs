namespace Akarui.Shared.Protocol;

/// <summary>The lines Linux and Windows show about a deck, worded once so both say the same.</summary>
public static class DeckWording
{
    public static string SearchPlaceholder(DeckLibrary library) =>
        library.IsPath ? "Search the whole path" :
        library.Script == "words" ? "Topics, words, readings or meanings" :
        library.IsKana ? "Lesson names, kana or romaji" : "Names, topics, meanings or kanji";

    public static string EmptySearch(DeckLibrary library) =>
        library.IsPath ? "Searched every section, including closed ones." :
        library.Script == "words" ? "Searched in topics, lesson names, words, readings and meanings." :
        library.IsKana ? "Searched in lesson names, kana and romaji." : "Searched in lesson names, topics and related words, and in what each kanji means.";

    public static string EmptyLesson(DeckDetail detail)
    {
        var script = detail.Editor.Label.ToLowerInvariant();

        return $"No {script} yet. Add {script} to this lesson with Edit Lesson.";
    }

    public static string DeleteExplanation(DeckDetail detail) =>
        $"The {detail.Editor.Label.ToLowerInvariant()} and your progress with them stay.";

    /// <summary>"1 kanji" or "80 kanji".</summary>
    public static string KanjiCount(int count) => count == 1 ? "1 kanji" : $"{count} kanji";

    /// <summary>
    /// The line under a deck in the library: whether it comes next, its level (in search results, where levels are mixed),
    /// its size, then why search found it or else its description.
    /// </summary>
    public static string RowDetail(DeckSummary deck, bool showsLevel)
    {
        var details = new List<string>();

        details.Add(deck.IsCurrent ? "Current lesson" : deck.IsMarkedKnown ? "Marked as known"
            : StateText(deck.IsNext ? "next" : deck.State));
        if (deck.DueCount > 0)
        {
            details.Add($"{deck.DueCount} due");
        }

        if (deck.LearnedCount > 0 && deck.Count > deck.LearnedCount)
        {
            details.Add($"{deck.Count - deck.LearnedCount} left");
        }

        if (showsLevel && deck.LevelName.Length > 0)
        {
            details.Add(deck.LevelName);
        }

        details.Add(deck.CountText ?? KanjiCount(deck.Count));

        if (!deck.IsWords && deck.Matches.Length > 0)
        {
            details.Add(deck.Matches);
        }
        else if (deck.Description.Length > 0)
        {
            details.Add(deck.Description);
        }

        return string.Join(" · ", details);
    }

    private static string StateText(string state) => state switch
    {
        "next" => "Up next",
        "learning" => "In progress",
        "complete" => "Completed",
        "review" => "Review",
        _ => "Not started",
    };

    /// <summary>The size and breakdown of a lesson, including any outstanding reviews.</summary>
    public static string Progress(DeckDetail deck)
    {
        var notStartedCount = deck.Count - deck.LearnedCount - deck.LearningCount;

        var due = deck.DueCount > 0 ? $" · {deck.DueCount} due" : "";

        return $"{deck.CountText ?? KanjiCount(deck.Count)} · {(deck.IsMarkedKnown ? "Marked as known" : StateText(deck.State))}{due} · {deck.LearnedCount} learned · {deck.LearningCount} learning · {notStartedCount} not started";
    }

    /// <summary>Kana show romaji as the meaning and have no separate kun or on reading.</summary>
    public static string TileDescription(DeckKanji character, string reading)
    {
        var stateName = character.State switch { "learned" => "learned", "learning" => "learning", _ => "not started" };
        var stars = MasteryWording.Stars(character.StarCount, character.MostStars);
        var parts = new[] { character.Symbol, character.Meaning, reading, stateName, stars };

        return string.Join(", ", parts.Where(part => part.Length > 0));
    }
}
