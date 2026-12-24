using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views.Reading;
using Akarui.Shared;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views;

/// <summary>
/// Reading, as on the Mac. Quick Reading at the top: Find a Text chooses the best text of the library
/// for the learner now, with topic, difficulty, length and script as optional settings. Below it, what
/// was read lately, and the whole library with its filters; the search finds texts by title, author,
/// word or kanji. A text opens in the reader, and Back returns here as it was. The list of texts, with
/// its search and paging, is in ReadingView.TextList.cs.
/// </summary>
public sealed partial class ReadingView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Adw.NavigationView navigation = Adw.NavigationView.New();
    private readonly Gtk.SearchBar searchBar = Gtk.SearchBar.New();
    private readonly Gtk.SearchEntry searchEntry = Gtk.SearchEntry.New();
    private readonly Gtk.Box quickPanelHost = Ui.Column(0);
    private readonly Gtk.Box continueHost = Ui.Column(0);
    private readonly Gtk.Label libraryTitle = Ui.Text("Library", "title-text");
    private readonly Gtk.Label totalText = Ui.Muted("");
    private readonly Gtk.ListBox textList = Gtk.ListBox.New();
    private readonly Gtk.Label emptyText = Ui.Centered(Ui.Muted(""));
    private readonly Gtk.Spinner moreSpinner = Gtk.Spinner.New();
    private readonly Dictionary<int, Gtk.Label> knownLabels = [];
    private readonly List<ReadingTextSummary> texts = [];
    private Gtk.ScrolledWindow? scroller;
    private ReadingFilter filter = new();
    private int total;
    private bool isLoading;
    private int listNumber;
    private CancellationTokenSource? searchDelay;
    private ReaderPage? reader;

    private ReadingState Reading => App.Reading;
    private ReadingPreferences Choices => App.Preferences.Reading;

    public override string Title => "Reading";

    public override async Task LoadAsync()
    {
        navigation.Add(CreateLibraryPage(CreatePreparingMessage()));
        navigation.OnPopped += (_, _) =>
        {
            reader = null;
            ShowContinueReading();
            RefreshFinishedMarks();
        };
        SetContentWithoutHeader(navigation);

        await Reading.OpenAsync();
        await Reading.ReloadProfileAsync(App.Engine);

        if (Reading.Library is null)
        {
            ShowProblem();

            return;
        }

        filter = new ReadingFilter(
            Level: ReadingLevels.FromRaw(Choices.Level),
            Category: Choices.Category.Length > 0 ? Choices.Category : null,
            Script: ReadingScripts.FromRaw(Choices.Script));

        ShowLibrary();
        await ReloadListAsync();

        if (Reading.PendingText is string pending)
        {
            Reading.PendingText = null;
            OpenText(pending);
        }
    }

    public override void Leave()
    {
        reader?.Leave();
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        if (reader is not null)
        {
            return reader.HandleKey(key, modifiers);
        }

        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;

        if (isControl && key == Gdk.Constants.KEY_f && Reading.Library is not null)
        {
            searchBar.SetSearchMode(true);
            searchEntry.GrabFocus();

            return true;
        }

        return false;
    }

    private static Gtk.Widget CreatePreparingMessage()
    {
        var spinner = Gtk.Spinner.New();
        spinner.SetSizeRequest(32, 32);
        spinner.Start();
        var column = Ui.Column(12, spinner, Ui.Centered(Ui.Muted("Preparing the reading library…")));
        column.SetValign(Gtk.Align.Center);
        column.SetVexpand(true);

        return column;
    }

    private Gtk.Box? pageContent;

    private Adw.NavigationPage CreateLibraryPage(Gtk.Widget content)
    {
        var header = Navigator.CreateHeaderBar("Reading");

        var searchButton = Gtk.ToggleButton.New();
        searchButton.SetIconName(Ui.Icons.Search);
        searchButton.SetTooltipText("Search Texts (Ctrl+F)");
        searchButton.BindProperty("active", searchBar, "search-mode-enabled", GObject.BindingFlags.Bidirectional | GObject.BindingFlags.SyncCreate);
        header.PackEnd(searchButton);

        searchEntry.SetPlaceholderText("Titles, authors, words, kanji");
        searchEntry.SetHexpand(true);
        var searchClamp = Adw.Clamp.New();
        searchClamp.SetMaximumSize(560);
        searchClamp.SetChild(searchEntry);
        searchBar.SetChild(searchClamp);
        searchBar.ConnectEntry(searchEntry);
        searchEntry.OnSearchChanged += (_, _) => SearchSoon(searchEntry.GetText().Trim());

        pageContent = Ui.Column(0, content);
        pageContent.SetVexpand(true);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.AddTopBar(searchBar);
        toolbar.SetContent(pageContent);

        return Adw.NavigationPage.New(toolbar, "Reading");
    }

    private void ReplacePageContent(Gtk.Widget content)
    {
        Ui.RemoveAllChildren(pageContent!);
        content.SetVexpand(true);
        pageContent!.Append(content);
    }

    private void ShowProblem()
    {
        var status = Adw.StatusPage.New();
        status.SetIconName(Ui.Icons.Reading);
        status.SetTitle("The Reading Library Is Missing");
        status.SetDescription(Reading.Problem ?? "");
        ReplacePageContent(status);
    }

    // The page

    private void ShowLibrary()
    {
        textList.AddCssClass("boxed-list");
        textList.SetSelectionMode(Gtk.SelectionMode.None);
        textList.OnRowActivated += (_, args) =>
        {
            var index = args.Row.GetIndex();

            if (index >= 0 && index < texts.Count)
            {
                OpenText(texts[index].Uid);
            }
        };

        moreSpinner.SetHalign(Gtk.Align.Center);
        moreSpinner.SetMarginTop(12);
        moreSpinner.SetSizeRequest(24, 24);
        emptyText.SetMarginTop(32);
        emptyText.SetMarginBottom(32);
        emptyText.SetVisible(false);

        quickPanelHost.Append(new QuickReadingPanel(App, Reading, OpenText).Widget);
        ShowContinueReading();

        var titleRow = Ui.Row(12, libraryTitle, totalText);
        libraryTitle.SetHexpand(true);
        totalText.SetValign(Gtk.Align.End);

        var column = Ui.Column(14, quickPanelHost, continueHost, titleRow, CreateLevelChips(), CreateFilterMenus(),
            Ui.Muted("Levels are AKARUI's estimates from the kanji, words, grammar and sentence length of each text, not official JLPT classifications.", "caption-text"),
            textList, emptyText, moreSpinner);
        quickPanelHost.SetMarginBottom(10);

        scroller = Ui.Page(column, 820);
        scroller.GetVadjustment()!.OnValueChanged += (_, _) => LoadMoreIfNearEnd();
        ReplacePageContent(scroller);
    }

    private Gtk.Widget CreateLevelChips()
    {
        var chips = Ui.WrappingRow(8);
        Gtk.ToggleButton? first = null;
        (int Raw, string Label)[] levels = [(-1, "All"), .. ReadingLevels.All.Select(level => (level.Raw(), level.Label()))];

        foreach (var (raw, label) in levels)
        {
            var chip = Gtk.ToggleButton.NewWithLabel(label);
            chip.AddCssClass("chip");
            chip.SetGroup(first);
            first ??= chip;
            chip.SetActive(raw == (filter.Level?.Raw() ?? -1));
            chip.OnToggled += (_, _) =>
            {
                if (!chip.GetActive())
                {
                    return;
                }

                filter = filter with { Level = ReadingLevels.FromRaw(raw) };
                App.SavePreferences(App.Preferences with { Reading = Choices with { Level = raw } });
                _ = ReloadListAsync();
            };
            chips.Append(chip);
        }

        return chips;
    }

    private Gtk.Widget CreateFilterMenus()
    {
        var categories = Reading.Categories;
        var categoryLabels = new[] { "All Categories" }.Concat(categories.Select(category => $"{category.Name} ({category.TextCount})")).ToArray();
        var categoryMenu = Gtk.DropDown.NewFromStrings(categoryLabels);
        var chosenCategory = categories.ToList().FindIndex(category => category.Id == filter.Category);
        categoryMenu.SetSelected((uint)(chosenCategory + 1));
        categoryMenu.SetTooltipText("Category");
        categoryMenu.OnNotify += (sender, args) =>
        {
            if (args.Pspec.GetName() != "selected")
            {
                return;
            }

            var index = (int)categoryMenu.GetSelected() - 1;
            var id = index >= 0 && index < categories.Count ? categories[index].Id : null;
            filter = filter with { Category = id };
            App.SavePreferences(App.Preferences with { Reading = Choices with { Category = id ?? "" } });
            _ = ReloadListAsync();
        };

        var scripts = Enum.GetValues<ReadingScript>();
        var scriptMenu = Gtk.DropDown.NewFromStrings(scripts.Select(script => script.Label()).ToArray());
        scriptMenu.SetSelected((uint)Array.IndexOf(scripts, filter.Script));
        scriptMenu.SetTooltipText("Script");
        scriptMenu.OnNotify += (sender, args) =>
        {
            if (args.Pspec.GetName() != "selected")
            {
                return;
            }

            var script = scripts[(int)scriptMenu.GetSelected()];
            filter = filter with { Script = script };
            App.SavePreferences(App.Preferences with { Reading = Choices with { Script = script.Raw() } });
            _ = ReloadListAsync();
        };

        return Ui.Row(8, categoryMenu, scriptMenu);
    }

    /// <summary>The texts opened lately and not yet finished, to go back to.</summary>
    private void ShowContinueReading()
    {
        Ui.RemoveAllChildren(continueHost);
        var unfinished = Reading.Recent.Where(entry => entry.FinishedAt is null).Take(4).ToList();

        if (unfinished.Count == 0 || Reading.Library is null)
        {
            continueHost.SetVisible(false);

            return;
        }

        var group = Adw.PreferencesGroup.New();
        group.SetTitle("Continue Reading");

        foreach (var entry in unfinished)
        {
            group.Add(ContinueReadingRow(entry));
        }

        continueHost.Append(group);
        continueHost.SetMarginBottom(10);
        continueHost.SetVisible(true);
    }

    /// <summary>A text to go back to: its title, and when it was last opened.</summary>
    private Adw.ActionRow ContinueReadingRow(ReadingHistory.Entry entry)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(entry.Title));
        row.SetActivatable(true);
        row.AddCssClass("japanese-title");
        // On one line: the title gives way first.
        var when = Ui.Muted(TimeAgo.Describe(entry.LastOpenedAt, DateTimeOffset.Now, CultureInfo.InvariantCulture), "caption-text");
        when.SetWrap(false);
        when.SetValign(Gtk.Align.Center);
        row.AddSuffix(when);
        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.OnActivated += (_, _) => OpenText(entry.Uid);

        return row;
    }

    /// <summary>The level of a text ("N5", "Beginner"…) in a small rounded label.</summary>
    public static Gtk.Label LevelBadge(ReadingLevel level)
    {
        var badge = Gtk.Label.New(level.Label());
        badge.AddCssClass("level-badge");
        badge.SetHalign(Gtk.Align.End);
        badge.SetValign(Gtk.Align.Center);

        return badge;
    }

    // Opening a text

    private void OpenText(string uid)
    {
        if (reader is not null)
        {
            return;
        }

        reader = new ReaderPage(App, Navigator, uid);
        navigation.Push(reader.Page);
        _ = reader.LoadAsync();
    }
}
