using System.Text.Json;
using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace Akarui.Windows.Controls;

/// <summary>
/// Where the learner writes a character with mouse, pen or finger. The engine judges every stroke
/// (or the whole drawing in freehand mode) against the KanjiVG strokes: their order, direction and
/// shape. The pad only draws what the engine decided.
/// </summary>
public sealed class DrawingPad : UserControl
{
    private const int MissedInkMilliseconds = 380;
    private const int DelayBeforeFinishing = 250;
    private const int DelayBeforeClearing = 1200;

    private readonly AppState app;
    private readonly DrawingState drawing;
    private readonly Func<JsonElement, Task>? onFinished;
    private readonly Theme theme;
    private readonly StrokeCanvas canvas;
    private readonly Border inputSurface;
    private readonly TextBlock messageText;
    private readonly StackPanel tools = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly List<ShapePath> modelStrokes = [];
    private readonly List<Polyline> freehandInk = [];
    private readonly List<List<StrokePoint>> freehandStrokes = [];
    private readonly Canvas overlay = new();

    private Polyline? liveInk;
    private List<StrokePoint>? livePoints;
    private uint? livePointerId;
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

        canvas = new StrokeCanvas(theme, theme.CanvasSize);
        inputSurface = CreateInputSurface();
        messageText = Ui.Muted("", theme);
        messageText.HorizontalAlignment = HorizontalAlignment.Center;
        messageText.TextAlignment = TextAlignment.Center;
        messageText.MinHeight = 22;
        AutomationProperties.SetLiveSetting(messageText, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        DrawEverything();
        BuildTools();

        Content = Ui.Column(10, Ui.Centered(inputSurface), messageText, tools);
    }

    public bool IsLocked { get; private set; }

    /// <summary>Scrolls the pad into view and puts focus on its first tool, for keyboard users.</summary>
    public void BringIntoViewWithFocus()
    {
        StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.2, AnimationDesired = theme.UsesAnimations });
        var firstTool = tools.Children.OfType<Control>().FirstOrDefault();
        firstTool?.Focus(FocusState.Programmatic);
    }

    private bool IsDisabled => IsLocked || isFinished;

    /// <summary>Stops taking strokes, as when the question has been answered another way.</summary>
    public void Lock()
    {
        IsLocked = true;
        BuildTools();
        RedrawModel();
    }

    private Border CreateInputSurface()
    {
        var surface = new Border
        {
            Child = canvas,
            Background = new SolidColorBrush(theme.Surface),
            CornerRadius = new CornerRadius(Theme.OptionRadius),
            Width = theme.CanvasSize,
            Height = theme.CanvasSize,
            // Touch must draw instead of scrolling the page.
            ManipulationMode = ManipulationModes.All,
        };

        AutomationProperties.SetName(surface, $"Drawing area for {drawing.Symbol}");
        surface.PointerPressed += StartStroke;
        surface.PointerMoved += ContinueStroke;
        surface.PointerReleased += EndStroke;
        surface.PointerCanceled += CancelStroke;
        surface.PointerCaptureLost += CancelStroke;

        return surface;
    }

    // Drawing what there is

    private void DrawEverything()
    {
        canvas.Layer.Children.Clear();
        modelStrokes.Clear();

        if (drawing.ShowsGrid)
        {
            canvas.AddGrid();
        }

        foreach (var pathData in drawing.Strokes.Paths)
        {
            modelStrokes.Add(canvas.AddStroke(pathData, theme.Ink));
        }

        foreach (var ink in freehandInk)
        {
            canvas.Layer.Children.Add(ink);
        }

        canvas.Layer.Children.Add(overlay);
        RedrawModel();
    }

    /// <summary>Each reference stroke is hidden, faint, given or drawn, depending on progress.</summary>
    private void RedrawModel()
    {
        for (var strokeIndex = 0; strokeIndex < modelStrokes.Count; strokeIndex++)
        {
            var appearance = DescribeModelStroke(strokeIndex);
            var stroke = modelStrokes[strokeIndex];
            stroke.Opacity = appearance.Opacity;
            stroke.Stroke = new SolidColorBrush(appearance.Color);
        }

        RedrawDirectionMark();
    }

    private readonly record struct StrokeAppearance(Color Color, double Opacity);

    private StrokeAppearance DescribeModelStroke(int strokeIndex)
    {
        var position = IndexOf(drawing.StrokesToDraw, strokeIndex);
        var isGiven = position < 0;
        var isDrawn = !drawing.IsFreehand && position < drawnCount;
        var isRevealed = IsLocked || (drawing.IsFreehand && isFinished);

        if (isGiven)
        {
            return new StrokeAppearance(theme.Muted, 1);
        }

        if (isDrawn)
        {
            return new StrokeAppearance(theme.Ink, 1);
        }

        if (isRevealed)
        {
            return new StrokeAppearance(theme.Muted, 0.55);
        }

        if (drawing.IsTraced)
        {
            return new StrokeAppearance(theme.Ink, Theme.GhostOpacity);
        }

        return new StrokeAppearance(theme.Ink, 0);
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
        overlay.Children.Clear();
        var showsDirection = drawing.ShowsDirection && !IsDisabled;
        var nextStrokeIndex = FindNextStrokeIndex();

        if (showsDirection && nextStrokeIndex is int strokeIndex)
        {
            var markCanvas = new StrokeCanvas(theme, Theme.ModelBox);
            markCanvas.AddDirectionMark(drawing.Strokes.Points[strokeIndex]);
            overlay.Children.Add(markCanvas);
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
        tools.Children.Clear();

        if (IsLocked)
        {
            return;
        }

        var canStartOver = drawing.IsPractice || (drawing.IsFreehand && !IsDisabled);

        if (!IsDisabled)
        {
            tools.Children.Add(Ui.ToolButton(Glyphs.Hint, "Hint", async (_, _) => await AskForHintAsync()));
        }

        if (drawing.IsFreehand && !IsDisabled)
        {
            tools.Children.Add(Ui.ToolButton(Glyphs.Undo, "Undo", (_, _) => UndoFreehandStroke()));
        }

        if (canStartOver)
        {
            tools.Children.Add(Ui.ToolButton(Glyphs.Clear, "Clear", async (_, _) => await StartOverAsync()));
        }

        if (drawing.IsFreehand && !IsDisabled)
        {
            var checkButton = Ui.PrimaryButton("Check", async (_, _) => await CheckFreehandDrawingAsync());
            checkButton.IsEnabled = freehandStrokes.Count > 0;
            tools.Children.Add(checkButton);
        }
    }

    // Following the pointer

    private Point ToDrawingPoint(PointerPoint point)
    {
        return new Point(point.Position.X / canvas.DrawingScale, point.Position.Y / canvas.DrawingScale);
    }

    private void StartStroke(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(inputSurface);
        var isOtherMouseButton = args.Pointer.PointerDeviceType == PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed;
        var isAlreadyDrawing = livePointerId is not null;
        var cannotDraw = IsDisabled || isAlreadyDrawing || isOtherMouseButton || isBusy;

        if (cannotDraw)
        {
            return;
        }

        inputSurface.CapturePointer(args.Pointer);
        livePointerId = args.Pointer.PointerId;
        livePoints = [];
        liveInk = StrokeCanvas.CreateInkLine(theme.Accent);
        canvas.Layer.Children.Add(liveInk);
        AddLivePoint(ToDrawingPoint(point));
        args.Handled = true;
    }

    private void ContinueStroke(object sender, PointerRoutedEventArgs args)
    {
        var isLivePointer = livePointerId == args.Pointer.PointerId;

        if (!isLivePointer)
        {
            return;
        }

        // Points the system collected between two events, so fast strokes stay smooth.
        var pointsInOrder = args.GetIntermediatePoints(inputSurface).OrderBy(point => point.Timestamp);

        foreach (var point in pointsInOrder)
        {
            AddLivePoint(ToDrawingPoint(point));
        }

        args.Handled = true;
    }

    private void AddLivePoint(Point point)
    {
        var roundedPoint = new StrokePoint(Math.Round(point.X, 1), Math.Round(point.Y, 1));
        var lastPoint = livePoints!.Count > 0 ? livePoints[^1] : null;
        var isRepeat = lastPoint is not null && lastPoint.X == roundedPoint.X && lastPoint.Y == roundedPoint.Y;

        if (isRepeat)
        {
            return;
        }

        livePoints.Add(roundedPoint);
        liveInk!.Points.Add(new Point(roundedPoint.X, roundedPoint.Y));
    }

    private async void EndStroke(object sender, PointerRoutedEventArgs args)
    {
        var isLivePointer = livePointerId == args.Pointer.PointerId;

        if (!isLivePointer)
        {
            return;
        }

        var points = livePoints!;
        var ink = liveInk!;
        ResetLiveStroke();
        inputSurface.ReleasePointerCapture(args.Pointer);
        args.Handled = true;

        var isRealStroke = points.Count >= 2;

        if (!isRealStroke)
        {
            canvas.Layer.Children.Remove(ink);

            return;
        }

        if (drawing.IsFreehand)
        {
            KeepFreehandStroke(points, ink);
        }
        else
        {
            canvas.Layer.Children.Remove(ink);
            await JudgeStrokeAsync(points);
        }
    }

    private void CancelStroke(object sender, PointerRoutedEventArgs args)
    {
        var isLivePointer = livePointerId == args.Pointer.PointerId;

        if (isLivePointer)
        {
            canvas.Layer.Children.Remove(liveInk);
            ResetLiveStroke();
        }
    }

    private void ResetLiveStroke()
    {
        livePointerId = null;
        livePoints = null;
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
            messageText.Text = verdict.Message;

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
        canvas.Layer.Children.Remove(missedInk);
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

    private void KeepFreehandStroke(List<StrokePoint> points, Polyline ink)
    {
        ink.Stroke = new SolidColorBrush(theme.Ink);
        freehandStrokes.Add(points);
        freehandInk.Add(ink);
        BuildTools();
        RedrawDirectionMark();
    }

    private void UndoFreehandStroke()
    {
        if (freehandStrokes.Count == 0)
        {
            return;
        }

        var lastInk = freehandInk[^1];
        canvas.Layer.Children.Remove(lastInk);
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
            freehandInk[index].Stroke = new SolidColorBrush(isAccepted ? theme.Good : theme.Missed);
        }

        isFinished = true;
        messageText.Text = "";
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

        var hintPath = canvas.AddStroke(drawing.Strokes.Paths[strokeIndex], theme.Accent, Theme.InkWidth);
        var length = StrokeCanvas.MeasureLength(drawing.Strokes.Points[strokeIndex]);
        await StrokeCanvas.AnimateStrokesAsync([hintPath], [length], theme.UsesAnimations, cancellation.Token);

        if (!cancellation.IsCancellationRequested)
        {
            await Task.Delay(500);
        }

        canvas.Layer.Children.Remove(hintPath);
    }

    private async Task StartOverAsync()
    {
        await app.Engine.SendAsync<RestartResult>("drawing.restart");
        drawnCount = 0;
        isFinished = false;
        freehandStrokes.Clear();
        freehandInk.Clear();
        messageText.Text = "";
        DrawEverything();
        BuildTools();
    }
}
