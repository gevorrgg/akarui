using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace Akarui.Windows.Views.Questions;

/// <summary>The kanji is drawn with one stroke out of order. Which one?</summary>
public sealed class StrokeOrderView : QuestionView
{
    private readonly StrokeOrderQuestion question;
    private readonly StrokePresentation? strokes;
    private readonly StrokeCanvas canvas;
    private readonly List<ShapePath> strokePaths = [];
    private readonly List<ShapePath> tapTargets = [];
    private readonly Button replayButton;
    private CancellationTokenSource? animation;

    public StrokeOrderView(QuestionContext context) : base(context)
    {
        question = (StrokeOrderQuestion)context.Question;
        strokes = context.FindStrokes(question.Symbol);
        canvas = new StrokeCanvas(Theme, Theme.CanvasSize) { HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetName(canvas, "Tap the stroke that is out of order");
        canvas.AddGrid();

        if (strokes is not null)
        {
            AddStrokes(strokes);
        }

        var surface = Ui.Surface(canvas, Theme.Surface, Theme.OptionRadius, 0);
        surface.HorizontalAlignment = HorizontalAlignment.Center;

        replayButton = Ui.ToolButton(Glyphs.Play, "Play again", (_, _) => _ = PlayAsync());
        replayButton.HorizontalAlignment = HorizontalAlignment.Center;
        Content = Ui.Column(12, surface, replayButton);
        Loaded += (_, _) => _ = PlayAsync();
    }

    private void AddStrokes(StrokePresentation presentation)
    {
        for (var index = 0; index < presentation.Paths.Count; index++)
        {
            strokePaths.Add(canvas.AddStroke(presentation.Paths[index], Theme.Ink));
        }

        // Wide, invisible copies on top, so that thin strokes are easy to tap.
        for (var index = 0; index < presentation.Paths.Count; index++)
        {
            var strokeIndex = index;
            var target = canvas.AddStroke(presentation.Paths[index], Microsoft.UI.Colors.Transparent, 11);
            AutomationProperties.SetName(target, $"Stroke {index + 1}");
            target.Tapped += async (_, _) => await ChooseStrokeAsync(strokeIndex);
            tapTargets.Add(target);
        }
    }

    private async Task ChooseStrokeAsync(int strokeIndex)
    {
        if (!IsAnswered)
        {
            await SubmitAsync(Answers.StrokeOrder(strokeIndex));
        }
    }

    /// <summary>Plays the strokes in the shown (wrong) order, or after the answer in the right one.</summary>
    private async Task PlayAsync()
    {
        if (strokes is null)
        {
            return;
        }

        animation?.Cancel();
        var cancellation = new CancellationTokenSource();
        animation = cancellation;

        var order = IsAnswered ? Enumerable.Range(0, strokes.Paths.Count).ToList() : question.ShownOrder.ToList();
        var pathsInOrder = order.Select(index => strokePaths[index]).ToList();
        var lengthsInOrder = order.Select(index => StrokeCanvas.MeasureLength(strokes.Points[index])).ToList();
        await StrokeCanvas.AnimateStrokesAsync(pathsInOrder, lengthsInOrder, Theme.UsesAnimations, cancellation.Token);
    }

    public override void Stop() => animation?.Cancel();

    public override void ShowResult(Feedback feedback)
    {
        foreach (var target in tapTargets)
        {
            target.IsHitTestVisible = false;
        }

        foreach (var swappedStroke in question.SwappedStrokes)
        {
            strokePaths[swappedStroke].Stroke = new SolidColorBrush(feedback.IsPassed ? Theme.Good : Theme.Accent);
        }

        replayButton.Content = Ui.Row(6, Ui.Icon(Glyphs.Play, 14), new TextBlock { Text = "Play the right order" });
        _ = PlayAsync();
    }
}
