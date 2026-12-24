using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Controls;

/// <summary>A short message at the bottom of the page that goes away by itself after a few seconds.</summary>
public sealed class ToastMessage
{
    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(3);

    private CancellationTokenSource? hideTimer;

    public InfoBar Root { get; } = new()
    {
        IsClosable = false,
        Severity = InfoBarSeverity.Informational,
        VerticalAlignment = VerticalAlignment.Bottom,
        HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(16, 0, 16, 24),
        IsOpen = false,
    };

    /// <summary>Shows the message; one already shown is replaced and its time starts again.</summary>
    public void Show(string text)
    {
        hideTimer?.Cancel();
        var timer = new CancellationTokenSource();
        hideTimer = timer;
        Root.Message = text;
        Root.IsOpen = true;
        _ = HideLaterAsync(timer.Token);
    }

    private async Task HideLaterAsync(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(ShownFor, cancellation);
            Root.IsOpen = false;
        }
        catch (TaskCanceledException)
        {
            // A newer message took its place.
        }
    }
}
