using Xunit;

namespace Akarui.Shared.Tests;

public sealed class LearnDayTests
{
    [Fact]
    public void ActivationRefreshesOnlyTheVisiblePageOncePerLocalDateChange()
    {
        var clock = new StudyClock();
        var day = new LearnDay(clock);
        var requests = 0;
        var firstDate = day.Today;
        day.Observe(firstDate, () => requests++);
        day.Check();
        Assert.Equal(0, requests);

        clock.UtcNow = clock.UtcNow.AddMinutes(2);
        Assert.NotEqual(firstDate, day.Today);
        day.Check();
        day.Check();
        Assert.Equal(1, requests);

        day.Stop();
        clock.UtcNow = clock.UtcNow.AddDays(1);
        day.Check();
        Assert.Equal(1, requests);
    }

    [Fact]
    public void MidnightDuringTheInitialLoadDoesNotLeaveYesterdayOnScreen()
    {
        var clock = new StudyClock();
        var day = new LearnDay(clock);
        var requestedOn = day.Today;
        clock.UtcNow = clock.UtcNow.AddMinutes(2);
        var requests = 0;
        day.Observe(requestedOn, () => requests++);
        day.Check();
        day.Stop();
        Assert.Equal(1, requests);
    }

    private sealed class StudyClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 1, 5, 14, 59, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => UtcNow;
        public override TimeZoneInfo LocalTimeZone { get; } =
            TimeZoneInfo.CreateCustomTimeZone("Test city", TimeSpan.FromHours(9), "Test city", "Test city");
    }
}
