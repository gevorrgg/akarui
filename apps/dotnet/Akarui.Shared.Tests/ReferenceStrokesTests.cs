using Akarui.Shared.Protocol;
using Xunit;

namespace Akarui.Shared.Tests;

public sealed class ReferenceStrokesTests
{
    /// <summary>A three-stroke character of which the learner is asked to write strokes 1 and 2.</summary>
    private static DrawingState Drawing(string mode = "stroke-by-stroke", bool isTraced = false)
    {
        var strokes = new StrokePresentation("干", ["", "", ""], [[], [], []], []);

        return new DrawingState("干", mode, 1, isTraced, strokes, [1, 2], 1, false, false, "medium", false);
    }

    [Fact]
    public void StrokesNotAskedForAreGiven()
    {
        Assert.Equal(ReferenceStrokeLook.Given, ReferenceStrokes.LookOf(Drawing(), 0, 0, false, false));
    }

    [Fact]
    public void WrittenStrokesAreDrawnAndTheRestHidden()
    {
        Assert.Equal(ReferenceStrokeLook.Drawn, ReferenceStrokes.LookOf(Drawing(), 1, 1, false, false));
        Assert.Equal(ReferenceStrokeLook.Hidden, ReferenceStrokes.LookOf(Drawing(), 2, 1, false, false));
    }

    [Fact]
    public void TracingShowsTheStrokesStillToWrite()
    {
        Assert.Equal(ReferenceStrokeLook.Traced, ReferenceStrokes.LookOf(Drawing(isTraced: true), 2, 1, false, false));
    }

    [Fact]
    public void AFinishedFreehandDrawingRevealsTheModel()
    {
        Assert.Equal(ReferenceStrokeLook.Revealed, ReferenceStrokes.LookOf(Drawing("when-finished"), 1, 0, false, true));
    }

    [Fact]
    public void TheNextStrokeFollowsTheAskedOrder()
    {
        Assert.Equal(2, ReferenceStrokes.NextStrokeToDraw(Drawing(), 1, 0));
        Assert.Null(ReferenceStrokes.NextStrokeToDraw(Drawing(), 2, 0));
    }

    [Fact]
    public void FreehandStaysOnTheLastStrokeOnceAllAreWritten()
    {
        Assert.Equal(2, ReferenceStrokes.NextStrokeToDraw(Drawing("when-finished"), 0, 5));
    }
}
