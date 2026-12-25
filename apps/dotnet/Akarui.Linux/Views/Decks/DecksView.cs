using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The deck library, as on the Mac: the JLPT levels side by side, each level's decks in a list, and the
/// learner's own decks above them. Search finds decks by name, topic and the meanings of their kanji.
/// A deck opens on a page of its own, with Start Exercise, Add to Study and its kanji; a long press
/// or a right click shows a deck at a glance.
/// </summary>
public sealed class DecksView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Adw.NavigationView navigation = Adw.NavigationView.New();
    private readonly Gtk.Stack levelSlides = Gtk.Stack.New();
    private readonly Gtk.Stack contentStack = Gtk.Stack.New();
    private readonly Gtk.Box searchResults = Ui.Column(0);
    private readonly Gtk.SearchBar searchBar = Gtk.SearchBar.New();
    private readonly Gtk.SearchEntry searchEntry = Gtk.SearchEntry.New();
    private readonly Gtk.Box levelControls = Ui.Column(10);
    private DeckLibrary? library;
    private SegmentedChoice? levelChoice;
    private Gtk.Label? learnedLine;
    private int chosenLevel;
    private CancellationTokenSource? searchDelay;
    /// <summary>Counts searches, so the answer to an older one that arrives late is not shown.</summary>
    private int latestSearchNumber;
    private DeckPage? openDeck;

    public override string Title => "Lessons";

    public override async Task LoadAsync()
    {
        chosenLevel = App.Preferences.DecksLevel;
        library = await App.Engine.SendAsync<DeckLibrary>("decks");
        navigation.Add(CreateLibraryPage());
        navigation.OnPopped += (_, _) =>
        {
            openDeck = null;
            _ = ReloadLibraryAsync();
        };
        ShowLibrary(slide: null);
        SetContentWithoutHeader(navigation);
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;

        if (isControl && key == Gdk.Constants.KEY_f && openDeck is null)
        {
            searchBar.SetSearchMode(true);
            searchEntry.GrabFocus();

            return true;
        }

        return false;
    }

    // The library

    private Adw.NavigationPage CreateLibraryPage()
    {
        var header = Navigator.CreateHeaderBar("Lessons");

        var searchButton = Gtk.ToggleButton.New();
        searchButton.SetIconName(Ui.Icons.Search);
        searchButton.SetTooltipText("Search Lessons (Ctrl+F)");
        searchButton.BindProperty("active", searchBar, "search-mode-enabled", GObject.BindingFlags.Bidirectional | GObject.BindingFlags.SyncCreate);

        var addButton = Ui.IconButton(Ui.Icons.Add, "New Lesson", () => _ = CreateDeckAsync());
        header.PackEnd(addButton);
        header.PackEnd(searchButton);

        searchEntry.SetPlaceholderText("Names, topics, meanings or kanji");
        searchEntry.SetHexpand(true);
        var searchClamp = Adw.Clamp.New();
        searchClamp.SetMaximumSize(560);
        searchClamp.SetChild(searchEntry);
        searchBar.SetChild(searchClamp);
        searchBar.ConnectEntry(searchEntry);
        searchEntry.OnSearchChanged += (_, _) => SearchSoon(searchEntry.GetText().Trim());
        searchBar.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "search-mode-enabled" && !searchBar.GetSearchMode())
            {
                searchEntry.SetText("");
            }
        };

        levelSlides.SetVexpand(true);
        levelSlides.SetHhomogeneous(false);
        levelSlides.SetVhomogeneous(false);
        levelSlides.SetInterpolateSize(true);

        var libraryColumn = Ui.Column(14, levelControls, levelSlides);
        contentStack.AddNamed(Ui.Page(libraryColumn, 820), "library");
        contentStack.AddNamed(Ui.Page(searchResults, 820), "search");
        contentStack.SetTransitionType(Gtk.StackTransitionType.Crossfade);
        contentStack.SetTransitionDuration(150);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.AddTopBar(searchBar);
        toolbar.SetContent(contentStack);

        var page = Adw.NavigationPage.New(toolbar, "Lessons");
        page.SetTag("library");

        return page;
    }

    private void ShowLibrary(bool? slide)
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
        var movesForward = slide ?? true;
        var animates = slide is not null && Theme.UsesAnimations;
        Motion.SlideTo(levelSlides, list, movesForward, animates);
    }

    /// <summary>The N5…N1 picker and the line under it, made once the first library arrives.</summary>
    private void AddLevelControls(IReadOnlyList<DeckLevel> levels, DeckLevel? shownLevel)
    {
        var choices = levels.Select(entry => new Choice(AkaruiJson.ToElement(entry.Level), entry.Name.Replace("JLPT ", ""))).ToList();
        levelChoice = new SegmentedChoice("Level", choices, (shownLevel?.Level ?? 5).ToString());
        levelChoice.Changed += value => ChooseLevel(int.Parse(value));
        learnedLine = Ui.Centered(Ui.Muted("", "caption-text"));
        levelControls.Append(levelChoice.Widget);
        levelControls.Append(learnedLine);
    }

    /// <summary>"120 of 300 learned" under the picker, hidden when the engine sent no counts.</summary>
    private void ShowLearnedCount(DeckLevel? level)
    {
        if (learnedLine is null)
        {
            return;
        }

        var hasCounts = level?.LearnedCount is not null && level.TotalCount is not null;
        learnedLine.SetText(hasCounts ? $"{level!.LearnedCount} of {level.TotalCount} learned" : "");
        learnedLine.SetVisible(hasCounts);
    }

    private void ChooseLevel(int level)
    {
        var order = (library?.Levels ?? []).Select(entry => entry.Level).ToList();
        var isForward = order.IndexOf(level) >= order.IndexOf(chosenLevel);
        chosenLevel = level;
        App.SavePreferences(App.Preferences with { DecksLevel = level });
        ShowLibrary(isForward);
    }

    private Gtk.Box CreateLevelList(IReadOnlyList<DeckSummary> custom, DeckLevel? level)
    {
        var column = Ui.Column(22);

        if (custom.Count > 0)
        {
            column.Append(CreateDeckGroup("My Lessons", custom, showsLevel: false));
        }

        if (level is not null)
        {
            column.Append(CreateDeckGroup(level.Name, level.Decks, showsLevel: false));

            if (level.Description.Length > 0)
            {
                var description = Ui.Muted(level.Description, "caption-text");
                description.SetMarginTop(-12);
                description.SetMarginStart(4);
                column.Append(description);
            }
        }

        return column;
    }

    private Adw.PreferencesGroup CreateDeckGroup(string title, IReadOnlyList<DeckSummary> decks, bool showsLevel)
    {
        var group = Adw.PreferencesGroup.New();
        group.SetTitle(Ui.Escape(title));

        foreach (var deck in decks)
        {
            group.Add(CreateDeckRow(deck, showsLevel));
        }

        return group;
    }

    /// <summary>A deck in the library: its first kanji, its name, its size and how much of it is learned.</summary>
    private Adw.ActionRow CreateDeckRow(DeckSummary deck, bool showsLevel)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(deck.Name));
        row.SetSubtitle(Ui.Escape(DeckWording.RowDetail(deck, showsLevel)));
        row.SetSubtitleLines(2);
        row.SetActivatable(true);
        row.AddPrefix(FirstKanjiPreview(deck));

        if (deck.IsInStudy)
        {
            row.AddSuffix(InStudyCheckmark());
        }

        var isStarted = deck.LearnedCount > 0 || deck.LearningCount > 0;

        if (isStarted)
        {
            row.AddSuffix(LearnedOfTotal(deck));
        }

        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.OnActivated += (_, _) => _ = OpenDeckAsync(deck.Id);

        // Held down, it shows the deck at a glance until it is let go.
        Navigator.Peek.AttachDeck(row, deck.Id, App.Engine, Theme);

        return row;
    }

    /// <summary>The deck's first three kanji, at the start of its row.</summary>
    private Gtk.Label FirstKanjiPreview(DeckSummary deck)
    {
        var firstThree = string.Concat(deck.Preview.EnumerateRunes().Take(3).Select(rune => rune.ToString()));
        var preview = Ui.Japanese(firstThree, Theme, 20);
        preview.SetWrap(false);
        preview.SetSizeRequest(70, -1);
        preview.SetXalign(0);

        return preview;
    }

    private static Gtk.Image InStudyCheckmark()
    {
        var check = Gtk.Image.NewFromIconName("emblem-ok-symbolic");
        check.AddCssClass("tone-good");
        check.SetTooltipText("In your study list");

        return check;
    }

    /// <summary>"12/80": how many of the deck's kanji are learned.</summary>
    private static Gtk.Label LearnedOfTotal(DeckSummary deck)
    {
        var count = Ui.Muted($"{deck.LearnedCount}/{deck.Count}", "caption-text", "numeric");
        count.SetWrap(false);
        count.SetTooltipText($"{deck.LearnedCount} of {deck.Count} learned");
        count.SetValign(Gtk.Align.Center);

        return count;
    }

    private async Task ReloadLibraryAsync()
    {
        try
        {
            library = await App.Engine.SendAsync<DeckLibrary>("decks");
            ShowLibrary(slide: null);

            if (searchEntry.GetText().Trim().Length > 0)
            {
                await SearchAsync(searchEntry.GetText().Trim());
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
            contentStack.SetVisibleChildName("library");

            return;
        }

        var delay = new CancellationTokenSource();
        searchDelay = delay;
        _ = Task.Delay(200, delay.Token).ContinueWith(task =>
        {
            if (!task.IsCanceled)
            {
                _ = SearchAsync(query);
            }
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private async Task SearchAsync(string query)
    {
        var number = ++latestSearchNumber;
        var found = await App.Engine.SendAsync<DeckLibrary>("decks", new { search = query });

        if (number != latestSearchNumber)
        {
            return;
        }

        Ui.RemoveAllChildren(searchResults);
        var results = found.Results ?? [];

        if (results.Count == 0)
        {
            var status = Adw.StatusPage.New();
            status.SetIconName(Ui.Icons.Search);
            status.SetTitle("No Lessons Found");
            status.SetDescription("Searched in lesson names, topics and related words, and in what each kanji means.");
            searchResults.Append(status);
        }
        else
        {
            searchResults.Append(CreateDeckGroup("Lessons", results, showsLevel: true));
        }

        contentStack.SetVisibleChildName("search");
    }


    // A deck's own page

    private async Task OpenDeckAsync(string id)
    {
        try
        {
            var detail = await App.Engine.SendAsync<DeckDetail>("deck", new { id });
            openDeck = new DeckPage(App, Navigator, detail, deleted: () => navigation.Pop());
            navigation.Push(openDeck.Page);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The lesson could not be opened", error);
        }
    }

    private async Task CreateDeckAsync()
    {
        var made = await DeckEditor.EditAsync(Navigator.Window, Theme, "New Lesson", "", "", "", async (name, description, symbols) =>
            await App.Engine.SendAsync<DeckDetail>("deck.create", new { name, description, symbols }));

        if (made is not null)
        {
            await ReloadLibraryAsync();
            await OpenDeckAsync(made.Id);
        }
    }
}
