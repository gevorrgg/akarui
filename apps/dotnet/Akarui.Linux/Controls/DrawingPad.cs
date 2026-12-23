using System.Text.Json;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>
/// Where the learner writes a character with mouse, pen or finger. The engine judges every stroke
/// (or the whole drawing in freehand mode) against the KanjiVG strokes: their order, direction and
/// shape. The pad only draws what the engine decided.
/// </summary>
public sealed class DrawingPad
{
    private const int MissedInkMilliseconds = 380;
    private const int DelayBeforeFinishing = 250;
    private const int DelayBeforeClearing = 1200;

    private readonly AppState app;
    private readonly DrawingState drawing;
    private readonly Func<JsonElement, Task>? onFinished;
    private readonly Theme theme;
    private readonly StrokeCanvas canvas;
    private readonly Gtk.Label messageText;
    private readonly Gtk.Box tools = Ui.Row(8);
    private readonly List<ModelStroke> modelStrokes = [];
    private readonly List<InkLine> freehandInk = [];
    private readonly List<List<StrokePoint>> freehandStrokes = [];

    private InkLine? liveInk;
    private DirectionMark? directionMark;
    private (double X, double Y) dragStart;
    private int drawnCount;
    private bool isFinished;
    private bool isBusy;
    private CancellationTokenSource? hintAnimation;

    public DrawingPad(AppState app, DrawingState drawing, bool isLocked, Func<JsonElement, Task>? onFinished)
    {
        this.app = app;
        this.drawing = drawing;
        this.onFinished = onFinished;
        theme = app.Theme;
        IsLocked = isLocked;

        canvas = new StrokeCanvas(theme.CanvasSize);
        var surface = CreateInputSurface();
        messageText = Ui.Centered(Ui.Muted(""));
        messageText.SetSizeRequest(-1, 22);
        tools.SetHalign(Gtk.Align.Center);

        DrawEverything();
        BuildTools();

        Widget = Ui.Column(10, surface, messageText, tools);
    }

    public Gtk.Box Widget { get; }

    public bool IsLocked { get; private set; }

    private bool IsDisabled => IsLocked || isFinished;

    /// <summary>Puts focus on the pad's first tool, for keyboard users; the page scrolls to it.</summary>
    public void BringIntoViewWithFocus()
    {
        var firstTool = tools.GetFirstChild();
        firstTool?.GrabFocus();
    }

    /// <summary>Stops taking strokes, as when the question has been answered another way.</summary>
    public void Lock()
    {
        IsLocked = true;
        BuildTools();
        RedrawModel();
    }

    private Gtk.Widget CreateInputSurface()
    {
        var frame = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        frame.AddCssClass("surface");
        frame.SetHalign(Gtk.Align.Center);
        frame.SetOverflow(Gtk.Overflow.Hidden);
        frame.Append(canvas.Area);
        frame.SetTooltipText($"Drawing area for {drawing.Symbol}");

        // Mouse, touch and pen all arrive as drags. Claiming the touch sequence keeps a finger
        // from scrolling the page while it writes.
        var drag = Gtk.GestureDrag.New();
        drag.SetButton(0);
        drag.OnDragBegin += (gesture, args) =>
        {
            gesture.SetState(Gtk.EventSequenceState.Claimed);
            StartStroke(args.StartX, args.StartY);
        };
        drag.OnDragUpdate += (_, args) => ContinueStroke(args.OffsetX, args.OffsetY);
        drag.OnDragEnd += async (_, args) => await EndStrokeAsync(args.OffsetX, args.OffsetY);
        drag.OnCancel += (_, _) => CancelStroke();
        canvas.Area.AddController(drag);

        return frame;
    }

    // Drawing what there is

    private void DrawEverything()
    {
        canvas.Clear();
        modelStrokes.Clear();

        if (drawing.ShowsGrid)
        {
            canvas.AddGrid(theme);
        }

        for (var strokeIndex = 0; strokeIndex < drawing.Strokes.Paths.Count; strokeIndex++)
        {
            var path = drawing.Strokes.Paths[strokeIndex];
            var points = drawing.Strokes.Points[strokeIndex];
            modelStrokes.Add(canvas.AddStroke(path, points, theme.Ink));
        }

        foreach (var ink in freehandInk)
        {
            canvas.Add(ink);
        }

        RedrawModel();
    }

    /// <summary>Each reference stroke is hidden, faint, given or drawn, depending on progress.</summary>
    private void RedrawModel()
    {
        for (var strokeIndex = 0; strokeIndex < modelStrokes.Count; strokeIndex++)
        {
            var (color, opacity) = DescribeModelStroke(strokeIndex);
            var stroke = modelStrokes[strokeIndex];
            stroke.Color = color;
            stroke.Opacity = opacity;
        }

        RedrawDirectionMark();
        canvas.Redraw();
    }

    private (Rgba Color, double Opacity) DescribeModelStroke(int strokeIndex)
    {
        var position = IndexOf(drawing.StrokesToDraw, strokeIndex);
        var isGiven = position < 0;
        var isDrawn = !drawing.IsFreehand && position < drawnCount;
        var isRevealed = IsLocked || (drawing.IsFreehand && isFinished);

        if (isGiven)
        {
            return (theme.Muted, 1);
        }

        if (isDrawn)
        {
            return (theme.Ink, 1);
        }

        if (isRevealed)
        {
            return (theme.Muted, 0.55);
        }

        if (drawing.IsTraced)
        {
            return (theme.Ink, Theme.GhostOpacity);
        }

        return (theme.Ink, 0);
    }

    private static int IndexOf(IReadOnlyList<int> list, int value)
    {
        for (var index = 0; index < list.Count; index++)
        {
            if (list[index] == value)
            {
                return index;
            }
        }

        return -1;
    }

    private void RedrawDirectionMark()
    {
        canvas.Remove(directionMark);
        directionMark = null;
        var showsDirection = drawing.ShowsDirection && !IsDisabled;
        var nextStrokeIndex = FindNextStrokeIndex();

        if (showsDirection && nextStrokeIndex is int strokeIndex)
        {
            directionMark = canvas.Add(new DirectionMark(drawing.Strokes.Points[strokeIndex], theme.Accent));
        }
    }

    private int? FindNextStrokeIndex()
    {
        var position = drawing.IsFreehand
            ? Math.Min(freehandStrokes.Count, drawing.StrokesToDraw.Count - 1)
            : drawnCount;
        var isPastTheEnd = position >= drawing.StrokesToDraw.Count;

        return isPastTheEnd ? null : drawing.StrokesToDraw[position];
    }

    private void BuildTools()
    {
        Ui.RemoveAllChildren(tools);

        if (IsLocked)
        {
            return;
        }

        var canStartOver = drawing.IsPractice || (drawing.IsFreehand && !IsDisabled);

        if (!IsDisabled)
        {
            tools.Append(Ui.ToolButton(Ui.Icons.Hint, "Hint", async () => await AskForHintAsync()));
        }

        if (drawing.IsFreehand && !IsDisabled)
        {
            tools.Append(Ui.ToolButton(Ui.Icons.Undo, "Undo", UndoFreehandStroke));
        }

        if (canStartOver)
        {
            tools.Append(Ui.ToolButton(Ui.Icons.Clear, "Clear", async () => await StartOverAsync()));
        }

        if (drawing.IsFreehand && !IsDisabled)
        {
            var checkButton = Ui.PrimaryButton("Check", async () => await CheckFreehandDrawingAsync());
            checkButton.SetSensitive(freehandStrokes.Count > 0);
            tools.Append(checkButton);
        }
    }

    // Following the pointer

    private StrokePoint ToDrawingPoint(double x, double y)
    {
        var drawingX = Math.Round(x / canvas.DrawingScale, 1);
        var drawingY = Math.Round(y / canvas.DrawingScale, 1);

        return new StrokePoint(drawingX, drawingY);
    }

    private void StartStroke(double x, double y)
    {
        var isAlreadyDrawing = liveInk is not null;
        var cannotDraw = IsDisabled || isAlreadyDrawing || isBusy;

        if (cannotDraw)
        {
            return;
        }

        dragStart = (x, y);
        liveInk = canvas.Add(new InkLine(theme.Accent, Theme.InkWidth));
        AddLivePoint(x, y);
    }

    private void ContinueStroke(double offsetX, double offsetY)
    {
        if (liveInk is null)
        {
            return;
        }

        AddLivePoint(dragStart.X + offsetX, dragStart.Y + offsetY);
    }

    private void AddLivePoint(double x, double y)
    {
        var point = ToDrawingPoint(x, y);
        var points = liveInk!.Points;
        var lastPoint = points.Count > 0 ? points[^1] : null;
        var isRepeat = lastPoint is not null && lastPoint.X == point.X && lastPoint.Y == point.Y;

        if (isRepeat)
        {
            return;
        }

        points.Add(point);
        canvas.Redraw();
    }

    private async Task EndStrokeAsync(double offsetX, double offsetY)
    {
        if (liveInk is null)
        {
            return;
        }

        AddLivePoint(dragStart.X + offsetX, dragStart.Y + offsetY);
        var ink = liveInk;
        var points = ink.Points.ToList();
        liveInk = null;

        var isRealStroke = points.Count >= 2;

        if (!isRealStroke)
        {
            canvas.Remove(ink);

            return;
        }

        if (drawing.IsFreehand)
        {
            KeepFreehandStroke(points, ink);
        }
        else
        {
            canvas.Remove(ink);
            await JudgeStrokeAsync(points);
        }
    }

    private void CancelStroke()
    {
        canvas.Remove(liveInk);
        liveInk = null;
    }

    // Guided drawing: the engine judges each stroke

    private async Task JudgeStrokeAsync(List<StrokePoint> points)
    {
        isBusy = true;

        try
        {
            var verdict = await app.Engine.SendAsync<StrokeVerdict>("drawing.stroke", new { points });
            drawnCount = verdict.DrawnCount;
            messageText.SetText(verdict.Message);

            if (!verdict.IsAccepted)
            {
                await ShowMissedStrokeAsync(points);
            }

            if (verdict.HintStrokeIndex is int hintStrokeIndex)
            {
                _ = ShowHintAsync(hintStrokeIndex);
            }

            RedrawModel();

            if (verdict.FinishedDrawing is JsonElement finishedDrawing)
            {
                await FinishGuidedDrawingAsync(finishedDrawing);
            }
        }
        finally
        {
            isBusy = false;
        }
    }

    private async Task ShowMissedStrokeAsync(List<StrokePoint> points)
    {
        var missedInk = canvas.AddInk(points, theme.Missed);
        await Task.Delay(MissedInkMilliseconds);
        canvas.Remove(missedInk);
    }

    private async Task FinishGuidedDrawingAsync(JsonElement finishedDrawing)
    {
        isFinished = true;
        BuildTools();
        RedrawDirectionMark();
        await Task.Delay(DelayBeforeFinishing);

        if (onFinished is not null)
        {
            await onFinished(finishedDrawing);
        }

        if (drawing.ClearsAutomatically)
        {
            await Task.Delay(DelayBeforeClearing);
            await StartOverAsync();
        }
    }

    // Freehand drawing: judged when the learner is done

    private void KeepFreehandStroke(List<StrokePoint> points, InkLine ink)
    {
        ink.Color = theme.Ink;
        freehandStrokes.Add(points);
        freehandInk.Add(ink);
        BuildTools();
        RedrawDirectionMark();
        canvas.Redraw();
    }

    private void UndoFreehandStroke()
    {
        if (freehandStrokes.Count == 0)
        {
            return;
        }

        canvas.Remove(freehandInk[^1]);
        freehandInk.RemoveAt(freehandInk.Count - 1);
        freehandStrokes.RemoveAt(freehandStrokes.Count - 1);
        BuildTools();
        RedrawDirectionMark();
    }

    private async Task CheckFreehandDrawingAsync()
    {
        var result = await app.Engine.SendAsync<FreehandResult>("drawing.check", new { strokes = freehandStrokes });

        for (var index = 0; index < freehandInk.Count; index++)
        {
            var isAccepted = index < result.AcceptedStrokes.Count && result.AcceptedStrokes[index];
            freehandInk[index].Color = isAccepted ? theme.Good : theme.Missed;
        }

        isFinished = true;
        messageText.SetText("");
        BuildTools();
        RedrawModel();

        if (onFinished is not null)
        {
            await onFinished(result.Drawing);
        }
    }

    // Help

    private async Task AskForHintAsync()
    {
        if (IsDisabled)
        {
            return;
        }

        var hint = await app.Engine.SendAsync<HintResult>("drawing.hint", new { freehandStrokeCount = freehandStrokes.Count });

        if (hint.HintStrokeIndex is int strokeIndex)
        {
            await ShowHintAsync(strokeIndex);
        }
    }

    /// <summary>Draws the stroke in the accent colour, the way it goes, then takes it away.</summary>
    private async Task ShowHintAsync(int strokeIndex)
    {
        hintAnimation?.Cancel();
        var cancellation = new CancellationTokenSource();
        hintAnimation = cancellation;

        var path = drawing.Strokes.Paths[strokeIndex];
        var points = drawing.Strokes.Points[strokeIndex];
        var hintStroke = canvas.AddStroke(path, points, theme.Accent, Theme.InkWidth);
        await canvas.AnimateStrokesAsync([hintStroke], theme.UsesAnimations, cancellation.Token);

        if (!cancellation.IsCancellationRequested)
        {
            await Task.Delay(500);
        }

        canvas.Remove(hintStroke);
    }

    private async Task StartOverAsync()
    {
        await app.Engine.SendAsync<RestartResult>("drawing.restart");
        drawnCount = 0;
        isFinished = false;
        freehandStrokes.Clear();
        freehandInk.Clear();
        messageText.SetText("");
        DrawEverything();
        BuildTools();
    }
}
