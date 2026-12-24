using System.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Akarui.Windows.Controls;

/// <summary>Closes a dialog by a click beside it, which Windows leaves out of its dialogs.</summary>
public static class DialogDismissal
{
    /// <summary>The second click of a double click lands beside the dialog that the first one opened.</summary>
    private static readonly TimeSpan DoubleClickTime = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// A click beside the dialog does what its close button does. Not for dialogs one types in, where a
    /// stray click would lose the text. The click has to begin and end outside, so selecting text and
    /// letting go beside the dialog keeps it open.
    /// </summary>
    public static ContentDialog ClosedByClickOutside(this ContentDialog dialog)
    {
        dialog.Opened += (_, _) => WatchSurroundings(dialog);

        return dialog;
    }

    private static void WatchSurroundings(ContentDialog dialog)
    {
        var timeOpen = Stopwatch.StartNew();
        Rectangle? watchedShade = null;
        var hasPressedOutside = false;

        // A press and a release rather than a tap: a tap is lost when the mouse moves a little meanwhile.
        void BeginClick(object sender, PointerRoutedEventArgs args)
        {
            var mayBelongToDoubleClick = timeOpen.Elapsed < DoubleClickTime;

            hasPressedOutside = !mayBelongToDoubleClick;
        }

        void ForgetClick(object sender, PointerRoutedEventArgs args)
        {
            hasPressedOutside = false;
        }

        void FinishClick(object sender, PointerRoutedEventArgs args)
        {
            if (hasPressedOutside)
            {
                hasPressedOutside = false;
                dialog.Hide();
            }
        }

        void StopWatching()
        {
            if (watchedShade is not null)
            {
                watchedShade.PointerPressed -= BeginClick;
                watchedShade.PointerExited -= ForgetClick;
                watchedShade.PointerReleased -= FinishClick;
                watchedShade = null;
            }
        }

        // Windows may put another shade in place of the first one just after the dialog has opened, and
        // only the one on the screen receives clicks.
        void WatchCurrentShade(object? sender, object args)
        {
            var currentShade = FindShade(dialog);
            var isAlreadyWatched = ReferenceEquals(currentShade, watchedShade);

            if (currentShade is null || isAlreadyWatched)
            {
                return;
            }

            StopWatching();
            watchedShade = currentShade;
            watchedShade.PointerPressed += BeginClick;
            watchedShade.PointerExited += ForgetClick;
            watchedShade.PointerReleased += FinishClick;
        }

        void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
        {
            dialog.LayoutUpdated -= WatchCurrentShade;
            dialog.Closed -= OnClosed;
            // Windows may use the same shade for the next dialog, which must not find this one's handler on it.
            StopWatching();
        }

        dialog.LayoutUpdated += WatchCurrentShade;
        dialog.Closed += OnClosed;
        WatchCurrentShade(dialog, EventArgs.Empty);
    }

    /// <summary>The shade over the window is a rectangle in a layer of its own, under the dialog's.</summary>
    private static Rectangle? FindShade(ContentDialog dialog)
    {
        if (dialog.XamlRoot is null)
        {
            return null;
        }

        var layers = VisualTreeHelper.GetOpenPopupsForXamlRoot(dialog.XamlRoot);

        return layers.Select(layer => layer.Child).OfType<Rectangle>().FirstOrDefault();
    }
}
