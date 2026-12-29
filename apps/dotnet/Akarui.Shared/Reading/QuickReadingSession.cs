namespace Akarui.Shared.Reading;

/// <summary>
/// Keeps the suggestion and its offer cycle outside the native controls. Recreating a panel does not
/// consume another suggestion, but it invalidates any pending request from the old panel.
/// </summary>
public sealed class QuickReadingSession
{
    private QuickReadingSettings settings = new();
    private HashSet<string> offeredUids = [];
    private int generation;

    public QuickReadingChoice? Choice { get; private set; }
    public bool HasResult { get; private set; }

    public void Restore(ReadingPreferences preferences)
    {
        generation++;
        var filters = new QuickReadingSettings(
            Category: preferences.QuickCategory.Length > 0 ? preferences.QuickCategory : null,
            Level: ReadingLevels.FromRaw(preferences.QuickLevel),
            Length: QuickReadingLengths.FromRaw(preferences.QuickLength),
            Script: ReadingScripts.FromRaw(preferences.QuickScript));

        if (settings == filters)
        {
            return;
        }

        settings = filters;
        offeredUids = [];
        Choice = null;
        HasResult = false;
    }

    /// <summary>Commit the skip list and choice together. A stale result must not update the panel.</summary>
    public async Task<bool> FindAsync(Func<QuickReadingSettings, IReadOnlySet<string>, Task<QuickReadingChoice?>> choose)
    {
        var request = ++generation;
        var skipped = offeredUids;
        var next = await choose(settings, skipped);
        if (generation != request)
        {
            return false;
        }

        if (next is null && skipped.Count > 0)
        {
            skipped = [];
            next = await choose(settings, skipped);
            if (generation != request)
            {
                return false;
            }
        }

        if (next is not null)
        {
            skipped.Add(next.Text.Uid);
        }

        offeredUids = skipped;
        Choice = next;
        HasResult = true;
        return true;
    }
}
