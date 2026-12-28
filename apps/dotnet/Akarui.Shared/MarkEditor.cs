using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// An optimistic pair of buttons for one engine target. Queue every edit on the engine worker
/// immediately, so that even a subsequent answer or dialog dismissal sees the edits in order.
/// Do not let a previous receipt overwrite a more recent tap while the latter is in flight.
/// </summary>
public sealed class MarkEditor(EngineConnection engine, MarkState initial)
{
    private MarkState confirmed = initial;
    private int outstanding;
    private Task previousReceipt = Task.CompletedTask;

    public MarkState Displayed { get; private set; } = initial;

    /// <summary>Redraw only these buttons; never reload the question to update their state.</summary>
    public event Action<MarkState>? Changed;
    public event Action? WriteFailed;
    public event Action? Settled;

    /// <summary>A graded answer may release a Difficult flag on the same target.
    /// A newer optimistic button press wins over the step's snapshot.</summary>
    public void ApplyReview(MarkState reviewed)
    {
        if (outstanding > 0 || reviewed.Id != Displayed.Id || reviewed == Displayed)
        {
            return;
        }

        Displayed = confirmed = reviewed;
        Changed?.Invoke(Displayed);
    }

    public Task ToggleDifficultAsync() => ToggleAsync("difficult", !Displayed.Difficult);

    public Task ToggleSavedAsync() => ToggleAsync("saved", !Displayed.Saved);

    private Task ToggleAsync(string field, bool value)
    {
        ++outstanding;
        Displayed = field == "difficult" ? Displayed with { Difficult = value } : Displayed with { Saved = value };
        Changed?.Invoke(Displayed);
        var write = engine.SendAsync<MarkState>("marks.set", new { id = Displayed.Id, field, value });
        previousReceipt = ConfirmAsync(previousReceipt, write);
        return previousReceipt;
    }

    private async Task ConfirmAsync(Task previous, Task<MarkState> write)
    {
        // Worker replies can be dispatched out of order by the native UI synchronization context.
        await previous;
        try
        {
            confirmed = await write;
        }
        catch (Exception)
        {
            WriteFailed?.Invoke();
        }

        if (--outstanding == 0)
        {
            Displayed = confirmed;
            Changed?.Invoke(Displayed);
            Settled?.Invoke();
        }
    }
}
