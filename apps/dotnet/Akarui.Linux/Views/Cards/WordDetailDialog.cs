using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>Open the engine's dictionary identity, not a search for the displayed spelling.</summary>
internal sealed class WordDetailDialog(AppState app, INavigator navigator)
{
    public async Task OpenAsync(string? wordId, string symbol)
    {
        if (wordId is null)
        {
            await navigator.OpenCharacterAsync(symbol);
            return;
        }

        try
        {
            var word = await app.Engine.SendAsync<WordPresentation>("word.detail", new { id = wordId });
            await ShowAsync(word);
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("This word could not be opened", error);
        }
    }

    public async Task ShowAsync(WordPresentation word)
    {
        var dialog = Adw.Dialog.New();
        var header = Adw.HeaderBar.New();
        var closed = new TaskCompletionSource();
        var card = WordCardView.Create(word with { Kanji = null, Meaning = word.AllMeanings }, app);
        Func<Task>? followUp = null;
        if (word.Mark is { } mark)
        {
            header.PackEnd(MarkButtons.Create(mark, app, navigator));
            var actions = Ui.WrappingRow(10, centersLines: true);
            actions.Append(Ui.PrimaryButton("Practice", () =>
            {
                followUp = () =>
                {
                    navigator.StartSession(focus: new SessionFocus(WordId: mark.Id));
                    return Task.CompletedTask;
                };
                dialog.Close();
            }));
            actions.Append(Ui.QuietButton("Add to Lesson", () =>
            {
                followUp = () => AddToLessonAsync(word, mark.Id);
                dialog.Close();
            }));
            card.Append(actions);
        }

        if (word.Kanji is { Count: > 0 } characters)
        {
            var group = Adw.PreferencesGroup.New();
            group.SetTitle("Kanji");
            foreach (var character in characters)
            {
                var row = Adw.ActionRow.New();
                row.SetTitle(Ui.Escape(character.Meaning));
                row.AddPrefix(Ui.Japanese(character.Symbol, app.Theme, 26));
                row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
                row.SetActivatable(true);
                row.OnActivated += (_, _) =>
                {
                    followUp = () => new CharacterDialog(app, navigator, character.Symbol).ShowAsync();
                    dialog.Close();
                };
                group.Add(row);
            }
            card.Append(group);
        }

        if (word.Skills is { Count: > 0 } skills)
        {
            var group = Adw.PreferencesGroup.New();
            group.SetTitle("Learning progress");
            foreach (var skill in skills)
            {
                var row = Adw.ActionRow.New();
                row.SetTitle(Ui.Escape(skill.Name));
                row.AddSuffix(Ui.Muted(skill.State));
                group.Add(row);
            }
            card.Append(group);
        }

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(card, 460));
        dialog.SetChild(toolbar);
        dialog.SetContentWidth(520);
        dialog.SetContentHeight(590);
        dialog.SetTitle("Word");
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        dialog.CloseOnOutsideClick(navigator.Window);
        dialog.Present(navigator.Window);
        await closed.Task;
        if (followUp is not null)
        {
            await followUp();
        }
    }

    private async Task AddToLessonAsync(WordPresentation word, string wordId)
    {
        var lessons = (await app.Engine.GetLessonsAsync("words")).Custom ?? [];
        var dialog = Adw.Dialog.New();
        dialog.SetTitle("Add to Lesson");
        dialog.SetContentWidth(440);
        dialog.SetContentHeight(360);
        var closed = new TaskCompletionSource();
        var list = Ui.Column(8);
        DeckSummary? selected = null;
        var create = false;
        foreach (var lesson in lessons)
        {
            list.Append(Ui.QuietButton(lesson.Name, () =>
            {
                selected = lesson;
                dialog.Close();
            }));
        }
        list.Append(Ui.TextButton("New Lesson…", () =>
        {
            create = true;
            dialog.Close();
        }));
        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(Adw.HeaderBar.New());
        toolbar.SetContent(Ui.Page(list, 408));
        dialog.SetChild(toolbar);
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        dialog.CloseOnOutsideClick(navigator.Window);
        dialog.Present(navigator.Window);
        await closed.Task;

        if (create)
        {
            await WordLessonEditor.EditAsync(app, navigator, initial: word);
        }
        else if (selected is not null)
        {
            await app.Engine.SendAsync("deck.add-word", new { id = selected.Id, wordId });
            navigator.ShowToast($"Added to {selected.Name}");
        }
    }
}
