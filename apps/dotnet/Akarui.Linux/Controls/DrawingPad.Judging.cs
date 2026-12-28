using System.Text.Json;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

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
            messageText.SetText(feedback);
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
}
