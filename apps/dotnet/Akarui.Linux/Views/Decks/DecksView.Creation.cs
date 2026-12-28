using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

public sealed partial class DecksView
{
    /// <summary>Only the route mixes material types. Specialist tabs open the matching editor directly.</summary>
    private void NewLesson(Gtk.Button anchor)
    {
        if (browser.IsLoading) return;

        if (!browser.Library.IsPath)
        {
            _ = CreateDeckAsync(browser.ShownScript);
            return;
        }

        var menu = Gtk.Popover.New();
        menu.AddCssClass("menu");
        var choices = Ui.Column(0);
        foreach (var category in BrowseState.ScriptChoices)
        {
            var choice = Gtk.Button.NewWithLabel(category.Label);
            choice.AddCssClass("flat");
            choice.GetChild()!.SetHalign(Gtk.Align.Start);
            choice.OnClicked += (_, _) =>
            {
                menu.Popdown();
                _ = CreateDeckAsync(category.ValueText);
            };
            choices.Append(choice);
        }

        menu.SetChild(choices);
        menu.SetParent(anchor);
        menu.OnClosed += (_, _) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            menu.Unparent();
            return false;
        });
        menu.Popup();
    }

    private async Task CreateDeckAsync(string script)
    {
        var revision = browser.Revision;
        if (script == "words")
        {
            var lesson = await WordLessonEditor.EditAsync(App, Navigator);
            if (lesson is not null && revision == browser.Revision)
            {
                ShowDeck(lesson);
            }
            return;
        }

        DeckLibrary library;
        try
        {
            library = browser.Library.Script == script ? browser.Library : await App.Engine.GetLessonsAsync(script);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The lesson editor could not be opened", error);
            return;
        }

        if (revision != browser.Revision || library.Editor is not { } editor) return;

        var made = await DeckEditor.EditAsync(Navigator.Window, Theme, "New Lesson", editor, "", "", "", (name, description, symbols) =>
            App.Engine.SendAsync<DeckDetail>("deck.create", new { script, name, description, symbols }));

        if (made is not null && revision == browser.Revision)
        {
            // Creation already returns the complete lesson. Refresh the list once, when we go back.
            ShowDeck(made);
        }
    }
}
