namespace Akarui.Shared.Protocol;

/// <summary>Round only short, flowing segments of the visible line. The judge always gets the original samples.</summary>
public static class InkPreview
{
    public static StrokePoint At(IReadOnlyList<StrokePoint> samples, int index)
    {
        var point = samples[index];
        if (index == 0 || index == samples.Count - 1)
        {
            return point;
        }

        var before = samples[index - 1];
        var after = samples[index + 1];
        var forward = (point.X - before.X) * (after.X - point.X) + (point.Y - before.Y) * (after.Y - point.Y);
        var spanX = after.X - before.X;
        var spanY = after.Y - before.Y;

        // Preserve corners, hooks and sparse pointer movements rather than cutting across them.
        if (forward <= 0 || spanX * spanX + spanY * spanY > 64)
        {
            return point;
        }

        return new StrokePoint((before.X + 2 * point.X + after.X) / 4, (before.Y + 2 * point.Y + after.Y) / 4);
    }
}
