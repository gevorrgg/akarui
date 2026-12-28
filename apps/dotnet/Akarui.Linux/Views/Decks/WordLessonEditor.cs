using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>A private draft of an ordered list of dictionary entries; search results are never the saved lesson.</summary>
internal sealed class WordLessonEditor
{
    private readonly WordLessonDraft draft;
    private bool saving;
    private bool confirmingClose;
    private readonly Adw.Dialog dialog = Adw.Dialog.New();
    private readonly Adw.EntryRow name = Adw.EntryRow.New();
    private readonly Adw.EntryRow description = Adw.EntryRow.New();
    private readonly Gtk.SearchEntry search = Gtk.SearchEntry.New();
    private readonly Gtk.Box selection = Ui.Column(4);
    private readonly Gtk.Box results = Ui.Column(4);
    private readonly Gtk.Label error = Ui.Text("", "error");
    private readonly Gtk.Button save = Gtk.Button.NewWithLabel("Save");
    private readonly TaskCompletionSource<DeckDetail?> finished = new();

    public static Task<DeckDetail?> EditAsync(AppState app, INavigator navigator,
        DeckDetail? existing = null, WordPresentation? initial = null)
    {
        var editor = new WordLessonEditor(app, navigator, existing, initial);
        editor.dialog.Present(navigator.Window);
        _ = editor.SearchAsync();
        return editor.finished.Task;
    }

    private WordLessonEditor(AppState app, INavigator navigator, DeckDetail? existing, WordPresentation? initial)
    {
        draft = new WordLessonDraft(app.Engine, existing);
        if (initial is not null)
        {
            draft.Add(WordLessonDraft.FromPresentation(initial));
        }

        name.SetTitle("Name");
        name.SetText(existing?.Name ?? "");
        name.OnChanged += (_, _) => UpdateSaveButton();
        description.SetTitle("Description (optional)");
        description.SetText(existing?.Description ?? "");
        var fields = Gtk.ListBox.New();
        fields.AddCssClass("boxed-list");
        fields.SetSelectionMode(Gtk.SelectionMode.None);
        fields.Append(name);
        fields.Append(description);

        search.SetPlaceholderText("Writing, reading or meaning");
        search.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() == "text")
            {
                await SearchAsync(typing: true);
            }
        };

        var cancel = Gtk.Button.NewWithLabel("Cancel");
        cancel.OnClicked += (_, _) => dialog.Close();
        save.AddCssClass("suggested-action");
        save.OnClicked += async (_, _) => await SaveAsync();
        error.SetVisible(false);
        var header = Adw.HeaderBar.New();
        header.SetShowStartTitleButtons(false);
        header.SetShowEndTitleButtons(false);
        header.PackStart(cancel);
        header.PackEnd(save);

        var column = Ui.Column(12, fields, error, selection, Ui.Heading("Find words"), search, results);
        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(column, 560));
        dialog.SetTitle(existing is null ? "New Word Lesson" : "Edit Word Lesson");
        dialog.SetContentWidth(580);
        dialog.SetContentHeight(640);
        dialog.SetChild(toolbar);
        dialog.SetCanClose(false);
        dialog.OnCloseAttempt += async (_, _) => await RequestCloseAsync(navigator);
        dialog.OnClosed += (_, _) =>
        {
            draft.CancelSearch();
            finished.TrySetResult(null);
        };
        RefreshSelection();
    }

    private async Task RequestCloseAsync(INavigator navigator)
    {
        if (saving || confirmingClose)
        {
            return;
        }

        confirmingClose = true;
        var changed = draft.HasChanges(name.GetText(), description.GetText());
        if (!changed || await navigator.ConfirmAsync("Discard changes?", "Your edits to this lesson have not been saved.", "Discard", isDestructive: true))
        {
            dialog.ForceClose();
        }
        confirmingClose = false;
    }

    private void UpdateSaveButton() =>
        save.SetSensitive(name.GetText().Trim().Length > 0 && draft.Selected.Count > 0);

    private async Task SaveAsync()
    {
        saving = true;
        dialog.SetSensitive(false);
        try
        {
            var lesson = await draft.SaveAsync(name.GetText().Trim(), description.GetText().Trim());
            finished.TrySetResult(lesson);
            dialog.ForceClose();
        }
        catch (Exception failure)
        {
            saving = false;
            dialog.SetSensitive(true);
            error.SetText(failure.Message);
            error.SetVisible(true);
            UpdateSaveButton();
        }
    }

    private void RefreshSelection()
    {
        Ui.RemoveAllChildren(selection);
        selection.Append(Ui.Heading($"Words · {draft.Selected.Count}"));
        foreach (var word in draft.Selected)
        {
            var up = Ui.IconButton("go-up-symbolic", $"Move {word.Text} up", () => Change(() => draft.Move(word, -1)));
            var down = Ui.IconButton("go-down-symbolic", $"Move {word.Text} down", () => Change(() => draft.Move(word, 1)));
            var remove = Ui.IconButton(Ui.Icons.Close, $"Remove {word.Text}", () => Change(() => draft.Remove(word)));
            up.SetSensitive(word != draft.Selected[0]);
            down.SetSensitive(word != draft.Selected[^1]);
            selection.Append(Ui.Row(4, WordLabel(word), up, down, remove));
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
        results.SetSensitive(false);
        try
        {
            if (await draft.FindAsync(search.GetText(), offset, typing))
            {
                ShowResults();
                results.SetSensitive(true);
            }
        }
        catch (Exception failure)
        {
            error.SetText(failure.Message);
            error.SetVisible(true);
        }
    }

    private void ShowResults()
    {
        Ui.RemoveAllChildren(results);
        if (draft.Results is not { } page)
        {
            return;
        }

        if (WordList.Pager(page, draft.Offset, start => SearchAsync(start)) is { } pager)
        {
            results.Append(pager);
        }
        if (page.ResultCount == 0)
        {
            results.Append(Ui.Muted(page.EmptyText));
        }
        foreach (var word in page.Entries ?? [])
        {
            var add = Ui.IconButton(Ui.Icons.Add, $"Add {word.Text}", () => Change(() => draft.Add(word)));
            add.SetSensitive(!draft.Contains(word));
            results.Append(Ui.Row(6, WordLabel(word), add));
        }
    }

    private static Gtk.Box WordLabel(CollectionEntry word)
    {
        var label = Ui.Column(2, Ui.Text(word.Text, "body-large"), Ui.Muted(word.Caption, "caption-text"));
        label.SetHexpand(true);
        return label;
    }
}
