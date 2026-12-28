using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Automation;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// A personal path alongside the three script libraries and thematic vocabulary.
/// A click opens the lesson. Holding a row shows the same temporary preview as in Cards.
/// </summary>
public sealed partial class DecksView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Grid scriptHost = new();
    private readonly global::Windows.UI.ViewManagement.UISettings system = new();
    private bool AnimateChanges => Theme.UsesAnimations && system.AnimationsEnabled;
    private PageStack? stack;
    private SearchField searchField = null!;
    private CourseIndicator courseIndicator = null!;
    private TextBlock learnedLine = null!;
    private LessonStageBar stageBar = null!;
    private StackPanel progressSummary = null!;
    private readonly LessonBrowser browser = new(app.Engine);
    private SegmentedChoice scriptChoice = null!;
    private bool restoringSearch;
    private DeckPage? openDeck;

    public override async Task LoadAsync()
    {
        if (!await browser.LoadAsync(App.Lessons.Category))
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
        Content = stack.Host;
        await ShowScriptAsync();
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
        if (searchField is not null && App.Lessons.Category == browser.ShownScript) App.Lessons.Search = SearchText;
        RememberPosition();
        browser.Leave();
    }

    private FrameworkElement CreateLibraryPage()
    {
        searchField = new SearchField("Search Lessons", DeckWording.SearchPlaceholder(browser.Library), Theme);
        searchField.Changed += async _ => await SearchAsync(afterTyping: true);
        scriptChoice = new SegmentedChoice("Lessons", LessonNavigation.Categories, App.Lessons.Category, Theme)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        scriptChoice.Changed += async script => await ChangeScriptAsync(script);
        learnedLine = Ui.Centered(Ui.Muted("", Theme, Ui.CaptionSize));
        stageBar = new LessonStageBar(Theme);
        progressSummary = Ui.Column(4, learnedLine, stageBar.Track);
        var header = Ui.Column(8, scriptChoice, progressSummary);
        header.SizeChanged += (_, args) => scriptChoice.Fit(args.NewSize.Width);
        var searchRow = CreateCenteredColumns(Ui.WithMargin(header, 24, 4, 24, 0), 820);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(searchRow);
        Grid.SetRow(scriptHost, 1);
        layout.Children.Add(scriptHost);

        var addButton = Ui.IconButton(Glyphs.Add, "New Lesson", (sender, _) => NewLesson((Button)sender), 36);
        courseIndicator = new CourseIndicator(Theme);
        var titleBar = PageHeader.Create("Lessons", Theme, [addButton], searchField, courseIndicator.Button);
        return PageStack.WithHeader(titleBar, layout);
    }

    /// <summary>Keep the one category picker alive while replacing the coherent summary and list.</summary>
    private async Task ShowScriptAsync()
    {
        var library = browser.Library;
        if (App.Lessons.Search.Length > 0) searchField.FocusText();
        // Replacing one nonempty query with another can synchronously emit an intermediate
        // clear. It must not mount the unfiltered library or overwrite its scroll anchor.
        restoringSearch = true;
        try
        {
            searchField.Text = App.Lessons.Search;
        }
        finally
        {
            restoringSearch = false;
        }
        searchField.SetPlaceholder(DeckWording.SearchPlaceholder(library));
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
            learnedLine.Text = progress.Label;
            stageBar.Show(progress.Fraction);
            AutomationProperties.SetHelpText(learnedLine, progress.Explanation);
            ToolTipService.SetToolTip(progressSummary, progress.Explanation);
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

    private string SearchText => searchField.Text.Trim();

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
        progressSummary.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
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
        openDeck = new DeckPage(App, Navigator, stack!, detail, deleted: () => stack!.Pop());
        stack!.Push(openDeck.Element);
    }
}
