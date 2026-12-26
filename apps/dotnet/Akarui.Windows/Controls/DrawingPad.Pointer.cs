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

/// <summary>Following the pointer: mouse, pen or finger movements become a stroke of ink.</summary>
public sealed partial class DrawingPad
{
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

        if (livePoints.Count > 2)
        {
            var index = livePoints.Count - 2;
            var pointOnScreen = InkPreview.At(livePoints, index);
            liveInk.Points[index] = new Point(pointOnScreen.X, pointOnScreen.Y);
        }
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
}
