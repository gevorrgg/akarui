using Akarui.Shared;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// A personal path alongside the three script libraries and thematic vocabulary.
/// A click opens the lesson. Holding a row shows the same temporary preview as in Cards.
/// </summary>
public sealed partial class DecksView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Adw.NavigationView navigation = Adw.NavigationView.New();
    private readonly Gtk.Stack scriptHost = Gtk.Stack.New();
    private bool AnimateChanges => Theme.UsesAnimations && Gtk.Settings.GetDefault()?.GtkEnableAnimations != false;
    private PageHeader pageHeader = null!;
    private CourseIndicator courseIndicator = null!;
    private readonly SelectorPair selectors = new();
    private readonly Gtk.Label learnedLine = Ui.Centered(Ui.Muted("", "caption-text"));
    private readonly Gtk.ProgressBar stageBar = Gtk.ProgressBar.New();
    private Gtk.Box progressSummary = null!;
    private readonly LessonBrowser browser = new(app.Engine);
    private SegmentedChoice scriptChoice = null!;
    private bool restoringSearch;
    private DeckPage? openDeck;

    public override string Title => "Lessons";

    public override async Task LoadAsync()
    {
        if (!await browser.LoadAsync(App.Lessons.Category))
        {
            return;
        }

        navigation.Add(CreateLibraryPage());
        navigation.OnPopped += (_, _) =>
        {
            openDeck = null;
            _ = ReloadLibraryAsync();
        };
        SetContentWithoutHeader(navigation);
        await ShowScriptAsync();
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        if (pageHeader is null || openDeck is not null) return false;
        if (key == Gdk.Constants.KEY_Escape) return pageHeader.CloseSearch();

        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;
        if (isControl && key == Gdk.Constants.KEY_f)
        {
            pageHeader.Open();

            return true;
        }

        return false;
    }

    // The library

    private async Task ChangeScriptAsync(string script)
    {
        // Preserve even a query typed just before switching, before the delayed search event.
        if (App.Lessons.Category == browser.ShownScript) App.Lessons.Search = SearchText;
        App.Lessons.Category = script;

        try
        {
            if (await browser.LoadAsync(script))
            {
                await ShowScriptAsync();
            }
        }
        catch (Exception error)
        {
            App.Lessons.Category = browser.ShownScript;
            scriptChoice.Show(browser.ShownScript);
            await Navigator.ShowErrorAsync("The lessons could not be loaded", error);
        }
    }

    public override void Leave()
    {
        if (pageHeader is not null && App.Lessons.Category == browser.ShownScript) App.Lessons.Search = SearchText;
        RememberPosition();
        browser.Leave();
    }

    private Adw.NavigationPage CreateLibraryPage()
    {
        var header = Navigator.CreateHeaderBar("Lessons");
        courseIndicator = new CourseIndicator(Theme);
        header.PackStart(courseIndicator.Button);

        var addButton = Gtk.Button.NewFromIconName(Ui.Icons.Add);
        addButton.SetTooltipText("New Lesson");
        addButton.AddCssClass("flat");
        addButton.AddCssClass("circular");
        addButton.OnClicked += (_, _) => NewLesson(addButton);
        pageHeader = new PageHeader(header, "Search Lessons", DeckWording.SearchPlaceholder(browser.Library),
            Theme.UsesAnimations, addButton);
        pageHeader.Entry.OnSearchChanged += async (_, _) => await SearchAsync(afterTyping: true);

        scriptHost.SetVexpand(true);
        scriptHost.SetHhomogeneous(false);
        scriptHost.SetVhomogeneous(false);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(pageHeader.Widget);
        scriptChoice = new SegmentedChoice("Lessons", LessonNavigation.Categories, App.Lessons.Category);
        scriptChoice.Changed += async script => await ChangeScriptAsync(script);
        selectors.FitGroups = scriptChoice.Fit;
        selectors.Row.Append(scriptChoice.Widget);
        selectors.Widget.SetMarginTop(12);
        stageBar.SetSizeRequest(164, -1);
        stageBar.SetHalign(Gtk.Align.Center);
        stageBar.AddCssClass("progress-track");
        stageBar.AddCssClass("lesson-stage");
        progressSummary = Ui.Column(4, learnedLine, stageBar);
        toolbar.SetContent(Ui.Column(0, Ui.Column(8, selectors.Widget, progressSummary), scriptHost));

        var page = Adw.NavigationPage.New(toolbar, "Lessons");
        page.SetTag("library");

        return page;
    }

    /// <summary>Keep the one category picker alive while replacing the coherent summary and list.</summary>
    private async Task ShowScriptAsync()
    {
        var library = browser.Library;
        if (App.Lessons.Search.Length > 0) pageHeader.Open();
        // Replacing one nonempty query with another can synchronously emit an intermediate
        // clear. It must not mount the unfiltered library or overwrite its scroll anchor.
        restoringSearch = true;
        try
        {
            pageHeader.Entry.SetText(App.Lessons.Search);
        }
        finally
        {
            restoringSearch = false;
        }
        pageHeader.SetPlaceholder(DeckWording.SearchPlaceholder(library));
        if (SearchText.Length == 0)
        {
            ShowLibrary();
        }
        else
        {
            SetSearching(true);
            await SearchAsync(afterTyping: false);
        }
    }

    private void ShowLibrary()
    {
        if (browser.Library.Progress is { } progress)
        {
            learnedLine.SetText(progress.Label);
            stageBar.SetFraction(Math.Clamp(progress.Fraction, 0, 1));
            progressSummary.SetTooltipText(progress.Explanation);
        }
        SetSearching(false);
        ShowRows(browser.Library);
    }

    private async Task ReloadLibraryAsync()
    {
        try
        {
            var previous = browser.Library;
            if (!await browser.LoadAsync(App.Lessons.Category) || ReferenceEquals(previous, browser.Library))
            {
                return;
            }

            if (SearchText.Length == 0)
            {
                ShowLibrary();
            }
            else
            {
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
        // Programmatic restoration already loads the results; ignore the native text-change echo.
        if (restoringSearch || browser.ShownScript != App.Lessons.Category
            || (afterTyping && query == App.Lessons.Search)) return;
        App.Lessons.Search = query;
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
            ShowLibrary();
            return;
        }

        if (found is not null)
        {
            SetSearching(true);
            ShowRows(found);
        }
    }

    private void SetSearching(bool searching)
    {
        var show = !searching && browser.Library.Progress is not null;
        progressSummary.SetVisible(show);
    }

    // A deck's own page

    private async Task OpenDeckAsync(string id)
    {
        if (browser.IsLoading || visiblePage?.Script != browser.ShownScript || visiblePage.Search != SearchText)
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
        RememberPosition();
        openDeck = new DeckPage(App, Navigator, detail, deleted: () => navigation.Pop());
        navigation.Push(openDeck.Page);
    }
}
