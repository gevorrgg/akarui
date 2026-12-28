using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>Open the engine's dictionary identity, not a search for the displayed spelling.</summary>
internal sealed class WordDetailDialog(AppState app, INavigator navigator)
{
    private Theme Theme => app.Theme;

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
        var card = WordCardView.Create(word with { Kanji = null, Meaning = word.AllMeanings }, app);
        var dialog = CreateDialog("Word", card);
        string? selectedCharacter = null;
        if (word.Mark is { } mark)
        {
            card.Children.Insert(0, Ui.Centered(MarkButtons.Create(mark, app, navigator)));
            dialog.PrimaryButtonText = "Practice";
            dialog.SecondaryButtonText = "Add to Lesson";
        }

        if (word.Kanji is { Count: > 0 } characters)
        {
            card.Children.Add(Ui.Heading("Kanji", Theme));
            foreach (var character in characters)
            {
                var row = ListRow.Create(Theme, character.Symbol, character.Meaning, null, [], () =>
                {
                    selectedCharacter = character.Symbol;
                    dialog.Hide();
                }, wrapText: true);
                card.Children.Add(row);
            }
        }

        if (word.Skills is { Count: > 0 } skills)
        {
            card.Children.Add(Ui.Heading("Learning progress", Theme));
            foreach (var skill in skills)
            {
                card.Children.Add(Ui.Text($"{skill.Name} · {skill.State}", Theme));
            }
        }

        var result = await dialog.ShowAsync();
        // WinUI supports one ContentDialog at a time, so navigation follows dismissal.
        if (selectedCharacter is not null)
        {
            await new CharacterDialog(app, navigator, selectedCharacter).ShowAsync();
        }
        else if (result == ContentDialogResult.Primary && word.Mark is not null)
        {
            navigator.StartSession(focus: new SessionFocus(WordId: word.Mark.Id));
        }
        else if (result == ContentDialogResult.Secondary && word.Mark is not null)
        {
            await AddToLessonAsync(word, word.Mark.Id);
        }
    }

    private ContentDialog CreateDialog(string title, StackPanel content) => new ContentDialog
    {
        XamlRoot = navigator.XamlRoot,
        RequestedTheme = Theme.ElementTheme,
        Title = title,
        Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        CloseButtonText = "Close",
    }.ClosedByClickOutside().OpeningSmoothly(Theme.UsesAnimations);

    private async Task AddToLessonAsync(WordPresentation word, string wordId)
    {
        var lessons = (await app.Engine.GetLessonsAsync("words")).Custom ?? [];
        var list = Ui.Column(8);
        var dialog = CreateDialog("Add to Lesson", list);
        dialog.PrimaryButtonText = "New Lesson…";
        DeckSummary? selected = null;
        foreach (var lesson in lessons)
        {
            var choose = Ui.QuietButton(lesson.Name, (_, _) =>
            {
                selected = lesson;
                dialog.Hide();
            });
            choose.HorizontalAlignment = HorizontalAlignment.Stretch;
            list.Children.Add(choose);
        }

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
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
