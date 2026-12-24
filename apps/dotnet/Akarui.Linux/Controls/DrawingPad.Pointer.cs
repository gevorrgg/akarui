using System.Text.Json;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>Following the pointer: mouse, pen or finger movements become a stroke of ink.</summary>
public sealed partial class DrawingPad
{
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
}
