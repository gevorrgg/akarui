using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows;

/// <summary>Questions, errors and short messages shown over the window.</summary>
public sealed partial class MainWindow
{
    public async Task ShowErrorAsync(string title, Exception error)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = error.Message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "OK",
            XamlRoot = root.XamlRoot,
            RequestedTheme = root.RequestedTheme,
        }.ClosedByClickOutside().OpeningSmoothly(app?.Theme.UsesAnimations ?? false);

        await dialog.ShowAsync();
    }

    public async Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive)
    {
        var dialog = new ContentDialog
        {
            Title = heading,
            Content = new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmLabel,
            CloseButtonText = "Cancel",
            DefaultButton = isDestructive ? ContentDialogButton.Close : ContentDialogButton.Primary,
            XamlRoot = root.XamlRoot,
            RequestedTheme = root.RequestedTheme,
        }.ClosedByClickOutside().OpeningSmoothly(app?.Theme.UsesAnimations ?? false);

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>A short message at the bottom of the page that goes away by itself.</summary>
    public void ShowToast(string text)
    {
        toast.Show(text);
    }
}
