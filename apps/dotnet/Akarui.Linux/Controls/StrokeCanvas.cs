using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>Something the stroke canvas draws. Items are kept and drawn again on every frame.</summary>
public abstract class CanvasItem
{
    public double Opacity { get; set; } = 1;
    public abstract void Draw(Cairo.Context context);
}

/// <summary>One KanjiVG stroke. Progress below 1 draws only its beginning, for animation.</summary>
public sealed class ModelStroke(IReadOnlyList<PathCommand> commands, double length, Rgba color, double width) : CanvasItem
{
    public Rgba Color { get; set; } = color;
    public double Width { get; } = width;
    public double Length { get; } = length;
    public double Progress { get; set; } = 1;

    public override void Draw(Cairo.Context context)
    {
        var isHidden = Opacity <= 0 || Progress <= 0;

        if (isHidden)
        {
            return;
        }

        StrokeCanvas.TracePath(context, commands);
        Color.WithAlpha(Color.Alpha * Opacity).Use(context);
        StrokeCanvas.UseRoundPen(context, Width);

        var isPartial = Progress < 1;

        if (isPartial)
        {
            // A dash as long as the drawn part, then a gap longer than the whole stroke.
            var visibleLength = Length * Progress;
            context.SetDash([visibleLength, Length * 4], 0);
        }

        context.Stroke();
        context.SetDash([], 0);
    }
}

/// <summary>One shape of a picture. Without a fill, only its outline is drawn.</summary>
public sealed class PictureArea(IReadOnlyList<PathCommand> commands, Rgba outline, Rgba? fill, double outlineWidth) : CanvasItem
{
    public override void Draw(Cairo.Context context)
    {
        StrokeCanvas.TracePath(context, commands);

        if (fill is { } color)
        {
            color.Use(context);
            context.FillPreserve();
        }

        outline.Use(context);
        StrokeCanvas.UseRoundPen(context, outlineWidth);
        context.Stroke();
    }
}

/// <summary>A line through points, as the learner drew it.</summary>
public sealed class InkLine(Rgba color, double width) : CanvasItem
{
    public List<StrokePoint> Points { get; } = [];
    public Rgba Color { get; set; } = color;

    public override void Draw(Cairo.Context context)
    {
        if (Points.Count == 0)
        {
            return;
        }

        context.MoveTo(Points[0].X, Points[0].Y);

        for (var index = 1; index < Points.Count; index++)
        {
            var point = InkPreview.At(Points, index);
            context.LineTo(point.X, point.Y);
        }

        var isSinglePoint = Points.Count == 1;

        if (isSinglePoint)
        {
            context.LineTo(Points[0].X + 0.01, Points[0].Y);
        }

        Color.WithAlpha(Color.Alpha * Opacity).Use(context);
        StrokeCanvas.UseRoundPen(context, width);
        context.Stroke();
    }
}

/// <summary>The faint cross of writing paper; the rounded surface around the canvas is its frame.</summary>
public sealed class PaperGrid(Rgba color) : CanvasItem
{
    public override void Draw(Cairo.Context context)
    {
        color.Use(context);
        context.LineWidth = 0.5;
        context.SetDash([4, 4], 0);
        context.MoveTo(54.5, 4);
        context.LineTo(54.5, 105);
        context.MoveTo(4, 54.5);
        context.LineTo(105, 54.5);
        context.Stroke();
        context.SetDash([], 0);
    }
}

/// <summary>A dot where a stroke starts and an arrow the way it goes.</summary>
public sealed class DirectionMark(IReadOnlyList<StrokePoint> strokePoints, Rgba color) : CanvasItem
{
    public override void Draw(Cairo.Context context)
    {
        var start = strokePoints[0];
        var aheadIndex = Math.Min(strokePoints.Count - 1, (int)Math.Ceiling(strokePoints.Count / 3.0));
        var ahead = strokePoints[aheadIndex];
        var angle = Math.Atan2(ahead.Y - start.Y, ahead.X - start.X);

        color.Use(context);
        context.Arc(start.X, start.Y, 3.6, 0, 2 * Math.PI);
        context.Fill();

        context.Save();
        context.Translate(start.X, start.Y);
        context.Rotate(angle);
        context.MoveTo(7, 0);
        context.LineTo(16, 0);
        context.MoveTo(12.5, -3.5);
        context.LineTo(16, 0);
        context.LineTo(12.5, 3.5);
        StrokeCanvas.UseRoundPen(context, 1.6);
        context.Stroke();
        context.Restore();
    }
}

/// <summary>The number of each stroke, near where it starts.</summary>
public sealed class StrokeNumbers(IReadOnlyList<StrokePoint> positions, Rgba color) : CanvasItem
{
    public override void Draw(Cairo.Context context)
    {
        color.Use(context);
        context.SelectFontFace("sans-serif", Cairo.FontSlant.Normal, Cairo.FontWeight.Normal);
        context.SetFontSize(7);

        for (var index = 0; index < positions.Count; index++)
        {
            var position = positions[index];
            context.MoveTo(position.X, position.Y);
            context.ShowText((index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}

/// <summary>
/// Draws in the 109 by 109 box of KanjiVG, scaled to the size on screen: the reference strokes,
/// the learner's ink, and the marks that help. Items are drawn in the order they were added.
/// </summary>
public sealed class StrokeCanvas
{
    private readonly List<CanvasItem> items = [];

    public StrokeCanvas(double size)
    {
        Size = size;
        DrawingScale = size / Theme.ModelBox;
        Area = Gtk.DrawingArea.New();
        Area.SetContentWidth((int)size);
        Area.SetContentHeight((int)size);
        Area.SetHalign(Gtk.Align.Center);
        Area.SetValign(Gtk.Align.Center);
        Area.SetDrawFunc((_, context, _, _) => DrawItems(context));
    }

    public Gtk.DrawingArea Area { get; }
    public double Size { get; }
    public double DrawingScale { get; }

    public void Clear()
    {
        items.Clear();
        Redraw();
    }

    public T Add<T>(T item) where T : CanvasItem
    {
        items.Add(item);
        Redraw();

        return item;
    }

    public void Remove(CanvasItem? item)
    {
        if (item is not null && items.Remove(item))
        {
            Redraw();
        }
    }

    public void Redraw() => Area.QueueDraw();

    public void AddGrid(Theme theme) => Add(new PaperGrid(theme.Ghost));

    public ModelStroke AddStroke(string pathData, IReadOnlyList<StrokePoint> points, Rgba color, double width = Theme.ModelStrokeWidth)
    {
        var commands = SvgPath.Parse(pathData);
        var length = MeasureLength(points);

        return Add(new ModelStroke(commands, length, color, width));
    }

    /// <summary>Adds one shape of a picture. Without a fill, only its outline is drawn.</summary>
    public void AddShape(string pathData, Rgba outline, Rgba? fill, double outlineWidth)
    {
        Add(new PictureArea(SvgPath.Parse(pathData), outline, fill, outlineWidth));
    }

    public InkLine AddInk(IEnumerable<StrokePoint> points, Rgba color, double width = Theme.InkWidth)
    {
        var ink = new InkLine(color, width);
        ink.Points.AddRange(points);

        return Add(ink);
    }

    private void DrawItems(Cairo.Context context)
    {
        context.Scale(DrawingScale, DrawingScale);

        foreach (var item in items)
        {
            item.Draw(context);
        }
    }

    public static void TracePath(Cairo.Context context, IReadOnlyList<PathCommand> commands)
    {
        foreach (var command in commands)
        {
            switch (command.Kind)
            {
                case PathCommandKind.MoveTo:
                    context.MoveTo(command.X, command.Y);
                    break;
                case PathCommandKind.LineTo:
                    context.LineTo(command.X, command.Y);
                    break;
                case PathCommandKind.CurveTo:
                    context.CurveTo(command.X1, command.Y1, command.X2, command.Y2, command.X, command.Y);
                    break;
                case PathCommandKind.Close:
                    context.ClosePath();
                    break;
            }
        }
    }

    public static void UseRoundPen(Cairo.Context context, double width)
    {
        context.LineWidth = width;
        context.LineCap = Cairo.LineCap.Round;
        context.LineJoin = Cairo.LineJoin.Round;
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
    public async Task AnimateStrokesAsync(IReadOnlyList<ModelStroke> strokes, bool usesAnimations, CancellationToken cancellation)
    {
        foreach (var stroke in strokes)
        {
            stroke.Progress = usesAnimations ? 0 : 1;
        }

        Redraw();

        if (!usesAnimations)
        {
            return;
        }

        foreach (var stroke in strokes)
        {
            if (cancellation.IsCancellationRequested)
            {
                break;
            }

            await AnimateOneStrokeAsync(stroke, cancellation);
        }

        foreach (var stroke in strokes)
        {
            stroke.Progress = 1;
        }

        Redraw();
    }

    private async Task AnimateOneStrokeAsync(ModelStroke stroke, CancellationToken cancellation)
    {
        const int FrameMilliseconds = 16;
        var durationMilliseconds = Math.Clamp(stroke.Length * Theme.StrokeMillisecondsPerUnit, 140, 900);
        var clock = System.Diagnostics.Stopwatch.StartNew();

        while (clock.ElapsedMilliseconds < durationMilliseconds && !cancellation.IsCancellationRequested)
        {
            var linearProgress = clock.ElapsedMilliseconds / durationMilliseconds;
            // Sine ease in and out, like the other apps.
            stroke.Progress = (1 - Math.Cos(Math.PI * linearProgress)) / 2;
            Redraw();
            await Task.Delay(FrameMilliseconds, CancellationToken.None);
        }

        stroke.Progress = 1;
        Redraw();
        await Task.Delay(90, CancellationToken.None);
    }
}
