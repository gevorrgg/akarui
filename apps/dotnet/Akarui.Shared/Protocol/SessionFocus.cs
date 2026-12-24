namespace Akarui.Shared.Protocol;

/// <summary>
/// What a session started from Exercises is about: another session type than the one in use, one kind
/// of exercise, one exercise, or the kanji of one JLPT level (5 to 1). The same as the Mac's.
/// </summary>
public sealed record SessionFocus(string? ProfileId = null, string? Category = null, string? ExerciseId = null, int? Level = null)
{
    /// <summary>The fields of "session.start" that say so; only those given are sent.</summary>
    public void AddTo(IDictionary<string, object?> request)
    {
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
    }
}
