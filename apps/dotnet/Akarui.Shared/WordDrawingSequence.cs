using System.Text.Json;
using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// One native pad at a time for a single word. Loading callbacks can outlive the question;
/// only a live pad can contribute a part or request the next one. The engine grades the word.
/// </summary>
public sealed class WordDrawingSequence(SessionStep step)
{
    private readonly List<JsonElement> parts = [];
    private readonly int total = ((WordDrawingQuestion)step.Question!).Parts.Count(part => part.IsDrawn);
    private int requested = -1;
    private bool stopped;

    public bool OffersReading => !stopped && !step.IsExam;
    public bool IsComplete => parts.Count == total;
    public int Position => parts.Count;
    public IReadOnlyList<JsonElement> Parts => parts;

    /// <summary>The exam must not reveal a correct letter while the rest of the word is unanswered.</summary>
    public bool MayRevealPart(int index) => !step.IsExam && index < Position;

    /// <summary>Suppress duplicate Loaded events and discard late replies after a skip or navigation.</summary>
    public async Task<DrawingState?> StartPadAsync(EngineConnection engine)
    {
        if (stopped || IsComplete || requested == Position)
        {
            return null;
        }

        requested = Position;
        var drawing = await engine.SendAsync<DrawingState>("drawing.start", new { position = Position });
        if (stopped)
        {
            return null;
        }

        // Older bundles omit allowsHints. An exam must still not expose the pad's Hint action.
        return step.IsExam ? drawing with { AllowsHints = false, IsTraced = false, ShowsDirection = false } : drawing;
    }

    public bool IsCurrent(int index) => !stopped && !IsComplete && index == Position && requested == index;

    /// <summary>Only accept a pad's first completion, and only at its original position.</summary>
    public bool TryFinishPart(int index, JsonElement result)
    {
        if (!IsCurrent(index))
        {
            return false;
        }

        parts.Add(result);
        return true;
    }

    public void Stop() => stopped = true;
}
