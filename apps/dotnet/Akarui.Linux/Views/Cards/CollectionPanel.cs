using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>The dictionary and personal collections in Cards, or the Difficult Cards view in Exercises.</summary>
internal sealed class CollectionPanel
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly CollectionBrowser browser;
    private bool openingDetail;
    private readonly Gtk.SearchEntry search = Gtk.SearchEntry.New();
    private readonly Gtk.Box results = Ui.Column(12);
    private readonly Gtk.Box extras = Ui.Column(16);
    private readonly Func<Gtk.Widget>? confusedPairs;

    public Gtk.Box Widget { get; }

    public CollectionPanel(AppState app, INavigator navigator, Func<Gtk.Widget>? confusedPairs = null,
        Func<string, Task>? pin = null)
    {
        this.app = app;
        this.navigator = navigator;
        this.confusedPairs = confusedPairs;
        browser = new CollectionBrowser(app.Engine, difficultOnly: confusedPairs is not null);
        var kinds = new SegmentedChoice("Card type", CollectionBrowser.Kinds, browser.Kind);
        kinds.Changed += async kind =>
        {
            browser.Kind = kind;
            await LoadAsync();
        };

        var filter = Gtk.DropDown.NewFromStrings(browser.Filters.Select(choice => choice.Label).ToArray());
        filter.SetTooltipText("Show");
        filter.SetHalign(Gtk.Align.Center);
        filter.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() == "selected")
            {
                browser.FilterIndex = (int)filter.GetSelected();
                await LoadAsync();
            }
        };
        search.SetPlaceholderText("Search by writing, reading or meaning");
        search.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() == "text")
            {
                browser.Search = search.GetText();
                await LoadAsync(afterTyping: true);
            }
        };

        var filters = Ui.WrappingRow(8);
        filters.Append(filter);
        if (pin is not null)
        {
            filters.Append(Ui.TextButton("Pin to Quick Practice", async () =>
                await pin(browser.DifficultShortcut)));
        }

        Widget = Ui.Column(14, kinds.Widget, search, filters, results, extras);
        _ = LoadAsync();
    }

    /// <summary>Return from a detail or Compare without losing the current search and pagination.</summary>
    public Task RefreshAsync() => LoadAsync(browser.Offset);

    public void FocusSearch() => search.GrabFocus();

    private async Task LoadAsync(int offset = 0, bool afterTyping = false)
    {
        results.SetSensitive(false);
        extras.SetSensitive(false);
        try
        {
            if (await browser.LoadAsync(offset, afterTyping) is not { } page)
            {
                return;
            }

            Ui.RemoveAllChildren(results);
            Ui.RemoveAllChildren(extras);
            results.SetSensitive(true);
            extras.SetSensitive(true);
            if (page.Total == 0)
            {
                results.Append(Ui.Centered(Ui.Muted(page.EmptyText)));
            }
            else
            {
                if (PageControls(page) is { } controls)
                {
                    results.Append(controls);
                }
                var group = Adw.PreferencesGroup.New();
                foreach (var entry in page.Entries)
                {
                    group.Add(EntryRow(entry, browser.ShowsWords));
                }

                results.Append(group);
            }

            if (confusedPairs is not null && !browser.ShowsWords && browser.FilterIndex == 0 && browser.Search.Length == 0)
            {
                extras.Append(confusedPairs());
            }
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("Could not load the collection", error);
        }
    }

    private Gtk.Widget? PageControls(CardCollection page)
    {
        var end = browser.Offset + page.Entries.Count;
        if (browser.Offset == 0 && end == page.Total)
        {
            if (browser.Practice is null)
            {
                return null;
            }

            var practice = Ui.PrimaryButton("Practice", StartPractice);
            practice.SetHalign(Gtk.Align.Center);
            return practice;
        }

        var previous = Ui.IconButton(Ui.Icons.Back, "Previous page", async () => await LoadAsync(browser.PreviousOffset));
        var next = Ui.IconButton(Ui.Icons.Next, "Next page", async () => await LoadAsync(end));
        previous.SetSensitive(browser.Offset > 0);
        next.SetSensitive(end < page.Total);
        var range = Ui.Muted($"{browser.Offset + 1}–{end} of {page.Total}");
        range.SetWrap(false);
        var controls = Ui.WrappingRow(10, centersLines: true);
        controls.Append(Ui.Row(6, previous, range, next));
        if (browser.Practice is not null)
        {
            controls.Append(Ui.PrimaryButton("Practice", StartPractice));
        }

        return controls;
    }

    private Adw.ActionRow EntryRow(CollectionEntry entry, bool isWord)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(entry.Text));
        row.SetSubtitle(Ui.Escape(CollectionBrowser.Subtitle(entry)));
        row.SetActivatable(true);
        row.OnActivated += async (_, _) => await OpenAsync(entry, isWord);
        row.AddSuffix(MarkButtons.Create(entry.Mark, app, navigator, RefreshMembership));
        return row;
    }

    /// <summary>All cards stay in the full dictionary. Only a filtered view can lose a row.</summary>
    private void RefreshMembership()
    {
        if (browser.HasMembershipFilter)
        {
            _ = LoadAsync(browser.Offset);
        }
    }

    private void StartPractice()
    {
        // A search edit invalidates the previous practice target before the new page arrives.
        if (browser.Practice is { } focus)
        {
            navigator.StartSession(focus: focus);
        }
    }

    private async Task OpenAsync(CollectionEntry entry, bool isWord)
    {
        if (openingDetail)
        {
            return;
        }

        openingDetail = true;
        var revision = browser.Revision;
        try
        {
            if (isWord)
            {
                var word = await browser.GetWordAsync(entry);
                if (revision != browser.Revision || !Widget.GetMapped())
                {
                    return;
                }

                await ShowWordAsync(word);
            }
            else
            {
                // Keep this collection and search instead of navigating back to the main Cards grid.
                await new CharacterDialog(app, navigator, entry.Text).ShowAsync();
            }

            if (revision == browser.Revision && Widget.GetMapped())
            {
                await RefreshAsync();
            }
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("This card could not be opened", error);
        }
        finally
        {
            openingDetail = false;
        }
    }

    private Task ShowWordAsync(WordPresentation word)
    {
        var closed = new TaskCompletionSource();
        var dialog = Adw.Dialog.New();
        var header = Adw.HeaderBar.New();
        if (word.Mark is { } mark)
        {
            header.PackEnd(MarkButtons.Create(mark, app, navigator));
        }

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(WordCardView.Create(word, app), 440));
        dialog.SetChild(toolbar);
        dialog.SetContentWidth(500);
        dialog.SetContentHeight(460);
        dialog.SetTitle("Word");
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        dialog.Present(navigator.Window);
        return closed.Task;
    }
}
