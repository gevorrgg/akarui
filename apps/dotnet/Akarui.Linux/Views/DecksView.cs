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
    private int searchNumber;
    private DeckPageView? openDeck;

    public override string Title => "Decks";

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
        var header = Navigator.CreateHeaderBar("Decks");

        var searchButton = Gtk.ToggleButton.New();
        searchButton.SetIconName(Ui.Icons.Search);
        searchButton.SetTooltipText("Search Decks (Ctrl+F)");
        searchButton.BindProperty("active", searchBar, "search-mode-enabled", GObject.BindingFlags.Bidirectional | GObject.BindingFlags.SyncCreate);

        var addButton = Ui.IconButton(Ui.Icons.Add, "New Deck", () => _ = CreateDeckAsync());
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

        var page = Adw.NavigationPage.New(toolbar, "Decks");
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
            var choices = levels.Select(entry => new Choice(AkaruiJson.ToElement(entry.Level), entry.Name.Replace("JLPT ", ""))).ToList();
            levelChoice = new SegmentedChoice("Level", choices, (level?.Level ?? 5).ToString());
            levelChoice.Changed += value => ChooseLevel(int.Parse(value));
            learnedLine = Ui.Centered(Ui.Muted("", "caption-text"));
            levelControls.Append(levelChoice.Widget);
            levelControls.Append(learnedLine);
        }

        if (learnedLine is not null)
        {
            var hasCounts = level?.LearnedCount is not null && level.TotalCount is not null;
            learnedLine.SetText(hasCounts ? $"{level!.LearnedCount} of {level.TotalCount} learned" : "");
            learnedLine.SetVisible(hasCounts);
        }

        var list = CreateLevelList(library.Custom ?? [], level);
        Motion.SlideTo(levelSlides, list, slide ?? true, slide is not null && Theme.UsesAnimations);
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
            column.Append(CreateDeckGroup("My Decks", custom, showsLevel: false));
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
        var details = new List<string>();

        if (showsLevel && deck.LevelName.Length > 0)
        {
            details.Add(deck.LevelName);
        }

        details.Add(deck.Count == 1 ? "1 kanji" : $"{deck.Count} kanji");

        if (deck.Matches.Length > 0)
        {
            details.Add(deck.Matches);
        }
        else if (deck.Description.Length > 0)
        {
            details.Add(deck.Description);
        }

        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(deck.Name));
        row.SetSubtitle(Ui.Escape(string.Join(" · ", details)));
        row.SetSubtitleLines(2);
        row.SetActivatable(true);

        var preview = Ui.Japanese(string.Concat(deck.Preview.EnumerateRunes().Take(3).Select(rune => rune.ToString())), Theme, 20);
        preview.SetWrap(false);
        preview.SetSizeRequest(70, -1);
        preview.SetXalign(0);
        row.AddPrefix(preview);

        if (deck.IsInStudy)
        {
            var check = Gtk.Image.NewFromIconName("emblem-ok-symbolic");
            check.AddCssClass("tone-good");
            check.SetTooltipText("In your study list");
            row.AddSuffix(check);
        }

        if (deck.LearnedCount > 0 || deck.LearningCount > 0)
        {
            var count = Ui.Muted($"{deck.LearnedCount}/{deck.Count}", "caption-text", "numeric");
            count.SetWrap(false);
            count.SetTooltipText($"{deck.LearnedCount} of {deck.Count} learned");
            count.SetValign(Gtk.Align.Center);
            row.AddSuffix(count);
        }

        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.OnActivated += (_, _) => _ = OpenDeckAsync(deck.Id);

        // A long press, or a right click, shows the deck at a glance.
        var press = Gtk.GestureLongPress.New();
        press.SetDelayFactor(0.6);
        press.OnPressed += (_, _) =>
        {
            press.SetState(Gtk.EventSequenceState.Claimed);
            _ = PeekAsync(row, deck.Id);
        };
        row.AddController(press);

        var rightClick = Gtk.GestureClick.New();
        rightClick.SetButton(Gdk.Constants.BUTTON_SECONDARY);
        rightClick.OnPressed += (_, _) => _ = PeekAsync(row, deck.Id);
        row.AddController(rightClick);

        return row;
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
            await Navigator.ShowErrorAsync("The decks could not be loaded", error);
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
        var number = ++searchNumber;
        var found = await App.Engine.SendAsync<DeckLibrary>("decks", new { search = query });

        if (number != searchNumber)
        {
            return;
        }

        Ui.RemoveAllChildren(searchResults);
        var results = found.Results ?? [];

        if (results.Count == 0)
        {
            var status = Adw.StatusPage.New();
            status.SetIconName(Ui.Icons.Search);
            status.SetTitle("No Decks Found");
            status.SetDescription("Searched in deck names, topics and related words, and in what each kanji means.");
            searchResults.Append(status);
        }
        else
        {
            searchResults.Append(CreateDeckGroup("Decks", results, showsLevel: true));
        }

        contentStack.SetVisibleChildName("search");
    }

    // A deck at a glance

    private async Task PeekAsync(Gtk.Widget row, string id)
    {
        DeckDetail detail;

        try
        {
            detail = await App.Engine.SendAsync<DeckDetail>("deck", new { id });
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The deck could not be opened", error);

            return;
        }

        var popover = Gtk.Popover.New();
        var column = Ui.Column(12);
        column.SetMarginTop(12);
        column.SetMarginBottom(12);
        column.SetMarginStart(12);
        column.SetMarginEnd(12);
        column.SetSizeRequest(320, -1);

        var title = Ui.Centered(Ui.Text(detail.Name, "title-4"));
        column.Append(title);

        if (detail.Description.Length > 0)
        {
            column.Append(Ui.Centered(Ui.Muted(detail.Description)));
        }

        var tiles = Ui.WrappingRow(6, centersLines: true);
        tiles.SetMaxChildrenPerLine(8);

        foreach (var kanji in detail.Kanji.Take(24))
        {
            var tile = Ui.Japanese(kanji.Symbol, Theme, 22);
            tile.SetSizeRequest(40, 40);
            tile.AddCssClass("peek-tile");
            tile.AddCssClass(kanji.State);
            tiles.Append(tile);
        }

        column.Append(tiles);
        column.Append(Ui.Centered(Ui.Muted(PeekSummary(detail), "caption-text")));

        var open = Ui.PrimaryButton("Open", () =>
        {
            popover.Popdown();
            _ = OpenDeckAsync(id);
        });
        open.SetHalign(Gtk.Align.Center);
        column.Append(open);

        popover.SetChild(column);
        popover.SetParent(row);
        popover.OnClosed += (_, _) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            popover.Unparent();

            return false;
        });
        popover.Popup();
    }

    private static string PeekSummary(DeckDetail detail)
    {
        var parts = new List<string> { detail.Count == 1 ? "1 kanji" : $"{detail.Count} kanji", $"{detail.LearnedCount} learned" };

        if (detail.LearningCount > 0)
        {
            parts.Add($"{detail.LearningCount} learning");
        }

        if (detail.IsInStudy)
        {
            parts.Add("in My list");
        }

        return string.Join(" · ", parts);
    }

    // A deck's own page

    private async Task OpenDeckAsync(string id)
    {
        try
        {
            var detail = await App.Engine.SendAsync<DeckDetail>("deck", new { id });
            openDeck = new DeckPageView(App, Navigator, detail, deleted: () => navigation.Pop());
            navigation.Push(openDeck.Page);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The deck could not be opened", error);
        }
    }

    private async Task CreateDeckAsync()
    {
        var made = await DeckEditor.EditAsync(Navigator.Window, Theme, "New Deck", "", "", "", async (name, description, symbols) =>
            await App.Engine.SendAsync<DeckDetail>("deck.create", new { name, description, symbols }));

        if (made is not null)
        {
            await ReloadLibraryAsync();
            await OpenDeckAsync(made.Id);
        }
    }
}

/// <summary>
/// One deck: what it is, Start Exercise and Add to Study, and its kanji in centred rows, each with its
/// meaning and reading, outlined by how well it is known. A kanji opens the same character dialog as
/// everywhere else; on the learner's own decks a right click offers to take one out.
/// </summary>
public sealed class DeckPageView
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly Action deleted;
    private readonly Gtk.Box column = Ui.Column(18);
    private readonly Adw.WindowTitle title = Adw.WindowTitle.New("", "");
    private DeckDetail detail;

    public DeckPageView(AppState app, INavigator navigator, DeckDetail detail, Action deleted)
    {
        this.app = app;
        this.navigator = navigator;
        this.detail = detail;
        this.deleted = deleted;

        var header = navigator.CreateHeaderBar(detail.Name, title);
        var menuButton = Gtk.MenuButton.New();
        menuButton.SetIconName(Ui.Icons.Menu);
        menuButton.SetTooltipText("Edit or Delete This Deck");
        menuButton.SetPopover(CreateMenu());
        menuButton.SetVisible(detail.IsCustom);
        header.PackEnd(menuButton);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(column, 820));

        Page = Adw.NavigationPage.New(toolbar, detail.Name);
        Show();
    }

    public Adw.NavigationPage Page { get; }

    private Theme Theme => app.Theme;

    private Gtk.Popover CreateMenu()
    {
        var popover = Gtk.Popover.New();
        popover.AddCssClass("menu");
        var box = Ui.Column(0);

        Gtk.Button MenuItem(string label, Action action, bool isDestructive = false)
        {
            var button = Gtk.Button.NewWithLabel(label);
            button.AddCssClass("flat");
            button.GetChild()!.SetHalign(Gtk.Align.Start);

            if (isDestructive)
            {
                button.AddCssClass("error");
            }

            button.OnClicked += (_, _) =>
            {
                popover.Popdown();
                action();
            };

            return button;
        }

        box.Append(MenuItem("Edit Deck…", () => _ = EditAsync()));
        box.Append(MenuItem("Delete Deck…", () => _ = DeleteAsync(), isDestructive: true));
        popover.SetChild(box);

        return popover;
    }

    private void Show()
    {
        title.SetTitle(detail.Name);
        Page.SetTitle(detail.Name);
        Ui.RemoveAllChildren(column);

        var about = Ui.Column(4);

        if (detail.Description.Length > 0)
        {
            about.Append(Ui.Text(detail.Description, "body-large"));
        }

        var newCount = detail.Count - detail.LearnedCount - detail.LearningCount;
        var size = detail.Count == 1 ? "1 kanji" : $"{detail.Count} kanji";
        about.Append(Ui.Muted($"{size} · {detail.LearnedCount} learned · {detail.LearningCount} learning · {newCount} not started"));
        column.Append(about);

        var start = Ui.ToolButton(Ui.Icons.Play, "Start Exercise", () =>
            navigator.StartSession(detail.Kanji.Select(kanji => kanji.Symbol).ToList()));
        start.AddCssClass("suggested-action");
        start.SetSensitive(detail.Kanji.Count > 0);

        var study = Ui.ToolButton(detail.IsInStudy ? "list-remove-symbolic" : "list-add-symbolic",
            detail.IsInStudy ? "Remove from Study" : "Add to Study", () => _ = ToggleStudyAsync());
        study.AddCssClass("tonal");
        study.SetSensitive(detail.Kanji.Count > 0);

        var buttons = Ui.Row(12, start, study);
        column.Append(buttons);

        if (detail.StudyCount > 0 && !detail.IsInStudy)
        {
            column.Append(Ui.Muted($"{detail.StudyCount} of {detail.Count} already in My list", "caption-text"));
        }

        if (detail.Kanji.Count == 0)
        {
            column.Append(Ui.Muted("No kanji yet. Add kanji to this deck with Edit Deck."));

            return;
        }

        var tiles = Ui.WrappingRow(6, centersLines: true);
        tiles.SetRowSpacing(10);

        foreach (var kanji in detail.Kanji)
        {
            tiles.Append(CreateKanjiItem(kanji));
        }

        column.Append(tiles);

        var legend = Ui.Row(16, LegendItem("learned", "Learned"), LegendItem("learning", "Learning"));
        legend.SetHalign(Gtk.Align.Center);
        column.Append(legend);
    }

    private static Gtk.Box LegendItem(string state, string label)
    {
        var swatch = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        swatch.AddCssClass("legend-swatch");
        swatch.AddCssClass(state);
        swatch.SetValign(Gtk.Align.Center);

        return Ui.Row(6, swatch, Ui.Muted(label, "caption-text"));
    }

    /// <summary>One kanji, without a box: the character, its meaning and its kun reading (or on reading).</summary>
    private Gtk.Button CreateKanjiItem(DeckKanji kanji)
    {
        var reading = kanji.KunReading.Length > 0 ? kanji.KunReading : kanji.OnReading;
        var meaning = Ui.Centered(Ui.Text(kanji.Meaning, "caption-text"));
        meaning.SetWrap(false);
        meaning.SetEllipsize(Pango.EllipsizeMode.End);
        meaning.SetMaxWidthChars(9);

        var readingLabel = Ui.Japanese(reading, Theme, 11, "muted");
        readingLabel.SetWrap(false);
        readingLabel.SetEllipsize(Pango.EllipsizeMode.End);

        var content = Ui.Column(2, Ui.Japanese(kanji.Symbol, Theme, 36), meaning, readingLabel);
        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("flat");
        button.AddCssClass("kanji-item");
        button.AddCssClass(kanji.State);
        button.SetSizeRequest(88, -1);
        var stateName = kanji.State switch { "learned" => "learned", "learning" => "learning", _ => "not started" };
        button.SetTooltipText($"{kanji.Symbol}, {kanji.Meaning}, {reading}, {stateName}");
        button.OnClicked += (_, _) => _ = OpenCharacterAsync(kanji.Symbol);

        if (detail.IsCustom)
        {
            var rightClick = Gtk.GestureClick.New();
            rightClick.SetButton(Gdk.Constants.BUTTON_SECONDARY);
            rightClick.OnPressed += (_, _) => ShowKanjiMenu(button, kanji);
            button.AddController(rightClick);
        }

        return button;
    }

    private void ShowKanjiMenu(Gtk.Widget anchor, DeckKanji kanji)
    {
        var popover = Gtk.Popover.New();
        popover.AddCssClass("menu");
        var remove = Gtk.Button.NewWithLabel("Remove from Deck");
        remove.AddCssClass("flat");
        remove.AddCssClass("error");
        remove.OnClicked += (_, _) =>
        {
            popover.Popdown();
            var symbols = string.Concat(detail.Kanji.Where(other => other.Symbol != kanji.Symbol).Select(other => other.Symbol));
            _ = SaveAsync(new { id = detail.Id, symbols }, $"{kanji.Symbol} could not be removed");
        };
        popover.SetChild(remove);
        popover.SetParent(anchor);
        popover.OnClosed += (_, _) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            popover.Unparent();

            return false;
        });
        popover.Popup();
    }

    private async Task OpenCharacterAsync(string symbol)
    {
        await navigator.OpenCharacterAsync(symbol);
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck", new { id = detail.Id });
            Show();
        }
        catch (Exception error) when (error is Akarui.Shared.EngineException)
        {
            // The deck is gone (deleted elsewhere); the library shows what is left.
        }
    }

    private async Task ToggleStudyAsync()
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.study", new { id = detail.Id, add = !detail.IsInStudy });
            Show();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("Your study list could not be changed", error);
        }
    }

    private async Task<DeckDetail?> SaveAsync(object changes, string failure)
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.save", changes);
            Show();

            return detail;
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync(failure, error);

            return null;
        }
    }

    private async Task EditAsync()
    {
        var symbols = string.Concat(detail.Kanji.Select(kanji => kanji.Symbol));
        await DeckEditor.EditAsync(navigator.Window, Theme, "Edit Deck", detail.Name, detail.Description, symbols, async (name, description, chosen) =>
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.save", new { id = detail.Id, name, description, symbols = chosen });
            Show();

            return detail;
        });
    }

    private async Task DeleteAsync()
    {
        var isConfirmed = await navigator.ConfirmAsync($"Delete “{detail.Name}”?", "The kanji and your progress with them stay.", "Delete", isDestructive: true);

        if (!isConfirmed)
        {
            return;
        }

        try
        {
            await app.Engine.SendAsync("deck.delete", new { id = detail.Id });
            deleted();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("The deck could not be deleted", error);
        }
    }
}

/// <summary>
/// The name, description and kanji of a deck of the learner's own, in a dialog. Kanji are typed or
/// pasted; the engine keeps each known kanji once and drops anything else.
/// </summary>
public static class DeckEditor
{
    public static Task<DeckDetail?> EditAsync(
        Gtk.Window parent,
        Theme theme,
        string heading,
        string name,
        string description,
        string symbols,
        Func<string, string, string, Task<DeckDetail>> save)
    {
        var finished = new TaskCompletionSource<DeckDetail?>();
        var dialog = Adw.Dialog.New();
        dialog.SetTitle(heading);
        dialog.SetContentWidth(520);

        var nameRow = Adw.EntryRow.New();
        nameRow.SetTitle("Name");
        nameRow.SetText(name);

        var descriptionRow = Adw.EntryRow.New();
        descriptionRow.SetTitle("Description (optional)");
        descriptionRow.SetText(description);

        var fields = Gtk.ListBox.New();
        fields.AddCssClass("boxed-list");
        fields.SetSelectionMode(Gtk.SelectionMode.None);
        fields.Append(nameRow);
        fields.Append(descriptionRow);

        var kanjiText = Gtk.TextView.New();
        kanjiText.GetBuffer().SetText(symbols, -1);
        kanjiText.SetWrapMode(Gtk.WrapMode.Char);
        kanjiText.AddCssClass("japanese");
        kanjiText.AddCssClass("kanji-entry");
        kanjiText.SetTopMargin(10);
        kanjiText.SetBottomMargin(10);
        kanjiText.SetLeftMargin(12);
        kanjiText.SetRightMargin(12);
        kanjiText.SetSizeRequest(-1, 110);

        var kanjiFrame = Gtk.Frame.New(null);
        kanjiFrame.AddCssClass("card");
        kanjiFrame.SetChild(kanjiText);

        var kanjiTitle = Ui.Text("Kanji", "heading");
        var note = Ui.Muted("Type or paste kanji. Only kanji are kept, each once. Progress with them is shared with every other deck.", "caption-text");

        var column = Ui.Column(12, fields, kanjiTitle, kanjiFrame, note);
        column.SetMarginTop(12);
        column.SetMarginBottom(24);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var cancel = Gtk.Button.NewWithLabel("Cancel");
        cancel.OnClicked += (_, _) => dialog.Close();

        var saveButton = Gtk.Button.NewWithLabel("Save");
        saveButton.AddCssClass("suggested-action");
        saveButton.SetSensitive(name.Trim().Length > 0);
        nameRow.OnChanged += (_, _) => saveButton.SetSensitive(nameRow.GetText().Trim().Length > 0);

        var error = Ui.Text("", "error");
        error.SetVisible(false);
        column.Append(error);

        saveButton.OnClicked += async (_, _) =>
        {
            saveButton.SetSensitive(false);
            var buffer = kanjiText.GetBuffer();
            buffer.GetBounds(out var start, out var end);
            var typed = buffer.GetText(start, end, false);

            try
            {
                var saved = await save(nameRow.GetText().Trim(), descriptionRow.GetText().Trim(), typed);
                finished.TrySetResult(saved);
                dialog.Close();
            }
            catch (Exception failure)
            {
                error.SetText(failure.Message);
                error.SetVisible(true);
                saveButton.SetSensitive(true);
            }
        };

        var header = Adw.HeaderBar.New();
        header.SetShowStartTitleButtons(false);
        header.SetShowEndTitleButtons(false);
        header.PackStart(cancel);
        header.PackEnd(saveButton);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(column);
        dialog.SetChild(toolbar);
        dialog.SetDefaultWidget(saveButton);
        dialog.OnClosed += (_, _) => finished.TrySetResult(null);
        dialog.Present(parent);

        return finished.Task;
    }
}
