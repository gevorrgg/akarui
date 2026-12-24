namespace Akarui.Shared.Reading;

/// <summary>The learner's choices for Quick Reading. Nothing chosen means any topic, and a difficulty and length that suit the learner.</summary>
public sealed record QuickReadingSettings(
    string? Category = null,
    ReadingLevel? Level = null,
    QuickReadingLength Length = QuickReadingLength.Automatic,
    /// <summary>Never widened: a learner who asks for kana only gets kana only.</summary>
    ReadingScript Script = ReadingScript.Any);

public enum QuickReadingLength
{
    Automatic,
    Short,
    Medium,
    Long,
}

public static class QuickReadingLengths
{
    public static string Raw(this QuickReadingLength length) => length.ToString().ToLowerInvariant();

    public static string Label(this QuickReadingLength length) => length switch
    {
        QuickReadingLength.Short => "Short (up to 5 min)",
        QuickReadingLength.Medium => "Medium (5–15 min)",
        QuickReadingLength.Long => "Long (15–45 min)",
        _ => "Automatic",
    };

    public static (int First, int Last) Minutes(this QuickReadingLength length, ReadingLevel level) => length switch
    {
        QuickReadingLength.Short => (1, 5),
        QuickReadingLength.Medium => (5, 15),
        QuickReadingLength.Long => (15, 45),
        _ => level switch
        {
            ReadingLevel.Beginner or ReadingLevel.N5 => (1, 4),
            ReadingLevel.N4 => (1, 7),
            ReadingLevel.N3 => (2, 12),
            ReadingLevel.N2 => (3, 18),
            _ => (5, 25),
        },
    };

    public static QuickReadingLength FromRaw(string? raw) =>
        Enum.GetValues<QuickReadingLength>().FirstOrDefault(length => length.Raw() == raw, QuickReadingLength.Automatic);
}

public sealed record QuickReadingChoice(
    ReadingTextSummary Text,
    ReadingLevel TargetLevel,
    /// <summary>Kanji occurrences the learner knows, weighted by how well they know them.</summary>
    double KnownKanjiShare,
    IReadOnlyList<string> NewKanji,
    double KnownWordShare,
    bool IsHarderThanWanted,
    /// <summary>Why this text, in a sentence or two.</summary>
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Relaxed);

/// <summary>
/// Quick Reading: picks the best text of the library for this learner, now. It is deterministic: the
/// same library, progress, history and choices always give the same text, and nothing is generated.
/// The same rules as the Mac and iPhone (apps/apple/Sources/Reading/QuickReading.swift):
///
/// 1. The learner's level comes from how many kanji are strong in Cards (JLPT-sized steps).
/// 2. Candidates: texts of the wanted level and the one easier, of a fitting length and topic, nearest
///    the target difficulty; when too few, the length, then the topic, then the level widen.
/// 3. Each candidate is scored: known kanji 45%, known words 25%, level 15%, length 10%, topic 5%, and
///    less for texts already finished (much less) or opened (a little).
/// 4. The best score wins; ties go to the lower id (the easier text).
/// </summary>
public static class QuickReading
{
    private const double IdealKanjiShare = 0.95;
    private const double IdealWordShare = 0.9;
    private const int CandidateCount = 300;
    private const int EnoughCandidates = 12;

    /// <summary>JLPT-sized steps of strong kanji: about 100 for N5, 300 for N4, 650 for N3, 1,000 for N2, 2,000 for N1.</summary>
    public static ReadingLevel LearnerLevel(int strongKanji) => strongKanji switch
    {
        < 20 => ReadingLevel.Beginner,
        < 100 => ReadingLevel.N5,
        < 300 => ReadingLevel.N4,
        < 650 => ReadingLevel.N3,
        < 1000 => ReadingLevel.N2,
        < 2000 => ReadingLevel.N1,
        _ => ReadingLevel.Advanced,
    };

    /// <summary>The middle of AKARUI's difficulty band for each level (tools/reading/pipeline/difficulty.ts).</summary>
    public static double TargetDifficulty(ReadingLevel level) => level switch
    {
        ReadingLevel.Beginner => 6,
        ReadingLevel.N5 => 18,
        ReadingLevel.N4 => 28,
        ReadingLevel.N3 => 37,
        ReadingLevel.N2 => 47,
        ReadingLevel.N1 => 57,
        _ => 67,
    };

    private sealed record Attempt(HashSet<ReadingLevel> Levels, (int First, int Last)? Minutes, string? Category, IReadOnlyList<string> Relaxed);

    public static async Task<QuickReadingChoice?> ChooseAsync(
        ReadingLibrary library,
        ReaderProfile profile,
        IReadOnlyList<ReadingHistory.Entry> history,
        QuickReadingSettings settings,
        IReadOnlySet<int> skipped)
    {
        var learnerLevel = LearnerLevel(profile.StrongKanjiCount);
        var target = settings.Level ?? learnerLevel;
        var historyByUid = history.GroupBy(entry => entry.Uid).ToDictionary(group => group.Key, group => group.First());

        // Widen step by step until there are enough texts to choose from.
        var easier = ReadingLevels.FromStep(target.Step() - 1);
        var harder = ReadingLevels.FromStep(target.Step() + 1);
        var wantedMinutes = settings.Length.Minutes(target);
        var allLevels = ReadingLevels.All.ToHashSet();
        Attempt[] attempts =
        [
            new([target, easier], wantedMinutes, settings.Category, []),
            new([target, easier], null, settings.Category, ["length"]),
            new([target, easier, harder], null, settings.Category, ["length", "level"]),
            new([target, easier], wantedMinutes, null, ["topic"]),
            new([target, easier, harder], null, null, ["length", "level", "topic"]),
            new(allLevels, null, null, ["length", "level", "topic"]),
        ];

        IReadOnlyList<ReadingTextSummary> candidates = [];
        IReadOnlyList<string> relaxed = [];

        foreach (var attempt in attempts)
        {
            var found = (await library.CandidatesAsync(attempt.Levels, attempt.Minutes, attempt.Category, settings.Script, TargetDifficulty(target), CandidateCount))
                .Where(text => !skipped.Contains(text.Id))
                .ToList();
            var isWidest = attempt.Levels.Count == allLevels.Count;

            if (found.Count >= EnoughCandidates || (isWidest && found.Count > 0))
            {
                candidates = found;
                relaxed = attempt.Relaxed;

                break;
            }

            if (found.Count > 0 && candidates.Count == 0)
            {
                candidates = found;
                relaxed = attempt.Relaxed;
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var profiles = await library.ProfilesAsync(candidates.Select(text => text.Id).ToList(), withVocabulary: true);
        var words = await library.VocabularyFactsTableAsync();
        var likedCategories = await RecentlyFinishedCategoriesAsync(history, library);
        var minutes = settings.Length.Minutes(target);

        var bestScore = double.NegativeInfinity;
        QuickReadingChoice? best = null;

        foreach (var text in candidates)
        {
            if (!profiles.TryGetValue(text.Id, out var textProfile))
            {
                continue;
            }

            var (kanjiShare, newKanji) = KanjiShare(textProfile, profile);
            var wordShare = KnownWordShare(textProfile, words, profile);
            var kanjiFit = Fit(kanjiShare, IdealKanjiShare);
            var wordFit = Fit(wordShare, IdealWordShare);
            var levelFit = Math.Max(0, 1 - Math.Abs(text.Level.Step() - target.Step()) * 0.35) - (text.Level.Step() > target.Step() ? 0.1 : 0);
            var isInLength = text.ReadingMinutes >= minutes.First && text.ReadingMinutes <= minutes.Last;
            var lengthFit = isInLength ? 1 : Math.Max(0, 1 - (double)Distance(text.ReadingMinutes, minutes) / Math.Max(5, minutes.Last));
            var topicFit = text.PrimaryCategory is not null && likedCategories.Contains(text.PrimaryCategory) ? 1 : 0;
            var score = 0.45 * kanjiFit + 0.25 * wordFit + 0.15 * levelFit + 0.10 * lengthFit + 0.05 * topicFit;

            if (historyByUid.TryGetValue(text.Uid, out var entry))
            {
                score -= entry.FinishedAt is not null ? 0.6 : 0.15;
            }

            var isBetter = best is null || score > bestScore + 1e-9 || (Math.Abs(score - bestScore) <= 1e-9 && text.Id < best.Text.Id);

            if (isBetter)
            {
                var isHarder = kanjiShare < IdealKanjiShare - 0.12 || text.Level.Step() > target.Step() || wordShare < IdealWordShare - 0.15;
                bestScore = score;
                best = new QuickReadingChoice(
                    Text: text,
                    TargetLevel: target,
                    KnownKanjiShare: kanjiShare,
                    NewKanji: newKanji,
                    KnownWordShare: wordShare,
                    IsHarderThanWanted: isHarder,
                    Reasons: Reasons(text, target, settings.Level is null, kanjiShare, newKanji, wordShare, learnerLevel),
                    Relaxed: relaxed);
            }
        }

        return best;
    }

    /// <summary>1 at the ideal; a text easier than ideal loses a little, a harder one loses quickly.</summary>
    private static double Fit(double share, double ideal) =>
        share >= ideal ? 1 - (share - ideal) * 0.5 : Math.Max(0, 1 - (ideal - share) * 3);

    private static int Distance(int value, (int First, int Last) range) =>
        value < range.First ? range.First - value : Math.Max(0, value - range.Last);

    /// <summary>
    /// The kanji occurrences the learner knows, weighted by familiarity; a text without kanji is all
    /// known. Also the kanji the learner has not met, commonest in the text first.
    /// </summary>
    public static (double Share, IReadOnlyList<string> NewKanji) KanjiShare(ReadingLibrary.TextProfile textProfile, ReaderProfile profile)
    {
        var total = textProfile.Kanji.Sum(kanji => kanji.Count);

        if (total == 0)
        {
            return (1, []);
        }

        var known = textProfile.Kanji.Sum(kanji => kanji.Count * profile.Familiarity(kanji.Symbol));
        var newKanji = textProfile.Kanji
            .Where(kanji => !profile.Strengths.ContainsKey(kanji.Symbol))
            .OrderByDescending(kanji => kanji.Count)
            .Select(kanji => kanji.Symbol)
            .ToList();

        return (known / total, newKanji);
    }

    /// <summary>
    /// Content words the learner can be expected to know: an AKARUI word whose kanji they know, a
    /// common word whose kanji they know, or a common word in kana. Particles and endings do not count.
    /// </summary>
    private static double KnownWordShare(ReadingLibrary.TextProfile textProfile, IReadOnlyDictionary<int, ReadingLibrary.VocabularyFacts> words, ReaderProfile profile)
    {
        var total = 0;
        var known = 0.0;

        foreach (var (id, count) in textProfile.Vocabulary)
        {
            if (!words.TryGetValue(id, out var word))
            {
                continue;
            }

            total += count;
            var kanjiKnown = word.Kanji.Count == 0 ? 1 : word.Kanji.Min(profile.Familiarity);
            var isExpected = word.IsAkaruiWord || word.IsCommon;
            var isKanaWord = word.IsKanaOnly && word.IsCommon;
            known += count * (isKanaWord ? 1 : isExpected ? kanjiKnown : kanjiKnown * 0.5);
        }

        return total > 0 ? known / total : 1;
    }

    private static async Task<HashSet<string>> RecentlyFinishedCategoriesAsync(IReadOnlyList<ReadingHistory.Entry> history, ReadingLibrary library)
    {
        var categories = new HashSet<string>();

        foreach (var entry in history.Where(entry => entry.FinishedAt is not null).Take(10))
        {
            if (await library.SummaryAsync(entry.Uid) is ReadingTextSummary summary)
            {
                categories.UnionWith(await library.CategoriesOfTextAsync(summary.Id));
            }
        }

        return categories;
    }

    private static List<string> Reasons(
        ReadingTextSummary text,
        ReadingLevel target,
        bool isAutomatic,
        double kanjiShare,
        IReadOnlyList<string> newKanji,
        double wordShare,
        ReadingLevel learnerLevel)
    {
        var reasons = new List<string>();
        var percent = (int)Math.Round(kanjiShare * 100, MidpointRounding.AwayFromZero);

        if (text.UniqueKanji == 0)
        {
            reasons.Add("Written in kana only.");
        }
        else
        {
            reasons.Add($"You know about {percent}% of its kanji" + (newKanji.Count == 0 ? "." : $"; {newKanji.Count} are new to you."));
        }

        reasons.Add($"About {(int)Math.Round(wordShare * 100, MidpointRounding.AwayFromZero)}% of its words should be familiar.");
        reasons.Add(isAutomatic
            ? $"Chosen for your level ({learnerLevel.Label()}, from the kanji you know)."
            : $"At the level you chose ({target.Label()}).");

        return reasons;
    }
}
