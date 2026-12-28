namespace Akarui.Shared.Protocol;

/// <summary>Freeze the actual visible category when opening setup; a newer browse cannot change the exam.</summary>
public sealed record ExamCategory(string Script, int Level, string Filter, string Search, bool SavedOnly = false)
{
    public static ExamCategory From(BrowseState browse) => new(browse.Script, browse.Level, browse.Filter, browse.Search, browse.SavedOnly);
}

public sealed record ExamRequest(string Script, int Level, string Filter, string Search, string Mode, int QuestionCount, bool SavedOnly = false);

public sealed record ExamMode(string Value, string Label, int Count);

/// <summary>A fixed count may span several shuffled passes; zero means all eligible cards.</summary>
public sealed record ExamOptions(string Category, int Count, IReadOnlyList<ExamMode> Modes, string Mode, int QuestionCount)
{
    public const int MaximumQuestions = 10000;
    public static IReadOnlyList<int> Presets { get; } = [10, 20, 50, 0];

    public ExamRequest? Prepare(ExamCategory category, string mode, int questionCount)
    {
        var isAvailable = Modes.Any(candidate => candidate.Value == mode && candidate.Count > 0);

        if (!isAvailable || questionCount < 0 || questionCount > MaximumQuestions)
        {
            return null;
        }

        return new ExamRequest(category.Script, category.Level, category.Filter, category.Search, mode, questionCount, category.SavedOnly);
    }
}

public record ExamRecord(
    string Date, string Category, string Mode, int QuestionCount, int RightCount, string ScoreText, string ChangeText);

public sealed record ExamSkill(string Name, string ScoreText);
public sealed record ExamMistake(string Symbol, string Answer, string Correct, string? WordId = null);

public sealed record ExamResult(
    string Date, string Category, string Mode, int QuestionCount, int RightCount, string ScoreText, string ChangeText,
    IReadOnlyList<ExamSkill> Skills, IReadOnlyList<ExamMistake> Mistakes)
    : ExamRecord(Date, Category, Mode, QuestionCount, RightCount, ScoreText, ChangeText);
