namespace Akarui.Shared.Protocol;

/// <summary>
/// Optional session entry points. Sending one never changes the active course or profile.
/// </summary>
public sealed record SessionFocus(
    string? ProfileId = null,
    string? Category = null,
    string? ExerciseId = null,
    int? Level = null,
    string? QuickId = null,
    IReadOnlyList<string>? Words = null,
    IReadOnlyList<string>? Compare = null,
    ExamRequest? Exam = null,
    bool Retake = false,
    bool ExamMistakes = false,
    string? Search = null,
    string? WordId = null,
    string? WordDeckId = null,
    bool DifficultOnly = false,
    bool ExtraPractice = false)
{
    /// <summary>The fields of "session.start" that say so; only those given are sent.</summary>
    public void AddTo(IDictionary<string, object?> request)
    {
        if (ExtraPractice)
        {
            request["extraPractice"] = true;
        }

        if (Level is int level)
        {
            request["level"] = level;
        }

        if (ProfileId is not null)
        {
            request["profileId"] = ProfileId;
        }

        if (Category is not null)
        {
            request["category"] = Category;
        }

        if (ExerciseId is not null)
        {
            request["exerciseId"] = ExerciseId;
        }

        if (QuickId is not null)
        {
            request["quickId"] = QuickId;
            if (!string.IsNullOrEmpty(Search))
            {
                request["search"] = Search;
            }
        }

        if (WordId is not null)
        {
            request["wordId"] = WordId;
        }

        if (WordDeckId is not null)
        {
            request["wordDeckId"] = WordDeckId;
            if (DifficultOnly)
            {
                request["difficultOnly"] = true;
            }
        }

        if (Words is not null)
        {
            request["words"] = Words;
        }

        if (Compare is not null)
        {
            request["compare"] = Compare;
        }

        if (Exam is not null)
        {
            request["exam"] = Exam;
        }

        if (Retake)
        {
            request["retake"] = true;
        }

        if (ExamMistakes)
        {
            request["examMistakes"] = true;
        }
    }
}
