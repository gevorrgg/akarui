namespace Akarui.Shared;

/// <summary>
/// Refresh an open Learn page at the next local midnight, or on activation after sleep.
/// Only the engine decides what is due. All callbacks stay on the page's UI context.
/// </summary>
public sealed class LearnDay(TimeProvider? clock = null)
{
    private readonly TimeProvider time = clock ?? TimeProvider.System;
    private CancellationTokenSource? midnight;
    private Action? refresh;
    private DateOnly shown;

    public DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().Date);

    /// <summary>Use the date when the request began: a load itself may span midnight.</summary>
    public void Observe(DateOnly requestedOn, Action onDayChanged)
    {
        shown = requestedOn;
        refresh = onDayChanged;
        Check();
    }

    /// <summary>A resumed clock may have skipped midnight, moved back or changed time zones.</summary>
    public void Check()
    {
        if (refresh is null) return;
        CancelWakeup();
        var now = time.GetLocalNow();
        var today = DateOnly.FromDateTime(now.Date);
        var nextDate = now.Date.AddDays(1);
        var nextMidnight = new DateTimeOffset(nextDate, time.LocalTimeZone.GetUtcOffset(nextDate));
        midnight = new CancellationTokenSource();
        // Task.Delay truncates sub-millisecond durations; never re-enter Check synchronously.
        var milliseconds = Math.Max(1, Math.Ceiling((nextMidnight - now).TotalMilliseconds));
        _ = WakeAtMidnightAsync(TimeSpan.FromMilliseconds(milliseconds), midnight.Token);

        if (shown == today) return;
        shown = today;
        refresh();
    }

    public void Stop()
    {
        refresh = null;
        CancelWakeup();
    }

    private void CancelWakeup()
    {
        midnight?.Cancel();
        midnight?.Dispose();
        midnight = null;
    }

    private async Task WakeAtMidnightAsync(TimeSpan remaining, CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(remaining, time, cancellation);
            if (!cancellation.IsCancellationRequested) Check();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // A new activation recalculates the wakeup; leaving Learn cancels it entirely.
        }
    }
}
