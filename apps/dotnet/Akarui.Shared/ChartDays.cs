using System.Globalization;

namespace Akarui.Shared;

/// <summary>
/// The days the Progress chart shows when the learner chose them on a calendar, in place of the latest
/// week, month or year. The first day is never after the last.
/// </summary>
public readonly record struct ChartDays(DateOnly First, DateOnly Last)
{
    /// <summary>The days from one date to another, in whichever order they were clicked.</summary>
    public static ChartDays Between(DateOnly oneDay, DateOnly otherDay) =>
        oneDay <= otherDay ? new ChartDays(oneDay, otherDay) : new ChartDays(otherDay, oneDay);

    /// <summary>How many days, both ends counted.</summary>
    public int Length => Last.DayNumber - First.DayNumber + 1;

    /// <summary>
    /// The same number of days, moved back (negative) or forward (positive) by whole lengths; days that
    /// would pass today are moved back so that the last one is today.
    /// </summary>
    public ChartDays MovedBy(int lengths, DateOnly today)
    {
        var shift = Length * lengths;
        var first = First.AddDays(shift);
        var last = Last.AddDays(shift);

        if (last > today)
        {
            first = first.AddDays(-(last.DayNumber - today.DayNumber));
            last = today;
        }

        return new ChartDays(first, last);
    }

    /// <summary>"17–23 Dec 2026", "24 Nov – 23 Dec 2026", "29 Dec 2025 – 4 Jan 2026", "Thu 10 Dec 2026"</summary>
    public string Text
    {
        get
        {
            var culture = CultureInfo.InvariantCulture;
            var lastText = Last.ToString("d MMM yyyy", culture);

            if (First == Last)
            {
                return Last.ToString("ddd d MMM yyyy", culture);
            }

            if (First.Year == Last.Year && First.Month == Last.Month)
            {
                return $"{First.Day}–{lastText}";
            }

            var firstFormat = First.Year == Last.Year ? "d MMM" : "d MMM yyyy";

            return $"{First.ToString(firstFormat, culture)} – {lastText}";
        }
    }

    /// <summary>What the picker says when no days are chosen: the latest days of the chart's period.</summary>
    /// <param name="range">The engine's period: "week", "month" or "year".</param>
    public static string LatestDaysName(string range) => range switch
    {
        "month" => "Last 30 Days",
        "year" => "Last 12 Months",
        _ => "Last 7 Days",
    };

    /// <summary>The line under the calendar while days are being picked: what to click next, then the days.</summary>
    public static string PickingHint(DateOnly? firstClicked, DateOnly? lastClicked)
    {
        if (firstClicked is not DateOnly first)
        {
            return "Click the first day.";
        }

        if (lastClicked is not DateOnly last)
        {
            return "Now click the last day.";
        }

        return Between(first, last).Text;
    }
}
