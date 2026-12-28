using System.Text.Json;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>
/// Where the learner writes a character with mouse, pen or finger. The engine judges every stroke
/// (or the whole drawing in freehand mode) against the KanjiVG strokes: their order, direction and
/// shape. The pad only draws what the engine decided.
/// </summary>
/// <remarks>
/// This file builds the pad, draws the reference strokes and offers the tools; DrawingPad.Pointer
/// turns pointer movements into ink, and DrawingPad.Judging sends strokes to the engine.
/// </remarks>
public sealed partial class DrawingPad
{
    private const int MissedInkMilliseconds = 380;
    private const int DelayBeforeFinishing = 250;
    private const int DelayBeforeClearing = 1200;

    private readonly AppState app;
    private readonly DrawingState drawing;
    private readonly Func<JsonElement, Task>? onFinished;
    private readonly bool deferFeedback;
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
    private bool isShownAsRight;
    private bool showsComparison;
    private CancellationTokenSource? hintAnimation;

    public DrawingPad(AppState app, DrawingState drawing, bool isLocked, Func<JsonElement, Task>? onFinished, bool deferFeedback = false)
    {
        this.app = app;
        this.drawing = drawing;
        this.onFinished = onFinished;
        this.deferFeedback = deferFeedback;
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

    /// <summary>Stops taking strokes and, when the drawing was right, shows it in green.</summary>
    public void ShowResult(bool isRight)
    {
        isShownAsRight = isRight;
        showsComparison = true;
        Lock();
    }

    private Gtk.Widget CreateInputSurface()
    {
        var frame = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        frame.AddCssClass("surface");
        frame.SetHalign(Gtk.Align.Center);
        frame.SetOverflow(Gtk.Overflow.Hidden);
        frame.Append(canvas.Area);
        frame.SetTooltipText(drawing.IsPractice ? $"Drawing area for {drawing.Symbol}" : "Drawing area");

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

    /// <summary>The colour and opacity of a reference stroke, from how the shared rules say it is shown.</summary>
    private (Rgba Color, double Opacity) DescribeModelStroke(int strokeIndex)
    {
        var look = ReferenceStrokes.LookOf(drawing, strokeIndex, drawnCount, IsLocked, isFinished);

        if (look == ReferenceStrokeLook.Traced && drawing.AllowsHints &&
            ReferenceStrokes.NextStrokeToDraw(drawing, drawnCount, freehandStrokes.Count) == strokeIndex)
        {
            return (theme.Accent, 0.52);
        }

        return look switch
        {
            ReferenceStrokeLook.Given => (theme.Muted, 1),
            ReferenceStrokeLook.Drawn => (isShownAsRight ? theme.Good : theme.Ink, 1),
            ReferenceStrokeLook.Revealed => (theme.Muted, 0.55),
            ReferenceStrokeLook.Traced => (theme.Ink, Theme.GhostOpacity),
            _ => (theme.Ink, 0),
        };
    }

    /// <summary>An arrow on the stroke to write next, when the learner asked to see directions.</summary>
    private void RedrawDirectionMark()
    {
        canvas.Remove(directionMark);
        directionMark = null;
        var showsDirection = drawing.AllowsHints && drawing.ShowsDirection && !IsDisabled;
        var nextStrokeIndex = ReferenceStrokes.NextStrokeToDraw(drawing, drawnCount, freehandStrokes.Count);

        if (showsDirection && nextStrokeIndex is int strokeIndex)
        {
            directionMark = canvas.Add(new DirectionMark(drawing.Strokes.Points[strokeIndex], theme.Accent));
        }
    }

    private void BuildTools()
    {
        Ui.RemoveAllChildren(tools);

        if (showsComparison || (drawing.IsPractice && isFinished))
        {
            tools.Append(Ui.ToolButton(Ui.Icons.Play, "Stroke order", async () => await ReplayAsync()));
        }

        if (IsLocked)
        {
            return;
        }

        var canStartOver = drawing.IsPractice || !IsDisabled;

        if (!IsDisabled && drawing.AllowsHints)
        {
            tools.Append(Ui.ToolButton(Ui.Icons.Hint, "Hint", async () => await AskForHintAsync()));
        }

        if (!IsDisabled)
        {
            var undo = Ui.ToolButton(Ui.Icons.Undo, "Undo", async () => await UndoAsync());
            undo.SetSensitive(drawnCount > 0 || freehandStrokes.Count > 0);
            tools.Append(undo);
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

    /// <summary>Replay is available for comparison after grading, never as a guide on a blank pad.</summary>
    private async Task ReplayAsync()
    {
        hintAnimation?.Cancel();
        var playback = new CancellationTokenSource();
        hintAnimation = playback;
        await canvas.AnimateStrokesAsync(modelStrokes, theme.UsesAnimations, playback.Token);
        RedrawModel();
    }

    private async Task UndoAsync()
    {
        if (IsDisabled || isBusy || liveInk is not null)
        {
            return;
        }

        if (drawing.IsFreehand)
        {
            UndoFreehandStroke();
            return;
        }

        isBusy = true;
        try
        {
            hintAnimation?.Cancel();
            var result = await app.Engine.SendAsync<RestartResult>("drawing.undo");
            drawnCount = result.DrawnCount;
            messageText.SetText("");
            RedrawModel();
            BuildTools();
        }
        finally
        {
            isBusy = false;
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
        hintAnimation?.Cancel();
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
