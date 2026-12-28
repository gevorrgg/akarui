using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>A private draft of an ordered list of dictionary entries; search results are never the saved lesson.</summary>
internal sealed class WordLessonEditor
{
    private readonly WordLessonDraft draft;
    private readonly ContentDialog dialog;
    private readonly Theme theme;
    private readonly TextBox name = new() { Header = "Name" };
    private readonly TextBox description = new() { Header = "Description (optional)" };
    private readonly SearchField search;
    private readonly StackPanel selection = Ui.Column(4);
    private readonly StackPanel results = Ui.Column(4);
    private readonly TextBlock error;
    private DeckDetail? saved;

    public static async Task<DeckDetail?> EditAsync(AppState app, INavigator navigator,
        DeckDetail? existing = null, WordPresentation? initial = null)
    {
        var editor = new WordLessonEditor(app, navigator, existing, initial);
        _ = editor.SearchAsync();
        await editor.dialog.ShowAsync();
        editor.draft.CancelSearch();
        return editor.saved;
    }

    private WordLessonEditor(AppState app, INavigator navigator, DeckDetail? existing, WordPresentation? initial)
    {
        theme = app.Theme;
        draft = new WordLessonDraft(app.Engine, existing);
        if (initial is not null)
        {
            draft.Add(WordLessonDraft.FromPresentation(initial));
        }

        name.Text = existing?.Name ?? "";
        name.TextChanged += (_, _) => UpdateSaveButton();
        description.Text = existing?.Description ?? "";
        search = new SearchField("Find words", "Writing, reading or meaning", theme);
        search.Changed += async _ => await SearchAsync(typing: true);
        error = Ui.Text("", theme, Ui.CaptionSize, theme.Missed);
        error.Visibility = Visibility.Collapsed;
        var column = Ui.Column(12, name, description, error, selection, Ui.Heading("Find words", theme), search, results);

        dialog = new ContentDialog
        {
            Title = existing is null ? "New Word Lesson" : "Edit Word Lesson",
            XamlRoot = navigator.XamlRoot,
            RequestedTheme = theme.ElementTheme,
            Content = new ScrollViewer { Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
        }.OpeningSmoothly(theme.UsesAnimations);
        // Only one ContentDialog can be open on this XamlRoot. Ask inline before
        // dropping a dirty draft, including when Escape invoked the Close action.
        dialog.Closing += (_, args) =>
        {
            if (args.Result == ContentDialogResult.None && draft.HasChanges(name.Text, description.Text))
            {
                args.Cancel = true;
                dialog.SecondaryButtonText = "Discard";
                error.Text = "You have unsaved changes. Save or discard them before closing.";
                error.Visibility = Visibility.Visible;
            }
        };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                saved = await draft.SaveAsync(name.Text.Trim(), description.Text.Trim());
            }
            catch (Exception failure)
            {
                error.Text = failure.Message;
                error.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
            finally
            {
                deferral.Complete();
            }
        };
        RefreshSelection();
    }

    private void UpdateSaveButton() =>
        dialog.IsPrimaryButtonEnabled = name.Text.Trim().Length > 0 && draft.Selected.Count > 0;

    private void RefreshSelection()
    {
        selection.Children.Clear();
        selection.Children.Add(Ui.Heading($"Words · {draft.Selected.Count}", theme));
        foreach (var word in draft.Selected)
        {
            var up = Ui.IconButton("\uE74A", $"Move {word.Text} up", (_, _) => Change(() => draft.Move(word, -1)));
            var down = Ui.IconButton("\uE74B", $"Move {word.Text} down", (_, _) => Change(() => draft.Move(word, 1)));
            var remove = Ui.IconButton(Glyphs.Close, $"Remove {word.Text}", (_, _) => Change(() => draft.Remove(word)));
            up.IsEnabled = word != draft.Selected[0];
            down.IsEnabled = word != draft.Selected[^1];
            selection.Children.Add(WordRow(word, up, down, remove));
        }
        UpdateSaveButton();
        ShowResults();
    }

    private void Change(Action update)
    {
        update();
        RefreshSelection();
    }

    private async Task SearchAsync(int offset = 0, bool typing = false)
    {
        results.IsHitTestVisible = false;
        try
        {
            if (await draft.FindAsync(search.Text, offset, typing))
            {
                ShowResults();
                results.IsHitTestVisible = true;
            }
        }
        catch (Exception failure)
        {
            error.Text = failure.Message;
            error.Visibility = Visibility.Visible;
        }
    }

    private void ShowResults()
    {
        results.Children.Clear();
        if (draft.Results is not { } page)
        {
            return;
        }

        if (WordList.Pager(page, draft.Offset, start => SearchAsync(start), theme) is { } pager)
        {
            results.Children.Add(pager);
        }
        if (page.ResultCount == 0)
        {
            results.Children.Add(Ui.Muted(page.EmptyText, theme));
        }
        foreach (var word in page.Entries ?? [])
        {
            var add = Ui.IconButton(Glyphs.Add, $"Add {word.Text}", (_, _) => Change(() => draft.Add(word)));
            add.IsEnabled = !draft.Contains(word);
            results.Children.Add(WordRow(word, add));
        }
    }

    private Grid WordRow(CollectionEntry word, params UIElement[] actions)
    {
        var row = new Grid { ColumnSpacing = 6 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var controls = Ui.Row(4, actions);
        Grid.SetColumn(controls, 1);
        row.Children.Add(Ui.Column(2, Ui.Japanese(word.Text, theme), Ui.Muted(word.Caption, theme, Ui.CaptionSize)));
        row.Children.Add(controls);
        return row;
    }
}
