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
/// <remarks>
/// This file builds the pad, draws the reference strokes and offers the tools; DrawingPad.Pointer
/// turns pointer movements into ink, and DrawingPad.Judging sends strokes to the engine.
/// </remarks>
public sealed partial class DrawingPad : UserControl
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

    /// <summary>Stops taking strokes and, when the drawing was right, shows it in green.</summary>
    public void ShowResult(bool isRight)
    {
        isShownAsRight = isRight;
        showsComparison = true;
        Lock();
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

        AutomationProperties.SetName(surface, drawing.IsPractice ? $"Drawing area for {drawing.Symbol}" : "Drawing area");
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

    /// <summary>The colour and opacity of a reference stroke, from how the shared rules say it is shown.</summary>
    private StrokeAppearance DescribeModelStroke(int strokeIndex)
    {
        var look = ReferenceStrokes.LookOf(drawing, strokeIndex, drawnCount, IsLocked, isFinished);

        if (look == ReferenceStrokeLook.Traced && drawing.AllowsHints &&
            ReferenceStrokes.NextStrokeToDraw(drawing, drawnCount, freehandStrokes.Count) == strokeIndex)
        {
            return new StrokeAppearance(theme.Accent, 0.52);
        }

        return look switch
        {
            ReferenceStrokeLook.Given => new StrokeAppearance(theme.Muted, 1),
            ReferenceStrokeLook.Drawn => new StrokeAppearance(isShownAsRight ? theme.Good : theme.Ink, 1),
            ReferenceStrokeLook.Revealed => new StrokeAppearance(theme.Muted, 0.55),
            ReferenceStrokeLook.Traced => new StrokeAppearance(theme.Ink, Theme.GhostOpacity),
            _ => new StrokeAppearance(theme.Ink, 0),
        };
    }

    /// <summary>An arrow on the stroke to write next, when the learner asked to see directions.</summary>
    private void RedrawDirectionMark()
    {
        overlay.Children.Clear();
        var showsDirection = drawing.AllowsHints && drawing.ShowsDirection && !IsDisabled;
        var nextStrokeIndex = ReferenceStrokes.NextStrokeToDraw(drawing, drawnCount, freehandStrokes.Count);

        if (showsDirection && nextStrokeIndex is int strokeIndex)
        {
            var markCanvas = new StrokeCanvas(theme, Theme.ModelBox);
            markCanvas.AddDirectionMark(drawing.Strokes.Points[strokeIndex]);
            overlay.Children.Add(markCanvas);
        }
    }

    private void BuildTools()
    {
        tools.Children.Clear();

        if (showsComparison || (drawing.IsPractice && isFinished))
        {
            tools.Children.Add(Ui.ToolButton(Glyphs.Play, "Stroke order", async (_, _) => await ReplayAsync()));
        }

        if (IsLocked)
        {
            return;
        }

        var canStartOver = drawing.IsPractice || !IsDisabled;

        if (!IsDisabled && drawing.AllowsHints)
        {
            tools.Children.Add(Ui.ToolButton(Glyphs.Hint, "Hint", async (_, _) => await AskForHintAsync()));
        }

        if (!IsDisabled)
        {
            var undo = Ui.ToolButton(Glyphs.Undo, "Undo", async (_, _) => await UndoAsync());
            undo.IsEnabled = drawnCount > 0 || freehandStrokes.Count > 0;
            tools.Children.Add(undo);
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

    /// <summary>Replay is available for comparison after grading, never as a guide on a blank pad.</summary>
    private async Task ReplayAsync()
    {
        hintAnimation?.Cancel();
        var playback = new CancellationTokenSource();
        hintAnimation = playback;
        var lengths = drawing.Strokes.Points.Select(StrokeCanvas.MeasureLength).ToList();
        await StrokeCanvas.AnimateStrokesAsync(modelStrokes, lengths, theme.UsesAnimations, playback.Token);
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
            messageText.Text = "";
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
        hintAnimation?.Cancel();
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
