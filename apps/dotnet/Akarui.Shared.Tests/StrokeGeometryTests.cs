using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class StrokeGeometryTests
{
    /// <summary>Two strokes of 二: a short line above, a long one below.</summary>
    private static readonly IReadOnlyList<IReadOnlyList<StrokePoint>> Strokes =
    [
        [new StrokePoint(30, 30), new StrokePoint(80, 30)],
        [new StrokePoint(10, 80), new StrokePoint(100, 80)],
    ];

    [Fact]
    public void TheDistanceIsToTheClosestPartOfTheStroke()
    {
        Assert.Equal(5, StrokeGeometry.DistanceToStroke(new StrokePoint(50, 35), Strokes[0]), 6);
        Assert.Equal(5, StrokeGeometry.DistanceToStroke(new StrokePoint(85, 30), Strokes[0]), 6);
    }

    [Fact]
    public void ATapChoosesTheNearestStroke()
    {
        Assert.Equal(1, StrokeGeometry.NearestStroke(new StrokePoint(50, 76), Strokes, 7));
    }

    [Fact]
    public void ATapFarFromEveryStrokeChoosesNone()
    {
        Assert.Null(StrokeGeometry.NearestStroke(new StrokePoint(50, 55), Strokes, 7));
    }
}
