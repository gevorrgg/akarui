using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>Only the text button owns the hold. Flag and bookmark are independent siblings.
/// The same loaded dictionary row powers the preview in Cards and inside a lesson.</summary>
internal static class WordPeek
{
    public static void Attach(Gtk.Button button, CollectionEntry word, Theme theme, INavigator navigator, Func<Task> open)
    {
        button.SetTooltipText("Hold to preview");
        navigator.Peek.AttachWord(button, word, theme);
        button.OnClicked += async (_, _) => await open();
    }
}
