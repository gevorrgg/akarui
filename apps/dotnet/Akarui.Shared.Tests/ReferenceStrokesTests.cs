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
    public void SmoothingLeavesRawInkEndpointsAndHooksIntact()
    {
        StrokePoint[] points = [new(0, 0), new(3, 1), new(6, 0), new(6, 4)];
        var preview = Enumerable.Range(0, points.Length).Select(index => InkPreview.At(points, index)).ToList();
        Assert.Same(points[0], preview[0]);
        Assert.Same(points[^1], preview[^1]);
        Assert.Same(points[2], preview[2]);
        Assert.Equal(new StrokePoint(3, 0.5), preview[1]);
        Assert.Equal(new StrokePoint(3, 1), points[1]);
    }

    [Fact]
    public async Task ACombinedSoundIsTracedThenWrittenOnAGridWithoutAModel()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        await engine.SendAsync("session.start", new { symbols = new[] { "きゃ" } });
        await engine.SendAsync("session.continue");
        var guided = await engine.SendAsync<DrawingState>("drawing.start");

        Assert.Equal("きゃ", guided.Symbol);
        Assert.True(guided.AllowsHints);
        Assert.NotEmpty(guided.StrokesToDraw);
        var firstStroke = guided.Strokes.Points[guided.StrokesToDraw[0]];
        var accepted = await engine.SendAsync<StrokeVerdict>("drawing.stroke", new { points = firstStroke });
        Assert.True(accepted.IsAccepted);
        var undone = await engine.SendAsync<RestartResult>("drawing.undo");
        Assert.Equal(0, undone.DrawnCount);
        Assert.Equal(guided.NextStrokeIndex, undone.NextStrokeIndex);
        StrokeVerdict? verdict = null;

        foreach (var index in guided.StrokesToDraw)
        {
            Assert.Equal(ReferenceStrokeLook.Traced, ReferenceStrokes.LookOf(guided, index, 0, false, false));
            verdict = await engine.SendAsync<StrokeVerdict>("drawing.stroke", new { points = guided.Strokes.Points[index] });
            Assert.True(verdict.IsAccepted);
        }

        Assert.NotNull(verdict);
        Assert.NotNull(verdict.FinishedDrawing);
        await engine.SendAsync("session.answer", new { answer = verdict.FinishedDrawing });
        await engine.SendAsync("session.continue");
        var independent = await engine.SendAsync<DrawingState>("drawing.start");

        Assert.Equal(guided.Symbol, independent.Symbol);
        Assert.True(independent.IsFreehand);
        Assert.True(independent.AllowsHints);
        Assert.True(independent.ShowsGrid);
        Assert.False(independent.ShowsDirection);
        Assert.Equal(guided.StrokesToDraw, independent.StrokesToDraw);
        Assert.All(independent.StrokesToDraw, index =>
            Assert.Equal(ReferenceStrokeLook.Hidden, ReferenceStrokes.LookOf(independent, index, 0, false, false)));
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
