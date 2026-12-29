using System.Text.Json;

namespace Akarui.Shared.Protocol;

// What the engine sends to draw cards, readings, words and strokes. See engine/interface/presentation.ts.

public sealed record ReadingPresentation(
    string Kind,
    string Label,
    string Stem,
    string Okurigana,
    string Spoken,
    string Romaji,
    bool IsRare);

public sealed record FuriganaSegment(string Text, string? Reading, bool IsTarget);

public sealed record ExampleSentence(IReadOnlyList<FuriganaSegment> Segments, string Translation);

public sealed record WordPresentation(
    string Text,
    string Reading,
    string Meaning,
    IReadOnlyList<FuriganaSegment> Segments,
    ExampleSentence? Example,
    IReadOnlyList<WordCharacter>? Kanji = null,
    MarkState? Mark = null,
    IReadOnlyList<WordSkill>? Skills = null,
    IReadOnlyList<string>? Meanings = null,
    double? Strength = null,
    bool IsIntroduced = false)
{
    /// <summary>Keep unbroken kana words within a narrow native dialog, including the reading.</summary>
    public double DisplaySize(double maximum)
    {
        var length = Math.Max(Text.EnumerateRunes().Count(), Reading.EnumerateRunes().Count() / 2);
        return Math.Clamp(265d / Math.Max(1, length), 15, maximum);
    }

    public string AllMeanings => Meanings is { Count: > 0 } ? string.Join(", ", Meanings) : Meaning;
}

public sealed record WordSkill(string Name, string State);

public sealed record WordCharacter(string Symbol, string Meaning);

public sealed record KanaPresentation(string Romaji);

public sealed record CardPresentation(
    string Symbol,
    string Script,
    string Meaning,
    IReadOnlyList<ReadingPresentation> Readings,
    bool ShowsMeaning,
    bool ShowsReadings,
    bool ShowsRomaji,
    KanaPresentation? Kana,
    IReadOnlyList<WordPresentation> Words,
    string MainSound,
    int StrokeCount,
    string Facts,
    /// <summary>Only where the card is there to be learned from, and only for some simple kanji.</summary>
    PicturePresentation? Picture = null,
    /// <summary>Only where the card is there to be learned from, and only for kanji made of simpler parts.</summary>
    KanjiBreakdown? Breakdown = null)
{
    public bool IsKanji => Script == "kanji";

    /// <summary>Kana already show their sound beside the speaker button.</summary>
    public bool ShowsSeparateMeaning => ShowsMeaning && Meaning.Length > 0 && Meaning != Kana?.Romaji;
}

/// <summary>A simpler character or radical inside a kanji. The name may be empty.</summary>
public sealed record KanjiPartName(string Symbol, string Name);

/// <summary>The simpler parts a kanji is made of, and a line that joins them, which may be empty.</summary>
public sealed record KanjiBreakdown(IReadOnlyList<KanjiPartName> Parts, string Explanation);

/// <summary>One shape of a picture, in the 109 by 109 box of KanjiVG: filled and outlined, or only a line.</summary>
public sealed record PictureShape(string Path, bool IsFilled);

/// <summary>A drawing that helps to remember a kanji: its shapes in order, then the strokes of the kanji on top.</summary>
public sealed record PicturePresentation(string Hint, IReadOnlyList<PictureShape> Shapes, IReadOnlyList<string> Strokes);

/// <summary>The stars of a character, one for each thing the learner can do with it, and what comes next.</summary>
public sealed record Mastery(int StarCount, int MostStars, string Description);

/// <summary>A point in the 109 by 109 box of KanjiVG.</summary>
public sealed record StrokePoint(double X, double Y);

public sealed record StrokePresentation(
    string Symbol,
    IReadOnlyList<string> Paths,
    IReadOnlyList<IReadOnlyList<StrokePoint>> Points,
    IReadOnlyList<StrokePoint> NumberPositions);

public sealed record QuestionResources(
    IReadOnlyDictionary<string, CardPresentation> Cards,
    IReadOnlyDictionary<string, WordPresentation> Words,
    IReadOnlyDictionary<string, StrokePresentation> Strokes,
    IReadOnlyDictionary<string, string> ComponentNames);

// Home

public sealed record ProfileSummary(string Id, string Name, string Description, bool IsBuiltIn = false);

public sealed record TodaySummary(int AnswerCount, int LearnedCount, double ActiveMilliseconds, string Text);

/// <summary>One day of the squares; a day of the first or last week of a calendar year that falls outside it is left as a gap.</summary>
public sealed record DaySquare(string Key, int Shade, int AnswerCount, string Description, bool IsOutside = false);

public sealed record ActivitySquares(
    IReadOnlyList<IReadOnlyList<DaySquare>> Weeks,
    IReadOnlyList<string> MonthLabels,
    int StreakDays,
    string StreakText);

/// <summary>The offer to mark a whole alphabet as known, with the question to confirm it.</summary>
public sealed record KanaToConfirm(string Script, string ButtonLabel, string Title, string Question, string ConfirmLabel);

/// <summary>The remaining scripts of the automatic course, as shown in Learn.</summary>
public sealed record AutomaticRoute(string Description);

public sealed record HomeState(
    string Script,
    IReadOnlyList<Choice> Scripts,
    string NextSymbol,
    int DueCount,
    int NewCount,
    string WorkText,
    ProfileSummary Profile,
    bool HasReachedLimit,
    string LimitText,
    TodaySummary Today,
    ActivitySquares Activity,
    bool HasStarted,
    KanaToConfirm? KanaToConfirm = null,
    AutomaticRoute? AutomaticRoute = null,
    string LessonName = "",
    string LessonPreview = "",
    double LessonProgress = 0,
    string SessionText = "",
    string GoalText = "",
    double GoalProgress = 0,
    string StreakText = "",
    IReadOnlyList<Practice>? QuickPractice = null,
    string? NextWordId = null,
    PracticeLibrary? QuickPracticeLibrary = null,
    bool PracticeOnly = false,
    bool CanStartSession = true)
{
    public string StartLabel => PracticeOnly ? "Extra Practice" : HasStarted ? "Continue Learning" : "Start Learning";

    public double HeroSize(double maximum) =>
        Math.Clamp(260d / Math.Max(1, NextSymbol.EnumerateRunes().Count()), 22, maximum);
}

// One character

public sealed record ReadingChoice(ReadingPresentation Reading, bool IsChosen)
{
    /// <summary>The reading as the engine stores it, with the okurigana after a dot: "た.べる".</summary>
    public string StoredForm => Reading.Okurigana == "" ? Reading.Stem : $"{Reading.Stem}.{Reading.Okurigana}";
}

public sealed record SkillPresentation(string Skill, string Name, double Strength, string NextReview, double? NextReviewAt);

public sealed record CharacterDetail(
    CardPresentation Card,
    StrokePresentation Strokes,
    IReadOnlyList<ReadingChoice> OnReadingChoices,
    IReadOnlyList<ReadingChoice> KunReadingChoices,
    IReadOnlyList<WordPresentation> Words,
    bool IsIntroduced,
    bool IsListed,
    /// <summary>Whether the learner marked it "Repeat more often".</summary>
    bool IsRepeatedOften,
    IReadOnlyList<SkillPresentation> Skills,
    string Note,
    /// <summary>Nothing before the character was met.</summary>
    Mastery? Mastery = null,
    MarkState? Mark = null);

/// <summary>A card on the page of difficult cards. MissText says how often it was missed, or nothing.</summary>
public sealed record DifficultCard(string Symbol, string Meaning, string MissText, MarkState? Mark = null);

/// <summary>The cards marked "Repeat more often", and those the learner often misses without a mark.</summary>
public sealed record RepeatsState(
    IReadOnlyList<DifficultCard> Marked,
    IReadOnlyList<DifficultCard> Suggested,
    IReadOnlyList<ConfusedPair> Confused,
    IReadOnlyList<string> PracticeSymbols);

public sealed record ConfusedPair(
    IReadOnlyList<string> Symbols, int Count, IReadOnlyList<string> Labels, IReadOnlyList<string> Sounds);

public sealed record CharacterTile(string Symbol, bool IsIntroduced, double Strength);

/// <summary>An engine-ordered row of visible tiles. A combined sound such as きゃ is one symbol.</summary>
public sealed record BrowseKanaRow(string Name, string GroupName, IReadOnlyList<string> Symbols);

public sealed record BrowseState(
    string Script,
    int Level,
    string Filter,
    string Search,
    IReadOnlyList<Choice> Levels,
    IReadOnlyList<Choice> Filters,
    string CountText,
    IReadOnlyList<CharacterTile> Tiles,
    // Learned, of every character on the level or script (or found by the search), whatever the filter.
    int? LearnedCount = null,
    int? TotalCount = null,
    // Kanji and global search results keep the ordinary, free-flowing grid.
    IReadOnlyList<BrowseKanaRow>? KanaRows = null,
    string LastExamText = "",
    bool SavedOnly = false,
    int? MatchedCount = null,
    string EmptyText = "",
    IReadOnlyList<CollectionEntry>? Entries = null)
{
    public bool IsWords => Script == "words";
    public int ResultCount => MatchedCount ?? Tiles.Count;

    /// <summary>Cards categories, also the supported material types for creating new lessons.</summary>
    public static IReadOnlyList<Choice> ScriptChoices { get; } =
    [
        new(AkaruiJson.ToElement("kanji"), "Kanji"),
        new(AkaruiJson.ToElement("hiragana"), "Hiragana"),
        new(AkaruiJson.ToElement("katakana"), "Katakana"),
        new(AkaruiJson.ToElement("words"), "Words"),
    ];
}

// Statistics

public sealed record StatisticsTotals(
    string TimeText,
    int LearnedCount,
    int StartedCount,
    int ReviewCount,
    double? Retention,
    string RetentionText,
    double? Accuracy,
    string AccuracyText);

public sealed record ChartBar(string Key, string Title, string AxisLabel, double Value, string ValueText);

public sealed record ActivityChart(
    string Metric,
    string Range,
    IReadOnlyList<ChartBar> Bars,
    double ScaleTop,
    string ScaleTopText,
    string TotalText,
    string Caption,
    /// <summary>The last day the bars reach ("2026-12-23"), and whether that is today.</summary>
    string? EndKey = null,
    bool? IsLatest = null);

public sealed record LevelProgress(string Name, int LearnedCount, int StartedCount, int TotalCount);

public sealed record ForecastDay(string Label, int Count);

public sealed record SkillStrength(string Skill, string Name, double Strength, string QuickId = "");

public sealed record DifficultCharacter(string Symbol, int MissCount, string WeakestSkill);

public sealed record TrapCount(string Trap, string Name, string Advice, int Count);

public sealed record StatisticsState(
    StatisticsTotals Totals,
    ActivitySquares Activity,
    ActivityChart Chart,
    IReadOnlyList<LevelProgress> Levels,
    IReadOnlyList<ForecastDay> Forecast,
    IReadOnlyList<SkillStrength> Skills,
    IReadOnlyList<DifficultCharacter> DifficultCharacters,
    IReadOnlyList<TrapCount> Traps,
    StatisticsCoverage? Coverage = null,
    /// <summary>The years with any study in them and this year, newest first: what the squares can show.</summary>
    IReadOnlyList<int>? ActivityYears = null,
    string StreakText = "",
    int KnownWordCount = 0,
    IReadOnlyList<ExamRecord>? ExamHistory = null);

/// <summary>How much of what AKARUI teaches is learned: characters, and words with every character learned.</summary>
public sealed record StatisticsCoverage(int LearnedCharacterCount, int CharacterCount, int ReadableWordCount, int WordCount);

// Settings, session types and data

public sealed record SettingControl(
    string Type,
    IReadOnlyList<Choice>? Choices,
    bool? AtLeastOne,
    double? Minimum,
    double? Maximum,
    double? Step,
    string? Format,
    double? Recommended = null);

public sealed record SettingDescription(string Group, string Key, string Title, string Description, SettingControl Control);

/// <summary>A group of settings; its scope is "application" (the Settings page) or "learning" (every session, on the Exercises page).</summary>
public sealed record SettingsSection(string Id, string Title, string Explanation, IReadOnlyList<SettingDescription> Settings, string Scope = "learning")
{
    public bool IsForLearning => Scope == "learning";
}

public sealed record SettingsState(Settings Values, IReadOnlyList<SettingsSection> Sections);

/// <summary>One snapshot for all dynamically generated controls, including settings not in the app's typed subset.</summary>
public sealed record SettingsForm(JsonElement Values, IReadOnlyList<SettingsSection> Sections);

public sealed record SettingsValues(Settings Values);

public sealed record ProfilesState(string ActiveProfileId, IReadOnlyList<ProfileSummary> Profiles);

public sealed record ExerciseInfo(
    string Id,
    string Name,
    string Category,
    string CategoryName,
    string Description,
    string Trains,
    string AnswerMode,
    double CognitiveLoad,
    bool NeedsAudio,
    bool? IsAvailable,
    /// <summary>Whether it can be asked with the chosen script (kana or kanji).</summary>
    bool SuitsScript = true,
    /// <summary>False when it needs a voice the device does not have.</summary>
    bool CanBeHeard = true,
    /// <summary>"like", "dislike" or "neutral": liked ones come more often in mixed sessions.</summary>
    string Preference = "neutral",
    /// <summary>Whether it is part of the learning plan for the chosen script; the others are extra.</summary>
    bool IsCore = false);

public sealed record BackupExport(string FileName, string Text, int CharacterCount);

public sealed record BackupInspection(int CharacterCount, int ReviewCount, string ExportedAt, string Question);

public sealed record SyncResult(
    bool HasChanges,
    int AddedReviewCount,
    int UpdatedCharacterCount,
    int UnreadableFileCount,
    string DeviceFileText,
    HomeState Home)
{
    /// <summary>Never render the raw sync payload, which can include notes and a private photo.</summary>
    public string StatusText => (HasChanges ? "Progress synced." : "Already up to date.")
        + (UnreadableFileCount == 0 ? "" : $" Unreadable files skipped: {UnreadableFileCount}.");
}

public sealed record EngineDescription(int ProtocolVersion, int DataVersion);

/// <summary>Raw JSON that the app passes back to the engine unchanged, such as a finished drawing.</summary>
public sealed record PassThrough(JsonElement Value);
