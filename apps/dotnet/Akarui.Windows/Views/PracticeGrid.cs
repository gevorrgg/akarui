using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Akarui.Windows.Views;

/// <summary>
/// Two equal columns and rows, even inside an unbounded vertical scroller.
/// The longest wrapped name sets the height for all four shortcuts.
/// </summary>
internal sealed class PracticeGrid : Panel
{
    private const double Gap = 8;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = Math.Max(0, (availableSize.Width - Gap) / 2);
        var largest = new Size();

        foreach (var tile in Children)
        {
            tile.Measure(new Size(width, double.PositiveInfinity));
            largest.Width = Math.Max(largest.Width, tile.DesiredSize.Width);
            largest.Height = Math.Max(largest.Height, tile.DesiredSize.Height);
        }

        return new Size(2 * largest.Width + Gap, 2 * largest.Height + Gap);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = Math.Max(0, (finalSize.Width - Gap) / 2);
        var height = Math.Max(0, (finalSize.Height - Gap) / 2);

        for (var index = 0; index < Children.Count; index++)
        {
            var left = index % 2 * (width + Gap);
            var top = index / 2 * (height + Gap);
            Children[index].Arrange(new Rect(left, top, width, height));
        }

        return finalSize;
    }
}
