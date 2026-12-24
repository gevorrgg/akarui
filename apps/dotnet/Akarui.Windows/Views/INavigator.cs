using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;

namespace Akarui.Windows;

/// <summary>What views may ask of the window: move between pages, open a character, show errors.</summary>
public interface INavigator
{
    nint WindowHandle { get; }
    XamlRoot XamlRoot { get; }
    void ShowLearn();
    void ShowPageNamed(string page);
    void StartSession(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null);
    Task OpenCharacterAsync(string symbol);
    Task ShowErrorAsync(string title, Exception error);
    Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive);
    void ShowToast(string text);

    /// <summary>The layer over the pages where a held tile shows its card.</summary>
    PeekLayer Peek { get; }
}
