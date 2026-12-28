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

/// <summary>Judging: the engine checks each stroke as it is written, or the whole drawing in freehand mode.</summary>
public sealed partial class DrawingPad
{
    // Guided drawing: the engine judges each stroke

    private async Task JudgeStrokeAsync(List<StrokePoint> points)
    {
        isBusy = true;

        try
        {
            var verdict = await app.Engine.SendAsync<StrokeVerdict>("drawing.stroke", new { points });
            drawnCount = verdict.DrawnCount;
            var feedback = verdict.IsAccepted && drawing.IsTraced && !verdict.IsFinished
                ? $"Stroke {drawnCount + 1} of {drawing.StrokesToDraw.Count}"
                : verdict.Message;
            messageText.Text = feedback;
            BuildTools();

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
        if (isBusy || IsDisabled)
        {
            return;
        }

        isBusy = true;
        FreehandResult result;
        try
        {
            result = await app.Engine.SendAsync<FreehandResult>("drawing.check", new { strokes = freehandStrokes });
        }
        finally
        {
            isBusy = false;
        }

        // A multi-part exam is still unanswered. Never flash the model or colour individual strokes.
        if (deferFeedback && onFinished is not null)
        {
            isFinished = true;
            await onFinished(result.Drawing);
            return;
        }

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
}
