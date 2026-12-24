using Akarui.Shared;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class TimeAgoTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0.5, "just now")]
    [InlineData(5, "5 min ago")]
    [InlineData(90, "1 hour ago")]
    [InlineData(180, "3 hours ago")]
    [InlineData(60 * 30, "yesterday")]
    [InlineData(60 * 24 * 4, "4 days ago")]
    public void RecentTimesAreSaidInWords(double minutesAgo, string expected)
    {
        Assert.Equal(expected, TimeAgo.Describe(Now.AddMinutes(-minutesAgo), Now, System.Globalization.CultureInfo.InvariantCulture));
    }
}
