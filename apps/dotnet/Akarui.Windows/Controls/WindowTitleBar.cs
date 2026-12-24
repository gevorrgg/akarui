using Akarui.Windows.Services;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Controls;

/// <summary>
/// The strip at the top of the window with the app's name, drawn by Akarui instead of Windows, in
/// the colour of the window's frame. The minimise, maximise and close buttons stay Windows' own;
/// only their colours follow the theme.
/// </summary>
public sealed class WindowTitleBar
{
    private readonly AppWindowTitleBar captionButtons;

    /// <summary>The ink of the theme in use, from which the next theme fades in.</summary>
    private global::Windows.UI.Color currentInk;

    /// <summary>
    /// Builds the title bar and makes the caption buttons tall, to match it.
    /// </summary>
    /// <param name="captionButtons">The window's own title bar, which holds the caption buttons.</param>
    public WindowTitleBar(AppWindowTitleBar captionButtons)
    {
        this.captionButtons = captionButtons;
        captionButtons.PreferredHeightOption = TitleBarHeightOption.Tall;

        var appName = new TextBlock
        {
            Text = "Akarui",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
        };

        Root.Children.Add(appName);
    }

    /// <summary>As tall as the "Tall" caption buttons, so their hover stays inside the title bar.</summary>
    public Grid Root { get; } = new() { Height = 48 };

    /// <summary>Shows the caption buttons between the theme in use and the next one.</summary>
    /// <param name="nextTheme">The theme that is fading in.</param>
    /// <param name="share">The share of the fade that is done, from 0 to 1.</param>
    public void FadeInkTowards(Theme nextTheme, double share)
    {
        captionButtons.ButtonForegroundColor = Theme.Mix(currentInk, nextTheme.Ink, share);
    }

    /// <summary>Gives the caption buttons the theme's ink on a transparent background.</summary>
    public void UseColors(Theme theme)
    {
        currentInk = theme.Ink;
        captionButtons.ButtonBackgroundColor = Colors.Transparent;
        captionButtons.ButtonInactiveBackgroundColor = Colors.Transparent;
        captionButtons.ButtonForegroundColor = theme.Ink;
        // The quiet grey hover of Windows itself, in the page's ink, instead of a coloured block.
        captionButtons.ButtonHoverBackgroundColor = WithAlpha(theme.Ink, 0x14);
        captionButtons.ButtonHoverForegroundColor = theme.Ink;
        captionButtons.ButtonPressedBackgroundColor = WithAlpha(theme.Ink, 0x0c);
        captionButtons.ButtonPressedForegroundColor = theme.Ink;
        captionButtons.ButtonInactiveForegroundColor = theme.Muted;
    }

    private static global::Windows.UI.Color WithAlpha(global::Windows.UI.Color color, byte alpha)
    {
        return ColorHelper.FromArgb(alpha, color.R, color.G, color.B);
    }
}
