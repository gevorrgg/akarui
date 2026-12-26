namespace Akarui.Shared.Protocol;

// The learner's settings as the engine keeps them. See engine/core/settings.ts.

public sealed record StudySettings(
    string Script,
    IReadOnlyList<int> Levels,
    IReadOnlyList<string> KanaGroups,
    int NewPerDay,
    int QuestionsPerDay,
    double DesiredRetention,
    int RelearningMinutes,
    int LongestIntervalDays,
    int QuestionsBeforeRetry,
    bool FollowsKanaCourse = false);

public sealed record AppearanceSettings(
    string ColorMode,
    string Palette,
    string CharacterFont,
    string CharacterSize,
    string Layout,
    bool UsesAnimations);

public sealed record SoundSettings(
    bool PlaysAutomatically,
    double Speed,
    int Repetitions,
    string VoiceName,
    bool PlaysEffects);

public sealed record CardSettings(
    bool ShowsMeaning,
    bool ShowsReadings,
    bool ShowsRomaji,
    string ReadingOrder);

public sealed record DrawingSettings(
    bool ShowsGrid,
    bool HelpsWithOrder,
    bool ShowsDirection,
    string Judging,
    string Strictness,
    string CanvasSize,
    bool ClearsAutomatically);

public sealed record Settings(
    StudySettings Study,
    AppearanceSettings Appearance,
    SoundSettings Sound,
    CardSettings Card,
    DrawingSettings Drawing);
