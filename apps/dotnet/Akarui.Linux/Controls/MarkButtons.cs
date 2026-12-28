using Akarui.Linux.Services;
using Akarui.Linux.Views;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>Native toggle states and generic tooltips never disclose a question's answer.</summary>
internal static class MarkButtons
{
    public static Gtk.Box Create(MarkState mark, AppState app, INavigator navigator, Action? settled = null) =>
        Create(new MarkEditor(app.Engine, mark), app, navigator, settled);

    public static Gtk.Box Create(MarkEditor editor, AppState app, INavigator navigator, Action? settled = null)
    {
        var flag = Button("Mark as difficult", "mark-difficult");
        var bookmark = Button("Save", "mark-saved");
        void Show(MarkState current)
        {
            ShowIcon(flag, "flag", current.Difficult);
            ShowIcon(bookmark, "bookmark", current.Saved);
        }

        Show(editor.Displayed);
        // Programmatic restoration after a failed write also emits Toggled. Only forward
        // a change which did not originate in the editor.
        flag.OnToggled += async (_, _) =>
        {
            if (flag.GetActive() != editor.Displayed.Difficult)
            {
                await editor.ToggleDifficultAsync();
            }
        };
        bookmark.OnToggled += async (_, _) =>
        {
            if (bookmark.GetActive() != editor.Displayed.Saved)
            {
                await editor.ToggleSavedAsync();
            }
        };
        editor.Changed += Show;
        editor.WriteFailed += () => navigator.ShowToast("Could not save this change. Please try again.");
        editor.Settled += settled;
        var pair = Ui.Row(2, flag, bookmark);
        pair.SetValign(Gtk.Align.Center);
        return pair;
    }

    private static Gtk.ToggleButton Button(string label, string style)
    {
        var button = Gtk.ToggleButton.New();
        button.AddCssClass("flat");
        button.AddCssClass("circular");
        button.AddCssClass(style);
        button.SetSizeRequest(38, 38);
        button.SetFocusOnClick(false);
        button.SetTooltipText(label);
        return button;
    }

    private static void ShowIcon(Gtk.ToggleButton button, string name, bool active)
    {
        button.SetActive(active);
        button.SetIconName(active ? $"akarui-{name}-filled-symbolic" : $"akarui-{name}-symbolic");
    }
}
