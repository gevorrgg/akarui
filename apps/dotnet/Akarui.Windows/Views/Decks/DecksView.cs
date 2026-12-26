using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// Lessons for the chosen script: rows grouped by kana type, or JLPT levels and the learner's own decks.
/// A deck opens on a page of its own, with Start Exercise, Add to Study and its kanji; a right click
/// or a long press shows a deck at a glance.
/// </summary>
public sealed class DecksView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Grid scriptHost = new();
    private readonly Border levelSlot = new();
    private readonly global::Windows.UI.ViewManagement.UISettings system = new();
    private bool AnimateChanges => Theme.UsesAnimations && system.AnimationsEnabled;
    private PageStack? stack;
    private SearchField searchField = null!;
    private Grid levelHost = null!;
    private Grid contentHost = null!;
    private StackPanel searchResults = null!;
    private readonly WrapPanel selectors = new() { Spacing = 12, LineSpacing = 8, CentersLines = true };
    private ScrollViewer libraryPage = null!;
    private ScrollViewer searchPage = null!;
    private TextBlock learnedLine = null!;
    private readonly LessonBrowser browser = new(app.Engine);
    private SegmentedChoice scriptChoice = null!;
    private SegmentedChoice? levelChoice;
    private int chosenLevel;
    private DeckPage? openDeck;

    public override async Task LoadAsync()
    {
        if (!await browser.LoadAsync(App.LibraryScript))
        {
            return;
        }

        stack = new PageStack(Theme);
        stack.Popped += () =>
        {
            openDeck = null;
            _ = ReloadLibraryAsync();
        };
        stack.SetRoot(CreateLibraryPage());
        ShowScript();
        Content = stack.Host;
    }

    /// <summary>The open deck stays open; the library behind it is read again when it is left.</summary>
    public override Task RefreshAsync() => openDeck is null ? ReloadLibraryAsync() : openDeck.ReloadAsync();

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        if (stack?.HandleKey(args) == true)
        {
            return;
        }

        var isControlDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (isControlDown && args.Key == VirtualKey.F && openDeck is null)
        {
            searchField?.FocusText();
            args.Handled = true;
        }
    }

    // The library

    private async Task ChangeScriptAsync(string script)
    {
        App.LibraryScript = script;

        try
        {
            if (await browser.LoadAsync(script))
            {
                ShowScript();
            }
        }
        catch (Exception error)
        {
            App.LibraryScript = browser.ShownScript;
            scriptChoice.Show(browser.ShownScript);
            await Navigator.ShowErrorAsync("The lessons could not be loaded", error);
        }
    }

    public override void Leave() => browser.Leave();

    private FrameworkElement CreateLibraryPage()
    {
        searchField = new SearchField("Search Lessons", DeckWording.SearchPlaceholder(browser.Library.IsKana), Theme);
        searchField.Changed += async _ => await SearchAsync(afterTyping: true);
        scriptChoice = new SegmentedChoice("Script", BrowseState.ScriptChoices, App.LibraryScript, Theme)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        scriptChoice.Changed += async script => await ChangeScriptAsync(script);
        // Keep both hosts alive. Reposition the actual measured controls rather than reserving
        // the wider JLPT size for kana, including when the controls wrap onto two lines.
        selectors.Children.Add(scriptChoice);
        selectors.Children.Add(levelSlot);
        learnedLine = Ui.Centered(Ui.Muted("", Theme, Ui.CaptionSize));
        var header = Ui.Column(10, selectors, learnedLine);
        var searchRow = CreateCenteredColumns(Ui.WithMargin(header, 24, 4, 24, 0), 820);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(searchRow);
        Grid.SetRow(scriptHost, 1);
        layout.Children.Add(scriptHost);

        var addButton = Ui.IconButton(Glyphs.Add, "New Lesson", (_, _) => _ = CreateDeckAsync(), 36);
        return stack!.CreatePage("Lessons", layout, [addButton], showsBack: false, search: searchField);
    }

    /// <summary>Keep the header and script picker alive; only replace the current group picker and list.</summary>
    private void ShowScript()
    {
        chosenLevel = browser.Library.InitialLevel(App.Preferences.DecksLevel);
        levelChoice = null;
        selectors.ChildrenTransitions = AnimateChanges ? [new RepositionThemeTransition()] : [];
        levelSlot.Child = null;
        levelSlot.Visibility = browser.Library.Levels?.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        levelHost = new Grid();
        searchResults = Ui.Column(12);
        libraryPage = CreatePage(levelHost, 820);
        searchPage = CreatePage(searchResults, 820);
        contentHost = new Grid { Background = Theme.PageBrush };
        contentHost.Children.Add(libraryPage);
        ShowLibrary(slide: null);

        searchField.Reset(DeckWording.SearchPlaceholder(browser.Library.IsKana));
        Motion.CrossfadeTo(scriptHost, contentHost, AnimateChanges);
    }

    private void ShowLibrary(SlideDirection? slide)
    {
        var levels = browser.Library.Levels ?? [];
        var level = levels.FirstOrDefault(entry => entry.Level == chosenLevel) ?? levels.FirstOrDefault();

        if (levelChoice is null && levels.Count > 0)
        {
            AddLevelControls(levels, level);
        }

        ShowLearnedCount(level);

        var list = CreateLevelList(browser.Library.Custom ?? [], level);

        if (slide is SlideDirection direction)
        {
            Motion.SlideTo(levelHost, list, direction, AnimateChanges);
        }
        else
        {
            levelHost.Children.Clear();
            levelHost.Children.Add(list);
        }
    }

    /// <summary>The kanji level or kana group picker and the line under it.</summary>
    private void AddLevelControls(IReadOnlyList<DeckLevel> levels, DeckLevel? shownLevel)
    {
        var choices = levels.Select(entry => new Choice(AkaruiJson.ToElement(entry.Level), entry.Name.Replace("JLPT ", ""))).ToList();
        var label = browser.Library.IsKana ? "Group" : "Level";
        levelChoice = new SegmentedChoice(label, choices, (shownLevel?.Level ?? 5).ToString(), Theme, compact: choices.Count > 3) { HorizontalAlignment = HorizontalAlignment.Center };
        levelChoice.Changed += value => ChooseLevel(int.Parse(value));
        levelSlot.Child = levelChoice;
    }

    /// <summary>"120 of 300 learned" under the picker, hidden when the engine sent no counts.</summary>
    private void ShowLearnedCount(DeckLevel? level)
    {
        var hasCounts = level?.LearnedCount is not null && level.TotalCount is not null;
        learnedLine.Text = hasCounts ? $"{level!.LearnedCount} of {level.TotalCount} learned" : "";
        learnedLine.Visibility = hasCounts ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChooseLevel(int level)
    {
        if (browser.IsLoading)
        {
            return;
        }

        var order = (browser.Library.Levels ?? []).Select(entry => entry.Level).ToList();
        var isForward = order.IndexOf(level) >= order.IndexOf(chosenLevel);
        chosenLevel = level;

        if (!browser.Library.IsKana)
        {
            App.SavePreferences(App.Preferences with { DecksLevel = level });
        }

        ShowLibrary(isForward ? SlideDirection.FromRight : SlideDirection.FromLeft);
    }

    private StackPanel CreateLevelList(IReadOnlyList<DeckSummary> custom, DeckLevel? level)
    {
        var column = Ui.Column(22);

        if (custom.Count > 0)
        {
            column.Children.Add(CreateDeckGroup("My Lessons", custom, showsLevel: false));
        }

        if (level is not null)
        {
            var group = Ui.Column(10, CreateDeckGroup(level.Name, level.Decks, showsLevel: false));

            if (level.Description.Length > 0)
            {
                var description = Ui.Muted(level.Description, Theme, Ui.CaptionSize);
                description.Margin = new Thickness(4, 0, 0, 0);
                group.Children.Add(description);
            }

            column.Children.Add(group);
        }

        return column;
    }

    private StackPanel CreateDeckGroup(string title, IReadOnlyList<DeckSummary> decks, bool showsLevel)
    {
        return ListGroup.Create(title, decks.Select(deck => (UIElement)CreateDeckRow(deck, showsLevel)), Theme);
    }

    /// <summary>A lesson in the library: a preview, its name, its size and how much of it is learned.</summary>
    private Button CreateDeckRow(DeckSummary deck, bool showsLevel)
    {
        var suffixes = new List<UIElement>();

        if (deck.IsInStudy)
        {
            suffixes.Add(InStudyCheckmark());
        }

        suffixes.Add(LearnedOfTotal(deck));

        var row = ListRow.Create(Theme, deck.Name, DeckWording.RowDetail(deck, showsLevel), FirstKanjiPreview(deck), suffixes,
            open: () => _ = OpenDeckAsync(deck.Id),
            shouldOpen: Navigator.Peek.ShouldOpen);
        // Held down, it shows the deck at a glance until it is let go.
        Navigator.Peek.AttachDeck(row, deck.Id, App.Engine, Theme);

        return row;
    }

    /// <summary>A few characters at the start of the row.</summary>
    private TextBlock FirstKanjiPreview(DeckSummary deck)
    {
        var preview = Ui.Japanese(deck.RowPreview, Theme, 20);
        preview.TextWrapping = TextWrapping.NoWrap;
        preview.Width = 70;

        return preview;
    }

    private UIElement InStudyCheckmark()
    {
        var check = Ui.Icon(Glyphs.Check, 14);
        check.Foreground = new SolidColorBrush(Theme.Good);
        ToolTipService.SetToolTip(check, "In your study list");

        return check;
    }

    /// <summary>"12/80": how many of the deck's kanji are learned.</summary>
    private StackPanel LearnedOfTotal(DeckSummary deck)
    {
        var count = ListRow.Detail($"{deck.LearnedCount}/{deck.Count}", Theme);
        ToolTipService.SetToolTip(count, $"{deck.LearnedCount} of {deck.Count} learned");

        var progress = new ProgressBar { Maximum = Math.Max(1, deck.Count), Value = deck.LearnedCount };
        var result = Ui.Column(4, count, progress);
        result.Width = 62;

        return result;
    }

    private async Task ReloadLibraryAsync()
    {
        try
        {
            var changedScript = App.LibraryScript != browser.ShownScript;

            if (await browser.LoadAsync(App.LibraryScript))
            {
                if (changedScript)
                {
                    scriptChoice.Show(browser.ShownScript);
                    ShowScript();

                    return;
                }

                ShowLibrary(slide: null);
                await SearchAsync(afterTyping: false);
            }
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The lessons could not be loaded", error);
        }
    }

    private string SearchText => searchField.Text.Trim();

    private async Task SearchAsync(bool afterTyping)
    {
        var query = SearchText;
        DeckLibrary? found;

        try
        {
            found = await browser.SearchAsync(query, afterTyping);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The lessons could not be searched", error);

            return;
        }

        if (browser.IsLoading || query != SearchText)
        {
            return;
        }

        if (query.Length == 0)
        {
            SetSearching(false);
            ShowContent(libraryPage);

            return;
        }

        if (found is null)
        {
            return;
        }

        // The search field stays on top, with the results below it.
        searchResults.Children.Clear();
        var results = found.Results ?? [];

        if (results.Count == 0)
        {
            var title = Ui.Centered(Ui.Heading("No Lessons Found", Theme, Ui.BodyLargeSize));
            var explanation = Ui.Centered(Ui.Muted(DeckWording.EmptySearch(found.IsKana), Theme));
            explanation.TextAlignment = TextAlignment.Center;
            searchResults.Children.Add(Ui.WithMargin(Ui.Column(6, title, explanation), 0, 40, 0, 0));
        }
        else
        {
            searchResults.Children.Add(CreateDeckGroup("Lessons", results, showsLevel: true));
        }

        SetSearching(true);
        ShowContent(searchPage);
    }

    private void SetSearching(bool searching)
    {
        if (levelChoice is not null)
        {
            levelSlot.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
        }

        learnedLine.Visibility = !searching && learnedLine.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowContent(ScrollViewer page)
    {
        if (contentHost.Children.Count == 1 && contentHost.Children[0] == page)
        {
            return;
        }

        contentHost.Children.Clear();
        contentHost.Children.Add(page);
    }


    // A deck's own page

    private async Task OpenDeckAsync(string id)
    {
        if (browser.IsLoading)
        {
            return;
        }

        var revision = browser.Revision;

        try
        {
            var detail = await App.Engine.SendAsync<DeckDetail>("deck", new { id });

            if (revision != browser.Revision)
            {
                return;
            }

            ShowDeck(detail);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The lesson could not be opened", error);
        }
    }

    private void ShowDeck(DeckDetail detail)
    {
        openDeck = new DeckPage(App, Navigator, stack!, detail, deleted: () => stack!.Pop());
        stack!.Push(openDeck.Element);
    }

    private async Task CreateDeckAsync()
    {
        if (browser.IsLoading || browser.Library.Editor is not { } editor)
        {
            return;
        }

        var revision = browser.Revision;
        var script = browser.Library.Script;
        var made = await DeckEditor.EditAsync(Navigator, Theme, "New Lesson", editor, "", "", "", (name, description, symbols) =>
            App.Engine.SendAsync<DeckDetail>("deck.create", new { script, name, description, symbols }));

        if (made is not null && revision == browser.Revision)
        {
            // Creation already returns the complete lesson. Refresh the list once, when we go back.
            ShowDeck(made);
        }
    }
}
