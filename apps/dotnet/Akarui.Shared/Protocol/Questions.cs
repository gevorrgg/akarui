using System.Text.Json;
using System.Text.Json.Serialization;

namespace Akarui.Shared.Protocol;

// Questions and prompts, as the exercises generate them. See engine/questions/types.ts.

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", IgnoreUnrecognizedTypeDiscriminators = false)]
[JsonDerivedType(typeof(CardPrompt), "card")]
[JsonDerivedType(typeof(TextPrompt), "text")]
[JsonDerivedType(typeof(PairPrompt), "pair")]
[JsonDerivedType(typeof(FlashPrompt), "flash")]
[JsonDerivedType(typeof(AudioPrompt), "audio")]
[JsonDerivedType(typeof(WordPrompt), "word")]
[JsonDerivedType(typeof(SentencePrompt), "sentence")]
[JsonDerivedType(typeof(PartialKanjiPrompt), "partial-kanji")]
[JsonDerivedType(typeof(FamilyPrompt), "family")]
public abstract record Prompt;

/// <summary>The card of a character. AskedRow is the row the question is about, which stays hidden.</summary>
public sealed record CardPrompt(string Symbol, string? AskedRow, bool ShowsRows) : Prompt;

public sealed record TextPrompt(string Text, bool? IsJapanese, string? Note) : Prompt;

public sealed record PairPrompt(string Symbol, string Text) : Prompt;

/// <summary>A character shown only briefly, then covered.</summary>
public sealed record FlashPrompt(string Symbol, int VisibleMilliseconds) : Prompt;

public sealed record AudioPrompt(string Speech, string? WordText, string? HiddenKanji, string? Note) : Prompt;

public sealed record WordPrompt(
    string WordText,
    string? Highlight,
    string? Blank,
    string? AsKana,
    bool? ShowsReading,
    bool? ShowsKanjiMeanings,
    string? Note) : Prompt;

public sealed record SentencePrompt(
    IReadOnlyList<FuriganaSegment> Segments,
    string Translation,
    string Target,
    bool? HidesTranslation,
    string? Note) : Prompt;

public sealed record PartialKanjiPrompt(string Symbol, IReadOnlyList<int> HiddenStrokes, string Note) : Prompt;

public sealed record FamilyPrompt(string Symbol, IReadOnlyList<string> Relatives) : Prompt;

public sealed record AnswerOption(
    string Value,
    string Label,
    string? Explanation,
    string Style,
    string? Symbol,
    string? Trap);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", IgnoreUnrecognizedTypeDiscriminators = false)]
[JsonDerivedType(typeof(ChoiceQuestion), "choice")]
[JsonDerivedType(typeof(SelectionQuestion), "selection")]
[JsonDerivedType(typeof(TypingQuestion), "typing")]
[JsonDerivedType(typeof(DrawingQuestion), "drawing")]
[JsonDerivedType(typeof(WordDrawingQuestion), "word-drawing")]
[JsonDerivedType(typeof(StrokeOrderQuestion), "stroke-order")]
[JsonDerivedType(typeof(PairingQuestion), "pairing")]
[JsonDerivedType(typeof(TilesQuestion), "tiles")]
[JsonDerivedType(typeof(CardRecallQuestion), "card-recall")]
[JsonDerivedType(typeof(ProofreadingQuestion), "proofreading")]
[JsonDerivedType(typeof(PassageQuestion), "passage")]
[JsonDerivedType(typeof(WordSprintQuestion), "word-sprint")]
public abstract record Question
{
    public string Symbol { get; init; } = "";
    public string Skill { get; init; } = "";
    public string Instruction { get; init; } = "";
    /// <summary>Spoken after answering, or as the question itself in listening exercises.</summary>
    public string? Speech { get; init; }
    public bool? OpensWithSpeech { get; init; }
    public string? WordText { get; init; }
    public string? Note { get; init; }
}

public sealed record ChoiceQuestion(
    Prompt Prompt,
    IReadOnlyList<AnswerOption> Options,
    string Solution,
    string Layout,
    int? TimeLimitSeconds,
    Prompt? RevealedPrompt) : Question;

public sealed record SelectionQuestion(Prompt Prompt, IReadOnlyList<AnswerOption> Options, IReadOnlyList<string> Solutions) : Question;

public sealed record WrongKindOfAnswer(IReadOnlyList<string> Answers, string Note);

public sealed record TypingQuestion(
    Prompt Prompt,
    string Input,
    string Solution,
    IReadOnlyList<string> AlsoAccepted,
    WrongKindOfAnswer? WrongKind,
    IReadOnlyList<string>? Synonyms) : Question;

public sealed record DrawingQuestion(
    Prompt Prompt,
    string Guidance,
    int? StudyMilliseconds,
    IReadOnlyList<int>? StrokesToDraw,
    double Difficulty) : Question;

/// <summary>One piece of a word to write: a kanji the learner draws, or kana that is already in place.</summary>
public sealed record WordPart(string Text, bool IsDrawn);

/// <summary>A whole word to write by hand, one kanji after another. The prompt is a sentence with a gap for it.</summary>
public sealed record WordDrawingQuestion(
    string Meaning,
    Prompt Prompt,
    IReadOnlyList<WordPart> Parts,
    string Reading,
    double Difficulty) : Question;

public sealed record StrokeOrderQuestion(IReadOnlyList<int> ShownOrder, IReadOnlyList<int> SwappedStrokes) : Question;

public sealed record Pair(string Id, string Symbol, string Left, string Right);

public sealed record PairingQuestion(
    IReadOnlyList<Pair> Pairs,
    IReadOnlyList<string> LeftOrder,
    IReadOnlyList<string> RightOrder,
    bool LeftIsMarkup,
    bool ShowsReadings,
    bool RightIsJapanese) : Question;

public sealed record TilesQuestion(
    Prompt Prompt,
    IReadOnlyList<string> Tiles,
    IReadOnlyList<string> Solution,
    bool OrderMatters,
    bool ShowsComponentNames) : Question;

public sealed record CardRecallQuestion(IReadOnlyList<string> Rows) : Question;

public sealed record ProofreadingRow(string Row, string Text);

public sealed record ProofreadingQuestion(IReadOnlyList<ProofreadingRow> Rows, string? FalseRow, string CorrectText) : Question;

public sealed record PassageLine(IReadOnlyList<FuriganaSegment> Segments, string Translation);

public sealed record PassageGoal(string Symbol, string Meaning);

public sealed record PassageQuestion(IReadOnlyList<PassageLine> Lines, IReadOnlyList<PassageGoal> Goals) : Question;

public sealed record SprintWord(string Text, string Reading, string Meaning);

public sealed record WordSprintQuestion(int GoalCount, int? TimeLimitSeconds, IReadOnlyList<SprintWord> AcceptedWords) : Question
{
    /// <summary>Untimed practice still shows the number of words found, never a zero-second countdown.</summary>
    public string ProgressText(int found, int secondsLeft) =>
        TimeLimitSeconds > 0 ? $"{secondsLeft} s · {found} of {GoalCount}" : $"{found} of {GoalCount}";
}

// Session steps and feedback. See engine/interface/Engine.ts.

public sealed record StepProgress(int AnsweredCount, int TotalCount, double Share, string Label);

public sealed record QuestionDrawing(string Mode, double Tolerance, bool IsTraced);

public sealed record CategoryResult(string Category, string Name, int RightCount, int AnswerCount);

public sealed record SessionSummary(
    bool IsEmpty,
    string Title,
    string Text,
    IReadOnlyList<string> NewSymbols,
    IReadOnlyList<string> NewWords,
    IReadOnlyList<string> MissedSymbols,
    IReadOnlyList<CategoryResult> Categories,
    string AccuracyText = "",
    string DurationText = "",
    int ReadableWordCount = 0,
    IReadOnlyList<string>? MissedWords = null,
    ExamResult? Exam = null,
    bool IsQuick = false,
    string? EmptyText = null,
    bool CanContinue = true);

/// <summary>What comes next in a session: a new character or word, a question, the summary, or nothing.</summary>
public sealed record SessionStep(
    string Kind,
    StepProgress? Progress,
    string? Label,
    string? Title,
    CardPresentation? Card,
    WordPresentation? Word,
    ExerciseInfo? Exercise,
    Question? Question,
    bool IsRetry,
    QuestionResources? Resources,
    QuestionDrawing? Drawing,
    string? SpeakNow,
    SessionSummary? Summary,
    bool IsExam = false,
    MarkState? Mark = null,
    int? SpeakAfterMs = null,
    bool CanMarkKnown = false)
{
    public bool IsIntroduction => Kind == "introduction";
    public bool IsWordIntroduction => Kind == "word-introduction";
    public bool IsQuestion => Kind == "question";
    public bool IsSummary => Kind == "summary";
}

/// <summary>The word or character a question was about, shown after a miss.</summary>
public sealed record CorrectAnswer(string Text, string Reading, string Meaning, string Speech);

public sealed record CharacterResult(string Symbol, string Skill, double Score);

public sealed record Evaluation(double Score, IReadOnlyList<string> Traps, string Note, IReadOnlyList<CharacterResult> CharacterResults);

/// <summary>
/// How an answer went. The correct answer and the explanation (one line, which may be empty) are for
/// a miss only: after a right answer nothing but the answer itself is shown.
/// </summary>
public sealed record Feedback(
    double Score,
    bool IsPassed,
    CorrectAnswer CorrectAnswer,
    string Explanation,
    bool CanBeOverruled,
    string? SpeakNow,
    string? SoundEffect,
    Evaluation Evaluation,
    StepProgress Progress,
    MarkState? Mark = null,
    IReadOnlyList<MarkedTarget>? MarkedTargets = null,
    bool HidesMarkedTargets = false);

// Drawing

public sealed record DrawingState(
    string Symbol,
    string Mode,
    double Tolerance,
    bool IsTraced,
    StrokePresentation Strokes,
    IReadOnlyList<int> StrokesToDraw,
    int? NextStrokeIndex,
    bool ShowsGrid,
    bool ShowsDirection,
    string CanvasSize,
    bool ClearsAutomatically,
    bool AllowsHints = true)
{
    public bool IsFreehand => Mode == "when-finished";
    public bool IsPractice => Mode == "practice";
}

public sealed record StrokeVerdict(
    bool IsAccepted,
    string? Problem,
    string Message,
    int? HintStrokeIndex,
    JsonElement? FinishedDrawing,
    int DrawnCount,
    int? NextStrokeIndex,
    bool IsFinished);

public sealed record HintResult(int? HintStrokeIndex);

public sealed record FreehandResult(JsonElement Drawing, IReadOnlyList<bool> AcceptedStrokes);

public sealed record RestartResult(int? NextStrokeIndex, int DrawnCount = 0);
