using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Akarui.Windows.Controls;

/// <summary>Lays children out left to right and starts a new line when the next one does not fit.</summary>
public sealed class WrapPanel : Panel
{
    public double Spacing { get; set; } = 8;

    /// <summary>The space between lines, when it differs from the space between children.</summary>
    public double? LineSpacing { get; set; }

    private double Between => LineSpacing ?? Spacing;

    /// <summary>Centres each line instead of starting it at the left.</summary>
    public bool CentersLines { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        var lines = ArrangeIntoLines(availableSize.Width, measureFirst: true);
        var widestLine = lines.Count == 0 ? 0 : lines.Max(line => line.Width);
        var totalHeight = lines.Sum(line => line.Height) + (Between * Math.Max(0, lines.Count - 1));

        return new Size(widestLine, totalHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var lines = ArrangeIntoLines(finalSize.Width, measureFirst: false);
        var top = 0.0;

        foreach (var line in lines)
        {
            var left = CentersLines ? Math.Max(0, (finalSize.Width - line.Width) / 2) : 0;

            foreach (var child in line.Children)
            {
                var size = child.DesiredSize;
                child.Arrange(new Rect(left, top, size.Width, line.Height));
                left += size.Width + Spacing;
            }

            top += line.Height + Between;
        }

        return finalSize;
    }

    private sealed class Line
    {
        public List<UIElement> Children { get; } = [];
        public double Width { get; set; }
        public double Height { get; set; }
    }

    private List<Line> ArrangeIntoLines(double availableWidth, bool measureFirst)
    {
        var lines = new List<Line>();
        var currentLine = new Line();

        foreach (var child in Children)
        {
            // A collapsed secondary selector must not contribute an invisible inter-group gap.
            if (child.Visibility == Visibility.Collapsed)
            {
                continue;
            }

            if (measureFirst)
            {
                child.Measure(new Size(availableWidth, double.PositiveInfinity));
            }

            var childWidth = child.DesiredSize.Width;
            var widthWithChild = currentLine.Width + (currentLine.Children.Count > 0 ? Spacing : 0) + childWidth;
            var doesNotFit = currentLine.Children.Count > 0 && widthWithChild > availableWidth;

            if (doesNotFit)
            {
                lines.Add(currentLine);
                currentLine = new Line();
                widthWithChild = childWidth;
            }

            currentLine.Children.Add(child);
            currentLine.Width = widthWithChild;
            currentLine.Height = Math.Max(currentLine.Height, child.DesiredSize.Height);
        }

        if (currentLine.Children.Count > 0)
        {
            lines.Add(currentLine);
        }

        return lines;
    }
}
