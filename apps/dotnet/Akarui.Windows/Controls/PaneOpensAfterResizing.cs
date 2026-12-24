using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Controls;

/// <summary>
/// The navigation pane opens beside the page when the window is wide enough. Opened while the window
/// is still being dragged, its slide runs against the moving edge: the page lies over the pane and
/// leaves a gap at its other side. So a window that was narrow keeps its small pane until the resize
/// is over, and the pane then slides open once, at rest. A window made narrow closes it right away.
/// </summary>
public sealed class PaneOpensAfterResizing
{
    private static readonly TimeSpan TimeUntilResizeIsOver = TimeSpan.FromMilliseconds(200);

    private readonly NavigationView navigation;
    private readonly double widthForOpenPane;
    private readonly DispatcherTimer resizeIsOver = new() { Interval = TimeUntilResizeIsOver };

    public PaneOpensAfterResizing(NavigationView navigation, double widthForOpenPane)
    {
        this.navigation = navigation;
        this.widthForOpenPane = widthForOpenPane;
        navigation.ExpandedModeThresholdWidth = widthForOpenPane;
        navigation.SizeChanged += (_, args) => OnResized(args.NewSize.Width);
        resizeIsOver.Tick += (_, _) => OnResizeOver();
    }

    private void OnResized(double width)
    {
        resizeIsOver.Stop();
        resizeIsOver.Start();

        var isNarrow = width < widthForOpenPane;

        if (isNarrow)
        {
            navigation.ExpandedModeThresholdWidth = double.PositiveInfinity;
        }
    }

    private void OnResizeOver()
    {
        resizeIsOver.Stop();
        navigation.ExpandedModeThresholdWidth = widthForOpenPane;
    }
}
