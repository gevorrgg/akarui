using Akarui.Linux.Services;

namespace Akarui.Linux.Views;

/// <summary>What pages may ask of the window: move between pages, open a character, show messages.</summary>
public interface INavigator
{
    Gtk.Window Window { get; }
    void ShowLearn();
    void StartSession(IReadOnlyList<string>? onlySymbols = null);
    Task OpenCharacterAsync(string symbol);
    Task ShowErrorAsync(string title, Exception error);
    Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive);
    void ShowToast(string text);
}

/// <summary>One page of the app. It builds its widgets in LoadAsync and may answer keys.</summary>
public abstract class AppView(AppState app, INavigator navigator)
{
    protected AppState App { get; } = app;
    protected INavigator Navigator { get; } = navigator;
    protected Theme Theme => App.Theme;

    /// <summary>The page's outermost widget; its content is replaced as the page changes.</summary>
    public Gtk.Box Widget { get; } = CreateHost();

    public abstract Task LoadAsync();

    /// <summary>Called when the page is about to be replaced.</summary>
    public virtual void Leave()
    {
    }

    /// <summary>Returns true when the page used the key.</summary>
    public virtual bool HandleKey(uint key, Gdk.ModifierType modifiers) => false;

    protected void SetContent(Gtk.Widget content)
    {
        Controls.Ui.RemoveAllChildren(Widget);
        content.SetVexpand(true);
        content.SetHexpand(true);
        Widget.Append(content);
    }

    /// <summary>Text boxes keep Enter and letters for themselves.</summary>
    protected bool IsTypingInTextBox()
    {
        var focused = Navigator.Window.GetFocus();

        return focused is Gtk.Text or Gtk.Entry or Gtk.TextView or Gtk.SearchEntry;
    }

    /// <summary>Enter on a focused button activates that button, not the page's main action.</summary>
    protected bool IsEnterForFocusedControl(Gtk.Widget? mainButton)
    {
        var focused = Navigator.Window.GetFocus();
        var focusedButton = FindButton(focused);
        var isOtherButton = focusedButton is not null && focusedButton != mainButton;

        return isOtherButton || IsTypingInTextBox();
    }

    private static Gtk.Widget? FindButton(Gtk.Widget? widget)
    {
        var current = widget;

        while (current is not null)
        {
            if (current is Gtk.Button or Gtk.ToggleButton or Gtk.CheckButton or Gtk.Switch or Gtk.DropDown)
            {
                return current;
            }

            current = current.GetParent();
        }

        return null;
    }

    private static Gtk.Box CreateHost()
    {
        var host = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        host.SetVexpand(true);
        host.SetHexpand(true);

        return host;
    }
}
