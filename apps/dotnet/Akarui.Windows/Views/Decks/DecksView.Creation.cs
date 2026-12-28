using Microsoft.UI.Xaml.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Windows.Views;

public sealed partial class DecksView
{
    /// <summary>Only the route mixes material types. Specialist tabs open the matching editor directly.</summary>
    private void NewLesson(Button anchor)
    {
        if (browser.IsLoading) return;

        if (!browser.Library.IsPath)
        {
            _ = CreateDeckAsync(browser.ShownScript);
            return;
        }

        var menu = new MenuFlyout();
        foreach (var category in BrowseState.ScriptChoices)
        {
            var choice = new MenuFlyoutItem { Text = category.Label };
            choice.Click += (_, _) => _ = CreateDeckAsync(category.ValueText);
            menu.Items.Add(choice);
        }

        menu.ShowAt(anchor);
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

        var made = await DeckEditor.EditAsync(Navigator, Theme, "New Lesson", editor, "", "", "", (name, description, symbols) =>
            App.Engine.SendAsync<DeckDetail>("deck.create", new { script, name, description, symbols }));

        if (made is not null && revision == browser.Revision)
        {
            // Creation already returns the complete lesson. Refresh the list once, when we go back.
            ShowDeck(made);
        }
    }
}
