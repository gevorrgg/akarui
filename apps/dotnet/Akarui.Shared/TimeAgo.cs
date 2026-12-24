using System.Globalization;

namespace Akarui.Shared;

/// <summary>How long ago something happened, in the words a person would use: "5 min ago", "yesterday".</summary>
public static class TimeAgo
{
    /// <summary>
    /// "just now", "5 min ago", "3 hours ago", "yesterday", "4 days ago"; after a week, the date itself.
    /// </summary>
    /// <param name="dateCulture">How a date older than a week is written.</param>
    public static string Describe(DateTimeOffset time, DateTimeOffset now, CultureInfo dateCulture)
    {
        var elapsed = now - time;

        return elapsed.TotalMinutes switch
        {
            < 1 => "just now",
            < 60 => $"{(int)elapsed.TotalMinutes} min ago",
            < 60 * 24 => elapsed.TotalHours < 2 ? "1 hour ago" : $"{(int)elapsed.TotalHours} hours ago",
            < 60 * 48 => "yesterday",
            < 60 * 24 * 7 => $"{(int)elapsed.TotalDays} days ago",
            _ => time.ToLocalTime().ToString("d MMM yyyy", dateCulture),
        };
    }
}
