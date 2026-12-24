using Akarui.Shared.Protocol;
using Akarui.Linux.Controls;

namespace Akarui.Linux.Views;

/// <summary>What pages may ask of the window: move between pages, open a character, show messages.</summary>
public interface INavigator
{
    Gtk.Window Window { get; }
    void ShowLearn();
    void ShowPageNamed(string page);
    Adw.HeaderBar CreateHeaderBar(string title, Gtk.Widget? titleWidget = null);

    /// <summary>The layer over the pages where a held tile shows its card.</summary>
    PeekLayer Peek { get; }
    void StartSession(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null);
    Task OpenCharacterAsync(string symbol);
    Task ShowErrorAsync(string title, Exception error);
    Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive);
    void ShowToast(string text);
}
