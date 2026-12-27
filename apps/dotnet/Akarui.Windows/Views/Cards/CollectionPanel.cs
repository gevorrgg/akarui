using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Views;

/// <summary>The dictionary and personal collections in Cards, or the Difficult Cards view in Exercises.</summary>
internal sealed class CollectionPanel
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly CollectionBrowser browser;
    private bool openingDetail;
    private readonly SearchField search;
    private readonly StackPanel results = Ui.Column(12);
    private readonly StackPanel extras = Ui.Column(16);
    private readonly Func<UIElement>? confusedPairs;
    private Theme Theme => app.Theme;

    public StackPanel Widget { get; }

    public CollectionPanel(AppState app, INavigator navigator, Func<UIElement>? confusedPairs = null,
        Func<string, Task>? pin = null)
    {
        this.app = app;
        this.navigator = navigator;
        this.confusedPairs = confusedPairs;
        browser = new CollectionBrowser(app.Engine, difficultOnly: confusedPairs is not null);
        var kinds = new SegmentedChoice("Card type", CollectionBrowser.Kinds, browser.Kind, Theme);
        kinds.Changed += async kind =>
        {
            browser.Kind = kind;
            await LoadAsync();
        };

        var filter = new ComboBox
        {
            ItemsSource = browser.Filters.Select(choice => choice.Label).ToArray(), SelectedIndex = 0,
        };
        AutomationProperties.SetName(filter, "Show");
        filter.SelectionChanged += async (_, _) =>
        {
            if (filter.SelectedIndex >= 0)
            {
                browser.FilterIndex = filter.SelectedIndex;
                await LoadAsync();
            }
        };
        search = new SearchField("Search collection", "Search by writing, reading or meaning", Theme);
        search.Changed += async text =>
        {
            browser.Search = text;
            await LoadAsync(afterTyping: true);
        };

        var filters = new WrapPanel { Spacing = 8, CentersLines = true };
        filters.Children.Add(filter);
        if (pin is not null)
        {
            filters.Children.Add(Ui.TextButton("Pin to Quick Practice", async (_, _) =>
                await pin(browser.DifficultShortcut)));
        }

        Widget = Ui.Column(14, Ui.Centered(kinds), search, filters, results, extras);
        _ = LoadAsync();
    }

    /// <summary>Return from a detail or Compare without losing the current search and pagination.</summary>
    public Task RefreshAsync() => LoadAsync(browser.Offset);

    public void FocusSearch() => search.FocusText();

    private async Task LoadAsync(int offset = 0, bool afterTyping = false)
    {
        results.IsHitTestVisible = false;
        extras.IsHitTestVisible = false;
        try
        {
            if (await browser.LoadAsync(offset, afterTyping) is not { } page)
            {
                return;
            }

            results.Children.Clear();
            extras.Children.Clear();
            results.IsHitTestVisible = true;
            extras.IsHitTestVisible = true;
            if (page.Total == 0)
            {
                results.Children.Add(Ui.Centered(Ui.Muted(page.EmptyText, Theme)));
            }
            else
            {
                if (PageControls(page) is { } controls)
                {
                    results.Children.Add(controls);
                }
                var rows = page.Entries.Select(entry => EntryRow(entry, browser.ShowsWords));
                results.Children.Add(ListGroup.Box(rows, Theme));
            }

            if (confusedPairs is not null && !browser.ShowsWords && browser.FilterIndex == 0 && browser.Search.Length == 0)
            {
                extras.Children.Add(confusedPairs());
            }
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("Could not load the collection", error);
        }
    }

    private UIElement? PageControls(CardCollection page)
    {
        var end = browser.Offset + page.Entries.Count;
        if (browser.Offset == 0 && end == page.Total)
        {
            return browser.Practice is null ? null : Ui.Centered(Ui.PrimaryButton("Practice", (_, _) => StartPractice()));
        }

        var previous = Ui.IconButton(Glyphs.Previous, "Previous page", async (_, _) => await LoadAsync(browser.PreviousOffset));
        var next = Ui.IconButton(Glyphs.Next, "Next page", async (_, _) => await LoadAsync(end));
        previous.IsEnabled = browser.Offset > 0;
        next.IsEnabled = end < page.Total;
        var range = Ui.Muted($"{browser.Offset + 1}–{end} of {page.Total}", Theme);
        range.TextWrapping = TextWrapping.NoWrap;
        range.VerticalAlignment = VerticalAlignment.Center;
        var controls = new WrapPanel { Spacing = 10, CentersLines = true };
        controls.Children.Add(Ui.Row(6, previous, range, next));
        if (browser.Practice is not null)
        {
            controls.Children.Add(Ui.PrimaryButton("Practice", (_, _) => StartPractice()));
        }

        return controls;
    }

    private Grid EntryRow(CollectionEntry entry, bool isWord)
    {
        var row = ListRow.Create(Theme, entry.Text, CollectionBrowser.Subtitle(entry), null, [],
            () => _ = OpenAsync(entry, isWord), showsChevron: false);
        var marks = MarkButtons.Create(entry.Mark, app, navigator, RefreshMembership);
        return ExerciseRows.WithButtonsAtTheEnd(row, marks);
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
                if (revision != browser.Revision || !Widget.IsLoaded)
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

            if (revision == browser.Revision && Widget.IsLoaded)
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

    private async Task ShowWordAsync(WordPresentation word)
    {
        var card = WordCardView.Create(word, app);
        if (word.Mark is { } mark)
        {
            card.Children.Insert(0, Ui.Centered(MarkButtons.Create(mark, app, navigator)));
        }

        var dialog = new ContentDialog
        {
            XamlRoot = navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
            Title = "Word",
            Content = new ScrollViewer { Content = card, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            CloseButtonText = "Done",
        }.ClosedByClickOutside().OpeningSmoothly(Theme.UsesAnimations);
        await dialog.ShowAsync();
    }
}
