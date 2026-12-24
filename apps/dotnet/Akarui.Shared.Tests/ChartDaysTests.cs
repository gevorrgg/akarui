using Akarui.Shared;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class ChartDaysTests
{
    private static readonly DateOnly Today = new(2026, 12, 24);

    [Fact]
    public void DaysClickedInEitherOrderBecomeTheSameDays()
    {
        var earlier = new DateOnly(2026, 12, 1);
        var later = new DateOnly(2026, 12, 7);

        Assert.Equal(new ChartDays(earlier, later), ChartDays.Between(later, earlier));
        Assert.Equal(7, ChartDays.Between(earlier, later).Length);
    }

    [Fact]
    public void MovingBackShiftsByTheirOwnLength()
    {
        var week = new ChartDays(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 20));

        Assert.Equal(new ChartDays(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13)), week.MovedBy(-1, Today));
    }

    [Fact]
    public void MovingForwardNeverPassesToday()
    {
        var week = new ChartDays(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 20));

        Assert.Equal(new ChartDays(new DateOnly(2026, 12, 18), Today), week.MovedBy(1, Today));
    }

    [Fact]
    public void TheTextNamesTheMonthAndYearOnlyWhereNeeded()
    {
        Assert.Equal("17–23 Dec 2026", new ChartDays(new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 23)).Text);
        Assert.Equal("24 Nov – 23 Dec 2026", new ChartDays(new DateOnly(2026, 11, 24), new DateOnly(2026, 12, 23)).Text);
        Assert.Equal("29 Dec 2025 – 4 Jan 2026", new ChartDays(new DateOnly(2025, 12, 29), new DateOnly(2026, 1, 4)).Text);
        Assert.Equal("Thu 10 Dec 2026", new ChartDays(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10)).Text);
    }

    [Fact]
    public void TheHintSaysWhatToClickNext()
    {
        Assert.Equal("Click the first day.", ChartDays.PickingHint(null, null));
        Assert.Equal("Now click the last day.", ChartDays.PickingHint(Today, null));
        Assert.Equal("20–24 Dec 2026", ChartDays.PickingHint(Today, new DateOnly(2026, 12, 20)));
    }
}
