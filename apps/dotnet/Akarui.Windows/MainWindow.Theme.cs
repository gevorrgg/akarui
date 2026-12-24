using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows;

/// <summary>The window's appearance: light or dark colours for the pages, the controls and the title bar.</summary>
public sealed partial class MainWindow
{
    private bool hasAppliedTheme;

    /// <summary>
    /// The first theme is applied at once; later ones fade in over the old colours, while the page
    /// is built again underneath in the new appearance.
    /// </summary>
    private void ApplyTheme()
    {
        if (!hasAppliedTheme)
        {
            hasAppliedTheme = true;
            UseThemeColors(app!.Theme);
            ShowPage(currentPage);

            return;
        }

        _ = Motion.CrossfadeAsync(root, ChangeThemeAsync, app!.Theme.UsesAnimations);
    }

    private async Task ChangeThemeAsync()
    {
        UseThemeColors(app!.Theme);
        await RedrawCurrentPageAsync();
    }

    private void UseThemeColors(Theme theme)
    {
        root.RequestedTheme = theme.ElementTheme;
        theme.ApplyToStandardControls(Application.Current.Resources);
        theme.ApplyToStandardControls(root.Resources);
        contentArea.Background = new SolidColorBrush(theme.Page);
        titleBar.UseColors(theme);
    }

    /// <summary>
    /// Builds the page again in the new appearance while the old one stays on screen, then swaps
    /// them, so the window never flashes an empty page.
    /// </summary>
    private async Task RedrawCurrentPageAsync()
    {
        var pageBeingRedrawn = currentPage;
        var replacement = CreateView(pageBeingRedrawn);

        try
        {
            await replacement.LoadAsync();
        }
        catch (Exception error)
        {
            await ShowErrorAsync("Something went wrong", error);

            return;
        }

        var learnerHasMovedOn = currentPage != pageBeingRedrawn || currentView is SessionView;

        if (learnerHasMovedOn)
        {
            return;
        }

        currentView?.Leave();
        currentView = replacement;
        pageHost.Children.Clear();
        pageHost.Children.Add(replacement);
    }
}
