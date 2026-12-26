using Akarui.Shared;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Lessons for the chosen script: rows grouped by kana type, or JLPT levels and the learner's own decks.
/// A deck opens on a page of its own, with Start Exercise, Add to Study and its kanji; a long press
/// or a right click shows a deck at a glance.
/// </summary>
public sealed class DecksView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Adw.NavigationView navigation = Adw.NavigationView.New();
    private readonly Gtk.Stack scriptHost = Gtk.Stack.New();
    private readonly Gtk.Stack levelSlot = Gtk.Stack.New();
    private bool AnimateChanges => Theme.UsesAnimations && Gtk.Settings.GetDefault()?.GtkEnableAnimations != false;
    private PageHeader pageHeader = null!;
    private Gtk.Stack levelSlides = null!;
    private Gtk.Stack contentStack = null!;
    private Gtk.Box searchResults = null!;
    private readonly SelectorPair selectors = new();
    private readonly Gtk.Label learnedLine = Ui.Centered(Ui.Muted("", "caption-text"));
    private readonly LessonBrowser browser = new(app.Engine);
    private SegmentedChoice scriptChoice = null!;
    private SegmentedChoice? levelChoice;
    private int chosenLevel;
    private DeckPage? openDeck;

    public override string Title => "Lessons";

    public override async Task LoadAsync()
    {
        if (!await browser.LoadAsync(App.LibraryScript))
        {
            return;
        }

        navigation.Add(CreateLibraryPage());
        navigation.OnPopped += (_, _) =>
        {
            openDeck = null;
            _ = ReloadLibraryAsync();
        };
        ShowScript();
        SetContentWithoutHeader(navigation);
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;

        if (isControl && key == Gdk.Constants.KEY_f && openDeck is null)
        {
            pageHeader.Open();

            return true;
        }

        return false;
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

    private Adw.NavigationPage CreateLibraryPage()
    {
        var header = Navigator.CreateHeaderBar("Lessons");

        var addButton = Ui.IconButton(Ui.Icons.Add, "New Lesson", () => _ = CreateDeckAsync());
        pageHeader = new PageHeader(header, "Search Lessons", DeckWording.SearchPlaceholder(browser.Library.IsKana),
            Theme.UsesAnimations, addButton);
        pageHeader.Entry.OnSearchChanged += async (_, _) => await SearchAsync(afterTyping: true);

        scriptHost.SetVexpand(true);
        scriptHost.SetHhomogeneous(false);
        scriptHost.SetVhomogeneous(false);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(pageHeader.Widget);
        scriptChoice = new SegmentedChoice("Script", BrowseState.ScriptChoices, App.LibraryScript);
        scriptChoice.Changed += async script => await ChangeScriptAsync(script);
        // Interpolate the actual picker width. The short kana picker never reserves the JLPT width.
        levelSlot.SetHhomogeneous(false);
        levelSlot.SetVhomogeneous(false);
        levelSlot.SetHalign(Gtk.Align.Center);
        selectors.Row.Append(scriptChoice.Widget);
        selectors.Row.Append(levelSlot);
        selectors.Widget.SetMarginTop(12);
        toolbar.SetContent(Ui.Column(0, Ui.Column(6, selectors.Widget, learnedLine), scriptHost));

        var page = Adw.NavigationPage.New(toolbar, "Lessons");
        page.SetTag("library");

        return page;
    }

    /// <summary>Keep the header and script picker alive; only replace the current group picker and list.</summary>
    private void ShowScript()
    {
        chosenLevel = browser.Library.InitialLevel(App.Preferences.DecksLevel);
        levelChoice = null;
        levelSlot.SetInterpolateSize(AnimateChanges);
        levelSlot.SetVisible(browser.Library.Levels?.Count > 0);

        levelSlides = Gtk.Stack.New();
        levelSlides.SetVexpand(true);
        levelSlides.SetHhomogeneous(false);
        levelSlides.SetVhomogeneous(false);
        levelSlides.SetInterpolateSize(AnimateChanges);

        searchResults = Ui.Column(0);
        contentStack = Gtk.Stack.New();
        contentStack.AddNamed(Ui.Page(levelSlides, 820), "library");
        contentStack.AddNamed(Ui.Page(searchResults, 820), "search");
        contentStack.SetTransitionType(AnimateChanges ? Gtk.StackTransitionType.Crossfade : Gtk.StackTransitionType.None);
        contentStack.SetTransitionDuration(150);
        ShowLibrary(slide: null);

        pageHeader.Reset(DeckWording.SearchPlaceholder(browser.Library.IsKana));
        Motion.CrossfadeTo(scriptHost, contentStack, AnimateChanges);
    }

    private void ShowLibrary(bool? slide)
    {
        var levels = browser.Library.Levels ?? [];
        var level = levels.FirstOrDefault(entry => entry.Level == chosenLevel) ?? levels.FirstOrDefault();

        if (levelChoice is null && levels.Count > 0)
        {
            AddLevelControls(levels, level);
        }

        ShowLearnedCount(level);

        var list = CreateLevelList(browser.Library.Custom ?? [], level);
        var movesForward = slide ?? true;
        var animates = slide is not null && AnimateChanges;
        Motion.SlideTo(levelSlides, list, movesForward, animates);
    }

    /// <summary>The kanji level or kana group picker and the line under it.</summary>
    private void AddLevelControls(IReadOnlyList<DeckLevel> levels, DeckLevel? shownLevel)
    {
        var choices = levels.Select(entry => new Choice(AkaruiJson.ToElement(entry.Level), entry.Name.Replace("JLPT ", ""))).ToList();
        var label = browser.Library.IsKana ? "Group" : "Level";
        levelChoice = new SegmentedChoice(label, choices, (shownLevel?.Level ?? 5).ToString());
        levelChoice.Changed += value => ChooseLevel(int.Parse(value));
        if (choices.Count > 3)
        {
            levelChoice.Widget.AddCssClass("compact");
        }

        Motion.CrossfadeTo(levelSlot, levelChoice.Widget, AnimateChanges);
        selectors.Fit();
    }

    /// <summary>"120 of 300 learned" under the picker, hidden when the engine sent no counts.</summary>
    private void ShowLearnedCount(DeckLevel? level)
    {
        var hasCounts = level?.LearnedCount is not null && level.TotalCount is not null;
        learnedLine.SetText(hasCounts ? $"{level!.LearnedCount} of {level.TotalCount} learned" : "");
        learnedLine.SetVisible(hasCounts);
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
            var group = Ui.Column(10, CreateDeckGroup(level.Name, level.Decks, showsLevel: false));

            if (level.Description.Length > 0)
            {
                var description = Ui.Muted(level.Description, "caption-text");
                description.SetMarginStart(4);
                group.Append(description);
            }

            column.Append(group);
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

    /// <summary>A lesson in the library: a preview, its name, its size and how much of it is learned.</summary>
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

        row.AddSuffix(LearnedOfTotal(deck));

        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.OnActivated += (_, _) => _ = OpenDeckAsync(deck.Id);

        // Held down, it shows the deck at a glance until it is let go.
        Navigator.Peek.AttachDeck(row, deck.Id, App.Engine, Theme);

        return row;
    }

    /// <summary>A few characters at the start of the row.</summary>
    private Gtk.Label FirstKanjiPreview(DeckSummary deck)
    {
        var preview = Ui.Japanese(deck.RowPreview, Theme, 20);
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
    private static Gtk.Box LearnedOfTotal(DeckSummary deck)
    {
        var count = Ui.Muted($"{deck.LearnedCount}/{deck.Count}", "caption-text", "numeric");
        count.SetWrap(false);
        count.SetTooltipText($"{deck.LearnedCount} of {deck.Count} learned");
        count.SetValign(Gtk.Align.Center);

        var progress = Gtk.ProgressBar.New();
        progress.AddCssClass("progress-track");
        progress.AddCssClass("lesson-progress");
        progress.SetFraction(deck.LearnedCount / (double)Math.Max(1, deck.Count));
        var result = Ui.Column(4, count, progress);
        result.SetSizeRequest(62, -1);
        result.SetValign(Gtk.Align.Center);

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

    private string SearchText => pageHeader.Entry.GetText().Trim();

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
            contentStack.SetVisibleChildName("library");

            return;
        }

        if (found is null)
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
            status.SetDescription(DeckWording.EmptySearch(found.IsKana));
            searchResults.Append(status);
        }
        else
        {
            searchResults.Append(CreateDeckGroup("Lessons", results, showsLevel: true));
        }

        SetSearching(true);
        contentStack.SetVisibleChildName("search");
    }

    private void SetSearching(bool searching)
    {
        if (levelChoice is not null)
        {
            levelSlot.SetVisible(!searching);
            selectors.Fit();
        }

        learnedLine.SetVisible(!searching && learnedLine.GetText().Length > 0);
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
        openDeck = new DeckPage(App, Navigator, detail, deleted: () => navigation.Pop());
        navigation.Push(openDeck.Page);
    }

    private async Task CreateDeckAsync()
    {
        if (browser.IsLoading || browser.Library.Editor is not { } editor)
        {
            return;
        }

        var revision = browser.Revision;
        var script = browser.Library.Script;
        var made = await DeckEditor.EditAsync(Navigator.Window, Theme, "New Lesson", editor, "", "", "", (name, description, symbols) =>
            App.Engine.SendAsync<DeckDetail>("deck.create", new { script, name, description, symbols }));

        if (made is not null && revision == browser.Revision)
        {
            // Creation already returns the complete lesson. Refresh the list once, when we go back.
            ShowDeck(made);
        }
    }
}
