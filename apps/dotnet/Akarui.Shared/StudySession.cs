using System.Diagnostics;
using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// A running study session as an interface uses it: the current step, the feedback once it has been
/// answered, and how long the learner took. The engine decides everything else.
/// </summary>
public sealed class StudySession(EngineConnection engine)
{
    private readonly Stopwatch answerTimer = new();

    public SessionStep? Step { get; private set; }
    public Feedback? Feedback { get; private set; }
    public bool HasEnded => Step is null || Step.IsSummary;

    public async Task<SessionStep> StartAsync(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null)
    {
        var request = new Dictionary<string, object?> { ["symbols"] = onlySymbols };
        focus?.AddTo(request);
        var step = await engine.SendAsync<SessionStep>("session.start", request);

        return Show(step);
    }

    /// <summary>After a new character has been shown.</summary>
    public async Task<SessionStep> ContinueAsync()
    {
        return Show(await engine.SendAsync<SessionStep>("session.continue"));
    }

    public async Task<SessionStep> MarkAsKnownAsync()
    {
        return Show(await engine.SendAsync<SessionStep>("session.mark-known"));
    }

    /// <summary>Answers the current question. The answer has the shape its question kind expects.</summary>
    public async Task<Feedback> AnswerAsync(object? answer)
    {
        return await SendAnswerAsync(answer, hasGivenUp: false);
    }

    public async Task<Feedback> GiveUpAsync()
    {
        return await SendAnswerAsync(null, hasGivenUp: true);
    }

    private async Task<Feedback> SendAnswerAsync(object? answer, bool hasGivenUp)
    {
        answerTimer.Stop();
        var milliseconds = answerTimer.Elapsed.TotalMilliseconds;
        Feedback = await engine.SendAsync<Feedback>("session.answer", new { answer, hasGivenUp, milliseconds });

        return Feedback;
    }

    /// <summary>Moves on with the learner's rating, which the memory model takes into account.</summary>
    public async Task<SessionStep> RateAsync(string rating)
    {
        return Show(await engine.SendAsync<SessionStep>("session.rate", new { rating }));
    }

    /// <summary>Ends the session early. Returns the summary, or null when nothing was answered.</summary>
    public async Task<SessionStep?> CloseAsync()
    {
        var step = await engine.SendAsync<SessionStep>("session.close");
        Step = null;
        Feedback = null;

        return step.IsSummary ? step : null;
    }

    private SessionStep Show(SessionStep step)
    {
        Step = step;
        Feedback = null;
        answerTimer.Restart();

        return step;
    }
}
