namespace Akarui.Shared;

/// <summary>
/// One pending pronunciation, shared by the session and its manual speaker buttons.
/// All calls and continuations run on the view's UI context.
/// </summary>
public sealed class IntroductionSpeech
{
    private CancellationTokenSource? pending;

    /// <summary>Arm before attaching the card. The delay begins only on its first visible frame.</summary>
    public Action WhenShown(int delayMilliseconds, Action play)
    {
        Cancel();
        var request = new CancellationTokenSource();
        pending = request;
        var started = false;

        return () =>
        {
            if (started || request != pending)
            {
                return;
            }

            started = true;
            _ = PlayOnceAsync(request, delayMilliseconds, play);
        };
    }

    public void Cancel()
    {
        pending?.Cancel();
        pending?.Dispose();
        pending = null;
    }

    private async Task PlayOnceAsync(CancellationTokenSource request, int delayMilliseconds, Action play)
    {
        try
        {
            await Task.Delay(delayMilliseconds, request.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (request == pending)
        {
            pending = null;
            request.Dispose();
            play();
        }
    }
}
