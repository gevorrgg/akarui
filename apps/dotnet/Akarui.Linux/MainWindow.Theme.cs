using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux;

/// <summary>The window's appearance: light or dark colours, the style sheet, and slide animations.</summary>
public sealed partial class MainWindow
{
    /// <summary>Follows the device into dark or light when the learner chose "like my device".</summary>
    private void OnStyleManagerChanged(string propertyName)
    {
        var isFollowingDevice = app!.Settings.Appearance.ColorMode == "device";

        if (propertyName == "dark" && isFollowingDevice)
        {
            app.UseDeviceColorMode(Adw.StyleManager.GetDefault().GetDark());
        }
    }

    private bool hasAppliedTheme;

    /// <summary>
    /// The first theme is applied at once; later ones fade in over the old colours, while the
    /// page is built again underneath in the new appearance.
    /// </summary>
    private void ApplyTheme()
    {
        profileView = null; // Native colours and typography may have changed while Profile was hidden.
        UseSlideAnimations(app!.Theme.UsesAnimations);

        if (!hasAppliedTheme)
        {
            hasAppliedTheme = true;
            UseThemeColors();
            ShowPage(currentPage);

            return;
        }

        _ = Motion.CrossfadeAsync(themeOverlay, modeStack, ChangeThemeAsync, app.Theme.UsesAnimations);
    }

    private void UseSlideAnimations(bool animates)
    {
        var transition = Motion.SlideTransition(animates);
        pageSlides.SetTransitionType(transition);
        modeStack.SetTransitionType(transition);
    }

    private async Task ChangeThemeAsync()
    {
        UseThemeColors();

        var isSession = currentView is SessionView;

        if (!isSession)
        {
            await RedrawCurrentPageAsync();
        }
    }

    private void UseThemeColors()
    {
        var colorMode = app!.Settings.Appearance.ColorMode;
        var colorScheme = colorMode switch
        {
            "dark" => Adw.ColorScheme.ForceDark,
            "light" => Adw.ColorScheme.ForceLight,
            _ => Adw.ColorScheme.Default,
        };

        Adw.StyleManager.GetDefault().SetColorScheme(colorScheme);
        styleProvider.LoadFromString(app.Theme.CreateStyleSheet());
    }

    /// <summary>Builds the page again while the old one stays on screen, then swaps them.</summary>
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
        var host = pageHosts[pageBeingRedrawn];
        Ui.RemoveAllChildren(host);
        host.Append(replacement.Widget);
    }
}
