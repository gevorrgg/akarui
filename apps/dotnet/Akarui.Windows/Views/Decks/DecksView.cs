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
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// The deck library, as on the Mac: the JLPT levels side by side, each level's decks in a list, and the
/// learner's own decks above them. Search finds decks by name, topic and the meanings of their kanji.
/// A deck opens on a page of its own, with Start Exercise, Add to Study and its kanji; a right click
/// or a long press shows a deck at a glance.
/// </summary>
public sealed class DecksView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Grid levelHost = new();
    private readonly StackPanel searchResults = Ui.Column(12);
    private readonly StackPanel levelControls = Ui.Column(10);
    private readonly SearchField searchField = new("Search Lessons", "Names, topics, meanings or kanji", app.Theme);
    private readonly Grid contentHost = new();
    private PageStack? stack;
    private ScrollViewer? libraryPage;
    private ScrollViewer? searchPage;
    private DeckLibrary? library;
    private SegmentedChoice? levelChoice;
    private TextBlock? learnedLine;
    private int chosenLevel;
    private CancellationTokenSource? searchDelay;
    /// <summary>Counts searches, so the answer to an older one that arrives late is not shown.</summary>
    private int latestSearchNumber;
    private DeckPage? openDeck;

    public override async Task LoadAsync()
    {
        chosenLevel = App.Preferences.DecksLevel;
        library = await App.Engine.SendAsync<DeckLibrary>("decks");
        stack = new PageStack(Theme);
        stack.Popped += () =>
        {
            openDeck = null;
            _ = ReloadLibraryAsync();
        };
        stack.SetRoot(CreateLibraryPage());
        ShowLibrary(slide: null);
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
            searchField.FocusText();
            args.Handled = true;
        }
    }

    // The library

    private FrameworkElement CreateLibraryPage()
    {
        searchField.MaxWidth = 560;
        searchField.Changed += text => SearchSoon(text.Trim());

        var libraryColumn = Ui.Column(14, levelControls, levelHost);
        libraryPage = CreatePage(libraryColumn, 820);
        searchPage = CreatePage(searchResults, 820);
        contentHost.Children.Add(libraryPage);

        // The search field stays above the library or the results, whichever is shown.
        var searchRow = CreateCenteredColumns(Ui.WithMargin(new Border { Child = searchField }, 24, 4, 24, 0), 820);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(searchRow);
        Grid.SetRow(contentHost, 1);
        layout.Children.Add(contentHost);

        var add = Ui.IconButton(Glyphs.Add, "New Lesson", (_, _) => _ = CreateDeckAsync(), 36);

        return stack!.CreatePage("Lessons", layout, [add], showsBack: false);
    }

    private void ShowLibrary(SlideDirection? slide)
    {
        if (library is null)
        {
            return;
        }

        var levels = library.Levels ?? [];
        var level = levels.FirstOrDefault(entry => entry.Level == chosenLevel) ?? levels.FirstOrDefault();

        if (levelChoice is null && levels.Count > 0)
        {
            AddLevelControls(levels, level);
        }

        ShowLearnedCount(level);

        var list = CreateLevelList(library.Custom ?? [], level);

        if (slide is SlideDirection direction)
        {
            Motion.SlideTo(levelHost, list, direction, Theme.UsesAnimations);
        }
        else
        {
            levelHost.Children.Clear();
            levelHost.Children.Add(list);
        }
    }

    /// <summary>The N5…N1 picker and the line under it, made once the first library arrives.</summary>
    private void AddLevelControls(IReadOnlyList<DeckLevel> levels, DeckLevel? shownLevel)
    {
        var choices = levels.Select(entry => new Choice(AkaruiJson.ToElement(entry.Level), entry.Name.Replace("JLPT ", ""))).ToList();
        levelChoice = new SegmentedChoice("Level", choices, (shownLevel?.Level ?? 5).ToString(), Theme) { HorizontalAlignment = HorizontalAlignment.Center };
        levelChoice.Changed += value => ChooseLevel(int.Parse(value));
        learnedLine = Ui.Centered(Ui.Muted("", Theme, Ui.CaptionSize));
        levelControls.Children.Add(levelChoice);
        levelControls.Children.Add(learnedLine);
    }

    /// <summary>"120 of 300 learned" under the picker, hidden when the engine sent no counts.</summary>
    private void ShowLearnedCount(DeckLevel? level)
    {
        if (learnedLine is null)
        {
            return;
        }

        var hasCounts = level?.LearnedCount is not null && level.TotalCount is not null;
        learnedLine.Text = hasCounts ? $"{level!.LearnedCount} of {level.TotalCount} learned" : "";
        learnedLine.Visibility = hasCounts ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChooseLevel(int level)
    {
        var order = (library?.Levels ?? []).Select(entry => entry.Level).ToList();
        var isForward = order.IndexOf(level) >= order.IndexOf(chosenLevel);
        chosenLevel = level;
        App.SavePreferences(App.Preferences with { DecksLevel = level });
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
            column.Children.Add(CreateDeckGroup(level.Name, level.Decks, showsLevel: false));

            if (level.Description.Length > 0)
            {
                var description = Ui.Muted(level.Description, Theme, Ui.CaptionSize);
                description.Margin = new Thickness(4, -12, 0, 0);
                column.Children.Add(description);
            }
        }

        return column;
    }

    private StackPanel CreateDeckGroup(string title, IReadOnlyList<DeckSummary> decks, bool showsLevel)
    {
        return ListGroup.Create(title, decks.Select(deck => (UIElement)CreateDeckRow(deck, showsLevel)), Theme);
    }

    /// <summary>A deck in the library: its first kanji, its name, its size and how much of it is learned.</summary>
    private Button CreateDeckRow(DeckSummary deck, bool showsLevel)
    {
        var suffixes = new List<UIElement>();

        if (deck.IsInStudy)
        {
            suffixes.Add(InStudyCheckmark());
        }

        var isStarted = deck.LearnedCount > 0 || deck.LearningCount > 0;

        if (isStarted)
        {
            suffixes.Add(LearnedOfTotal(deck));
        }

        var row = ListRow.Create(Theme, deck.Name, DeckWording.RowDetail(deck, showsLevel), FirstKanjiPreview(deck), suffixes,
            open: () => _ = OpenDeckAsync(deck.Id),
            shouldOpen: Navigator.Peek.ShouldOpen);
        // Held down, it shows the deck at a glance until it is let go.
        Navigator.Peek.AttachDeck(row, deck.Id, App.Engine, Theme);

        return row;
    }

    /// <summary>The deck's first three kanji, at the start of its row.</summary>
    private TextBlock FirstKanjiPreview(DeckSummary deck)
    {
        var firstThree = string.Concat(deck.Preview.EnumerateRunes().Take(3).Select(rune => rune.ToString()));
        var preview = Ui.Japanese(firstThree, Theme, 20);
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
    private TextBlock LearnedOfTotal(DeckSummary deck)
    {
        var count = ListRow.Detail($"{deck.LearnedCount}/{deck.Count}", Theme);
        ToolTipService.SetToolTip(count, $"{deck.LearnedCount} of {deck.Count} learned");

        return count;
    }

    private async Task ReloadLibraryAsync()
    {
        try
        {
            library = await App.Engine.SendAsync<DeckLibrary>("decks");
            ShowLibrary(slide: null);

            var query = searchField.Text.Trim();

            if (query.Length > 0)
            {
                await SearchAsync(query);
            }
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The lessons could not be loaded", error);
        }
    }

    // Search

    /// <summary>Searches when typing pauses, not on every key.</summary>
    private void SearchSoon(string query)
    {
        searchDelay?.Cancel();

        if (query.Length == 0)
        {
            ShowContent(libraryPage!);

            return;
        }

        var delay = new CancellationTokenSource();
        searchDelay = delay;
        _ = SearchAfterPauseAsync(query, delay.Token);
    }

    private async Task SearchAfterPauseAsync(string query, CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(200, cancellation);
            await SearchAsync(query);
        }
        catch (TaskCanceledException)
        {
            // More was typed.
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The lessons could not be searched", error);
        }
    }

    private async Task SearchAsync(string query)
    {
        var number = ++latestSearchNumber;
        var found = await App.Engine.SendAsync<DeckLibrary>("decks", new { search = query });

        if (number != latestSearchNumber)
        {
            return;
        }

        // The search field stays on top, with the results below it.
        searchResults.Children.Clear();
        var results = found.Results ?? [];

        if (results.Count == 0)
        {
            var title = Ui.Centered(Ui.Heading("No Lessons Found", Theme, Ui.BodyLargeSize));
            var explanation = Ui.Centered(Ui.Muted("Searched in lesson names, topics and related words, and in what each kanji means.", Theme));
            explanation.TextAlignment = TextAlignment.Center;
            searchResults.Children.Add(Ui.WithMargin(Ui.Column(6, title, explanation), 0, 40, 0, 0));
        }
        else
        {
            searchResults.Children.Add(CreateDeckGroup("Lessons", results, showsLevel: true));
        }

        ShowContent(searchPage!);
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
        try
        {
            var detail = await App.Engine.SendAsync<DeckDetail>("deck", new { id });
            openDeck = new DeckPage(App, Navigator, stack!, detail, deleted: () => stack!.Pop());
            stack!.Push(openDeck.Element);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The lesson could not be opened", error);
        }
    }

    private async Task CreateDeckAsync()
    {
        var made = await DeckEditor.EditAsync(Navigator, Theme, "New Lesson", "", "", "", async (name, description, symbols) =>
            await App.Engine.SendAsync<DeckDetail>("deck.create", new { name, description, symbols }));

        if (made is not null)
        {
            await ReloadLibraryAsync();
            await OpenDeckAsync(made.Id);
        }
    }
}
