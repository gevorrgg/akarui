using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>Only the text button owns the hold. Flag and bookmark are independent siblings.
/// The same loaded dictionary row powers the preview in Cards and inside a lesson.</summary>
internal static class WordPeek
{
    public static void Attach(Button button, CollectionEntry word, Theme theme, INavigator navigator, Func<Task> open)
    {
        const string help = "Hold to preview";
        ToolTipService.SetToolTip(button, help);
        AutomationProperties.SetHelpText(button, help);
        AutomationProperties.SetName(button, $"{word.Text} · {word.Caption}");
        navigator.Peek.AttachWord(button, word, theme);
        button.Click += async (_, _) =>
        {
            if (navigator.Peek.ShouldOpen(button))
            {
                await open();
            }
        };
    }
}
