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
/// word or kanji. A text opens in the reader, and Back returns here as it was.
/// </summary>
public sealed class ReadingView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const int PageSize = 60;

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
    private readonly Dictionary<int, double> knownShares = [];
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
            var row = Adw.ActionRow.New();
            row.SetTitle(Ui.Escape(entry.Title));
            row.SetActivatable(true);
            row.AddCssClass("japanese-title");
            // On one line: the title gives way first.
            var when = Ui.Muted(RelativeTime(entry.LastOpenedAt), "caption-text");
            when.SetWrap(false);
            when.SetValign(Gtk.Align.Center);
            row.AddSuffix(when);
            row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
            row.OnActivated += (_, _) => OpenText(entry.Uid);
            group.Add(row);
        }

        continueHost.Append(group);
        continueHost.SetMarginBottom(10);
        continueHost.SetVisible(true);
    }

    public static string RelativeTime(DateTimeOffset time)
    {
        var elapsed = DateTimeOffset.Now - time;

        return elapsed.TotalMinutes switch
        {
            < 1 => "just now",
            < 60 => $"{(int)elapsed.TotalMinutes} min ago",
            < 60 * 24 => elapsed.TotalHours < 2 ? "1 hour ago" : $"{(int)elapsed.TotalHours} hours ago",
            < 60 * 48 => "yesterday",
            < 60 * 24 * 7 => $"{(int)elapsed.TotalDays} days ago",
            _ => time.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture),
        };
    }

    // The list

    /// <summary>Searches when typing pauses, not on every key.</summary>
    private void SearchSoon(string query)
    {
        searchDelay?.Cancel();
        var delay = new CancellationTokenSource();
        searchDelay = delay;
        _ = Task.Delay(300, delay.Token).ContinueWith(task =>
        {
            if (task.IsCanceled || Reading.Library is null)
            {
                return;
            }

            filter = filter with { Search = query };
            var isSearching = query.Length > 0;
            quickPanelHost.SetVisible(!isSearching);
            continueHost.SetVisible(!isSearching && continueHost.GetFirstChild() is not null);
            libraryTitle.SetText(isSearching ? "Search Results" : "Library");
            _ = ReloadListAsync();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private async Task ReloadListAsync()
    {
        var library = Reading.Library;

        if (library is null)
        {
            return;
        }

        var number = ++listNumber;
        isLoading = true;
        moreSpinner.SetVisible(true);
        moreSpinner.Start();

        ReadingLibrary.Page page;

        try
        {
            page = await library.PageAsync(filter, 0, PageSize);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The reading library could not be loaded", error);

            return;
        }
        finally
        {
            if (number == listNumber)
            {
                isLoading = false;
                moreSpinner.Stop();
                moreSpinner.SetVisible(false);
            }
        }

        if (number != listNumber)
        {
            return;
        }

        texts.Clear();
        knownShares.Clear();
        knownLabels.Clear();
        textList.RemoveAll();
        total = page.Total;
        totalText.SetText(total == 1 ? "1 text" : $"{total.ToString("N0", CultureInfo.InvariantCulture)} texts");
        AddRows(page.Texts);

        emptyText.SetText(filter.Search.Length > 0
            ? "No texts found. Searched in titles and authors, and in the words and kanji of every text."
            : "No texts here. Try another level or category.");
        emptyText.SetVisible(texts.Count == 0);
        textList.SetVisible(texts.Count > 0);
        await MeasureAsync(page.Texts);
    }

    private void AddRows(IReadOnlyList<ReadingTextSummary> added)
    {
        foreach (var text in added)
        {
            texts.Add(text);
            textList.Append(CreateTextRow(text));
        }
    }

    /// <summary>More texts as the list nears its end.</summary>
    private void LoadMoreIfNearEnd()
    {
        var adjustment = scroller?.GetVadjustment();

        if (adjustment is null || isLoading || texts.Count >= total || Reading.Library is null)
        {
            return;
        }

        var isNearEnd = adjustment.GetValue() + adjustment.GetPageSize() > adjustment.GetUpper() - 900;

        if (isNearEnd)
        {
            _ = LoadMoreAsync();
        }
    }

    private async Task LoadMoreAsync()
    {
        var number = listNumber;
        isLoading = true;
        moreSpinner.SetVisible(true);
        moreSpinner.Start();

        try
        {
            var page = await Reading.Library!.PageAsync(filter, texts.Count, PageSize);

            if (number != listNumber)
            {
                return;
            }

            var shown = texts.Select(text => text.Id).ToHashSet();
            var added = page.Texts.Where(text => !shown.Contains(text.Id)).ToList();
            AddRows(added);
            await MeasureAsync(added);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("More texts could not be loaded", error);
        }
        finally
        {
            if (number == listNumber)
            {
                isLoading = false;
                moreSpinner.Stop();
                moreSpinner.SetVisible(false);
            }
        }
    }

    /// <summary>How much of each text's kanji the learner knows, shown on its row.</summary>
    private async Task MeasureAsync(IReadOnlyList<ReadingTextSummary> shown)
    {
        if (shown.Count == 0 || Reading.Library is null)
        {
            return;
        }

        var profiles = await Reading.Library.ProfilesAsync(shown.Select(text => text.Id).ToList(), withVocabulary: false);

        foreach (var text in shown)
        {
            if (profiles.TryGetValue(text.Id, out var profile) && knownLabels.TryGetValue(text.Id, out var label))
            {
                var share = QuickReading.KanjiShare(profile, Reading.Profile).Share;
                knownShares[text.Id] = share;
                label.SetText(text.UniqueKanji == 0 ? "Kana only" : $"{Math.Round(share * 100, MidpointRounding.AwayFromZero)}% known");
                label.SetVisible(true);
            }
        }
    }

    private readonly Dictionary<string, Gtk.Image> finishedMarks = [];

    private void RefreshFinishedMarks()
    {
        foreach (var (uid, mark) in finishedMarks)
        {
            mark.SetVisible(Reading.Entry(uid)?.FinishedAt is not null);
        }
    }

    /// <summary>One text in the library: title, author, level, reading time, category, and how much of it the learner can read.</summary>
    private Gtk.ListBoxRow CreateTextRow(ReadingTextSummary text)
    {
        var details = new List<string> { text.Author };

        if (Reading.CategoryName(text.PrimaryCategory) is string category)
        {
            details.Add(category);
        }

        details.Add($"{text.ReadingMinutes} min");
        details.Add($"{text.Characters.ToString("N0", CultureInfo.InvariantCulture)} characters");

        var title = Ui.Japanese(text.Title, Theme, 18);
        title.SetWrap(false);
        title.SetEllipsize(Pango.EllipsizeMode.End);
        title.SetXalign(0);
        var titleRow = Ui.Row(8, title);

        if (text.TitleEnglish is string english)
        {
            var englishLabel = Ui.Muted(english);
            englishLabel.SetWrap(false);
            englishLabel.SetEllipsize(Pango.EllipsizeMode.End);
            englishLabel.SetValign(Gtk.Align.Baseline);
            titleRow.Append(englishLabel);
        }

        var detailLabel = Ui.Muted(string.Join(" · ", details), "caption-text");
        detailLabel.SetWrap(false);
        detailLabel.SetEllipsize(Pango.EllipsizeMode.End);

        var excerpt = Ui.Japanese(text.Excerpt, Theme, 13, "muted");
        excerpt.SetWrap(false);
        excerpt.SetEllipsize(Pango.EllipsizeMode.End);
        excerpt.SetXalign(0);

        var main = Ui.Column(3, titleRow, detailLabel, excerpt);
        main.SetHexpand(true);

        var badge = LevelBadge(text.Level);
        var known = Ui.Muted("", "caption-text");
        known.SetVisible(false);
        known.SetHalign(Gtk.Align.End);
        knownLabels[text.Id] = known;

        var finished = Gtk.Image.NewFromIconName("emblem-ok-symbolic");
        finished.AddCssClass("tone-good");
        finished.SetTooltipText("You finished this text");
        finished.SetHalign(Gtk.Align.End);
        finished.SetVisible(Reading.Entry(text.Uid)?.FinishedAt is not null);
        finishedMarks[text.Uid] = finished;

        var side = Ui.Column(4, badge, known, finished);
        side.SetValign(Gtk.Align.Start);

        var content = Ui.Row(12, main, side);
        content.AddCssClass("reading-row");

        var row = Gtk.ListBoxRow.New();
        row.SetChild(content);
        row.SetActivatable(true);

        return row;
    }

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
