using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace Akarui.Windows.Controls;

/// <summary>
/// A square that shows KanjiVG strokes in their 109 by 109 box, scaled to any size: the reference
/// drawing, the writing grid, the learner's ink, and stroke-by-stroke animation in the right order.
/// </summary>
public sealed class StrokeCanvas : Grid
{
    // Pinned to the top left: it is scaled from there, so centring it first would shift everything.
    private readonly Canvas strokeLayer = new()
    {
        Width = Theme.ModelBox,
        Height = Theme.ModelBox,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
    };
    private readonly Theme theme;

    public StrokeCanvas(Theme theme, double size)
    {
        this.theme = theme;
        Width = size;
        Height = size;
        DrawingScale = size / Theme.ModelBox;
        strokeLayer.RenderTransform = new ScaleTransform { ScaleX = DrawingScale, ScaleY = DrawingScale };
        Children.Add(strokeLayer);
    }

    public double DrawingScale { get; }

    public Canvas Layer => strokeLayer;

    /// <summary>
    /// The faint cross that writing paper has. The rounded surface around the canvas is its frame;
    /// a second, inner frame made its corners look sharp.
    /// </summary>
    public void AddGrid()
    {
        var gridBrush = new SolidColorBrush(theme.Ghost);
        strokeLayer.Children.Add(CreateDashedLine(new Point(54.5, 4), new Point(54.5, 105), gridBrush));
        strokeLayer.Children.Add(CreateDashedLine(new Point(4, 54.5), new Point(105, 54.5), gridBrush));
    }

    private static Line CreateDashedLine(Point from, Point to, Brush brush)
    {
        return new Line
        {
            X1 = from.X,
            Y1 = from.Y,
            X2 = to.X,
            Y2 = to.Y,
            Stroke = brush,
            StrokeThickness = 0.5,
            StrokeDashArray = [4, 4],
        };
    }

    /// <summary>Adds one stroke of the reference drawing.</summary>
    public ShapePath AddStroke(string pathData, Color color, double width = Theme.ModelStrokeWidth, double opacity = 1)
    {
        var path = new ShapePath
        {
            Data = ParseGeometry(pathData),
            Stroke = new SolidColorBrush(color),
            StrokeThickness = width,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Opacity = opacity,
        };

        strokeLayer.Children.Add(path);

        return path;
    }

    /// <summary>Adds one shape of a picture. Without a fill, only its outline is drawn.</summary>
    public void AddShape(string pathData, Color outline, Color? fill, double outlineWidth)
    {
        var shape = AddStroke(pathData, outline, outlineWidth);

        if (fill is { } color)
        {
            shape.Fill = new SolidColorBrush(color);
        }
    }

    /// <summary>Adds a line through the points, as drawn by the learner.</summary>
    public Polyline AddInk(IEnumerable<StrokePoint> points, Color color, double width = Theme.InkWidth)
    {
        var ink = CreateInkLine(color, width);

        foreach (var point in points)
        {
            ink.Points.Add(new Point(point.X, point.Y));
        }

        strokeLayer.Children.Add(ink);

        return ink;
    }

    public static Polyline CreateInkLine(Color color, double width = Theme.InkWidth)
    {
        return new Polyline
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = width,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
        };
    }

    /// <summary>A dot where the stroke starts and an arrow the way it goes.</summary>
    public void AddDirectionMark(IReadOnlyList<StrokePoint> strokePoints)
    {
        var start = strokePoints[0];
        var aheadIndex = Math.Min(strokePoints.Count - 1, (int)Math.Ceiling(strokePoints.Count / 3.0));
        var ahead = strokePoints[aheadIndex];
        var angleInDegrees = Math.Atan2(ahead.Y - start.Y, ahead.X - start.X) * 180 / Math.PI;
        var markBrush = new SolidColorBrush(theme.Accent);

        var dot = new Ellipse { Width = 7.2, Height = 7.2, Fill = markBrush };
        Canvas.SetLeft(dot, start.X - 3.6);
        Canvas.SetTop(dot, start.Y - 3.6);

        var arrowTransform = new TransformGroup();
        arrowTransform.Children.Add(new RotateTransform { Angle = angleInDegrees });
        arrowTransform.Children.Add(new TranslateTransform { X = start.X, Y = start.Y });

        var arrow = new ShapePath
        {
            Data = ParseGeometry("M7 0h9M12.5-3.5L16 0l-3.5 3.5"),
            Stroke = markBrush,
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            RenderTransform = arrowTransform,
        };

        strokeLayer.Children.Add(dot);
        strokeLayer.Children.Add(arrow);
    }

    public static Geometry ParseGeometry(string pathData)
    {
        return (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), pathData);
    }

    /// <summary>The length of a stroke, measured along its points.</summary>
    public static double MeasureLength(IReadOnlyList<StrokePoint> points)
    {
        var length = 0.0;

        for (var index = 1; index < points.Count; index++)
        {
            var deltaX = points[index].X - points[index - 1].X;
            var deltaY = points[index].Y - points[index - 1].Y;
            length += Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
        }

        return Math.Max(length, 1);
    }

    /// <summary>
    /// Draws the strokes one after another, the way a brush would. Without animations, they simply
    /// appear. Returns when the last stroke is complete or the drawing was cancelled.
    /// </summary>
    public static async Task AnimateStrokesAsync(
        IReadOnlyList<ShapePath> paths,
        IReadOnlyList<double> lengths,
        bool usesAnimations,
        CancellationToken cancellation)
    {
        foreach (var path in paths)
        {
            path.Opacity = usesAnimations ? 0 : 1;
        }

        if (!usesAnimations)
        {
            return;
        }

        for (var index = 0; index < paths.Count; index++)
        {
            if (cancellation.IsCancellationRequested)
            {
                ShowAll(paths);

                return;
            }

            await AnimateOneStrokeAsync(paths[index], lengths[index], cancellation);
        }
    }

    private static void ShowAll(IReadOnlyList<ShapePath> paths)
    {
        foreach (var path in paths)
        {
            path.Opacity = 1;
            path.StrokeDashArray = null;
        }
    }

    private static async Task AnimateOneStrokeAsync(ShapePath path, double length, CancellationToken cancellation)
    {
        // Dash lengths count in stroke widths, so the stroke's length is converted to them.
        var lengthInWidths = (length / path.StrokeThickness) + 1;
        path.StrokeDashArray = [lengthInWidths, lengthInWidths];
        path.StrokeDashOffset = lengthInWidths;
        path.Opacity = 1;

        var duration = TimeSpan.FromMilliseconds(Math.Clamp(length * Theme.StrokeMillisecondsPerUnit, 140, 900));
        var animation = new DoubleAnimation
        {
            From = lengthInWidths,
            To = 0,
            Duration = duration,
            EnableDependentAnimation = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };

        Storyboard.SetTarget(animation, path);
        Storyboard.SetTargetProperty(animation, "StrokeDashOffset");
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);

        var finished = new TaskCompletionSource();
        storyboard.Completed += (_, _) => finished.TrySetResult();
        storyboard.Begin();

        using (cancellation.Register(() => finished.TrySetResult()))
        {
            await finished.Task;
        }

        storyboard.Stop();
        path.StrokeDashArray = null;
        await Task.Delay(90, CancellationToken.None);
    }
}
