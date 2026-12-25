namespace Akarui.Shared.Protocol;

/// <summary>The lines Linux and Windows show about a deck, worded once so both say the same.</summary>
public static class DeckWording
{
    /// <summary>"1 kanji" or "80 kanji".</summary>
    public static string KanjiCount(int count) => count == 1 ? "1 kanji" : $"{count} kanji";

    /// <summary>
    /// The line under a deck in the library: whether it comes next, its level (in search results, where levels are mixed),
    /// its size, then why search found it or else its description.
    /// </summary>
    public static string RowDetail(DeckSummary deck, bool showsLevel)
    {
        var details = new List<string>();

        if (deck.IsNext)
        {
            details.Add("Up next");
        }

        if (showsLevel && deck.LevelName.Length > 0)
        {
            details.Add(deck.LevelName);
        }

        details.Add(KanjiCount(deck.Count));

        if (deck.Matches.Length > 0)
        {
            details.Add(deck.Matches);
        }
        else if (deck.Description.Length > 0)
        {
            details.Add(deck.Description);
        }

        return string.Join(" · ", details);
    }

    /// <summary>"80 kanji · 12 learned · 5 learning · 63 not started".</summary>
    public static string Progress(DeckDetail deck)
    {
        var notStartedCount = deck.Count - deck.LearnedCount - deck.LearningCount;

        return $"{KanjiCount(deck.Count)} · {deck.LearnedCount} learned · {deck.LearningCount} learning · {notStartedCount} not started";
    }
}
