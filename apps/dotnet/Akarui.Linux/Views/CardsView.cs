using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views.Cards;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Kanji by level and kana by row, with a line under each that grows as it becomes familiar. Search finds
/// characters by meaning, reading or the character itself. The controls are made once; choosing a
/// level, script or filter slides the new cards in like the next slide.
/// </summary>
public sealed partial class CardsView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Cards";

    private readonly Adw.NavigationView navigation = Adw.NavigationView.New();
    private CollectionPanel? collection;
    private readonly Gtk.Box controls = Ui.Column(12);
    private readonly SelectorPair choiceRow = new();
    private readonly Gtk.Label countText = Ui.Muted("", "caption-text");
    private readonly Gtk.Stack slides = Gtk.Stack.New();
    private PageHeader pageHeader = null!;
    private TileGrid[] grids = [];
    private int shownGridIndex;
    private SegmentedChoice? levelChoice;
    private BrowseState? state;
    private int level = 5;
    private string filter = "all";
    private string search = "";
    private readonly CardBrowser browser = new(app.Engine);

    public override async Task LoadAsync()
    {
        if (App.LastCardSelection is { } previous && previous.Script == App.LibraryScript)
        {
            level = previous.Level;
            filter = previous.Filter;
            search = previous.Search;
        }

        BuildLayout();

        var firstState = await RequestBrowseAsync();

        if (firstState is not null)
        {
            BuildControls(firstState);
            ShowTiles(firstState, slide: null);
        }
    }

    private void BuildLayout()
    {
        void AttachPeek(Gtk.Widget tile, Func<string> symbol) => Navigator.Peek.AttachCharacter(tile, symbol, App.Engine, Theme);
        grids = [new TileGrid(Theme, Navigator.OpenCharacterAsync, AttachPeek), new TileGrid(Theme, Navigator.OpenCharacterAsync, AttachPeek)];
        slides.AddNamed(grids[0].Scroller, "first");
        slides.AddNamed(grids[1].Scroller, "second");
        slides.SetTransitionDuration(Motion.SlideMilliseconds);
        slides.SetVexpand(true);

        var open = Ui.TextButton("Words & collections", OpenCollection);
        open.SetHalign(Gtk.Align.Center);
        var counts = Ui.Column(2, Ui.Centered(countText), Ui.Centered(lastExam), open);
        var column = Ui.Column(14, controls, counts, Ui.Column(0, WatchGridWidth(), slides));
        column.SetMarginTop(20);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(980);
        clamp.SetChild(column);

        var header = Navigator.CreateHeaderBar(Title);
        header.PackStart(CreateExamButton());
        pageHeader = new PageHeader(header, "Search Cards", "Meaning, reading or character", Theme.UsesAnimations);
        if (search.Length > 0)
        {
            pageHeader.Open();
            pageHeader.Entry.SetText(search);
        }

        // SearchChanged is itself delayed; invalidate the old exam on the actual edit.
        pageHeader.Entry.OnNotify += async (_, args) =>
        {
            if (args.Pspec.GetName() == "text")
            {
                await SearchSoonAsync(pageHeader.Entry.GetText());
            }
        };

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(pageHeader.Widget);
        toolbar.SetContent(Ui.Column(0, WatchHeaderWidth(), clamp));
        navigation.Add(Adw.NavigationPage.New(toolbar, Title));
        navigation.OnPopped += async (_, _) =>
        {
            collection = null;
            if (await RequestBrowseAsync() is { } refreshed)
            {
                ShowTiles(refreshed, slide: null);
            }
        };
        SetContentWithoutHeader(navigation);
    }

    private void OpenCollection()
    {
        // An in-flight exam setup belongs to the grid, never to the collection that replaced it.
        browser.Invalidate();
        collection = new CollectionPanel(App, Navigator);
        var header = Adw.HeaderBar.New();
        header.SetTitleWidget(Adw.WindowTitle.New("Words & collections", ""));
        var toolbar = WithHeader(header, Ui.Page(collection.Widget, 680));
        navigation.Push(Adw.NavigationPage.New(toolbar, "Words & collections"));
    }

    /// <summary>Fit both the current and incoming slide without fetching the cards again.</summary>
    private Gtk.DrawingArea WatchGridWidth()
    {
        var width = Gtk.DrawingArea.New();
        width.SetHexpand(true);
        width.OnResize += (_, _) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
        {
            foreach (var grid in grids)
            {
                grid.Fit(width.GetWidth());
            }

            return false;
        });

        return width;
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;

        if (isControl && key == Gdk.Constants.KEY_f)
        {
            if (collection is not null)
            {
                collection.FocusSearch();
            }
            else
            {
                pageHeader.Open();
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Asks the engine for the cards to show. When the learner has already asked for something
    /// else in the meantime, the older answer is dropped so it cannot replace the newer one.
    /// </summary>
    private Task<BrowseState?> RequestBrowseAsync(bool afterTyping = false)
    {
        examButton.SetSensitive(false);
        countText.SetOpacity(0);
        lastExam.SetOpacity(0);

        return browser.LoadAsync(new ExamCategory(App.LibraryScript, level, filter, search), afterTyping);
    }

    public override void Leave() => browser.Invalidate();

    private void BuildControls(BrowseState browse)
    {
        var scripts = BrowseState.ScriptChoices;
        var scriptChoice = new SegmentedChoice("Script", scripts, browse.Script);
        scriptChoice.Changed += async value => await ChangeAsync(() => App.LibraryScript = value, scripts, value);

        var filterChoice = new SegmentedChoice("Show", browse.Filters, browse.Filter);
        filterChoice.Changed += async value => await ChangeAsync(() => filter = value, browse.Filters, value);
        filterChoice.Widget.AddCssClass("compact");
        choiceRow.Row.Append(filterChoice.Widget);

        controls.Append(scriptChoice.Widget);
        controls.Append(choiceRow.Widget);
    }

    /// <summary>
    /// Levels exist only for kanji. The choice is made again when the script changes, since the
    /// engine sends the levels with the cards; switching levels keeps the same choice.
    /// </summary>
    private void ShowLevelChoiceFor(BrowseState browse)
    {
        if (levelChoice is not null)
        {
            choiceRow.Row.Remove(levelChoice.Widget);
            choiceRow.Fit();
            levelChoice = null;
        }

        var isKanji = browse.Script == "kanji";

        if (!isKanji)
        {
            return;
        }

        var chosenLevel = browse.Level.ToString(CultureInfo.InvariantCulture);
        levelChoice = new SegmentedChoice("Level", browse.Levels, chosenLevel);
        levelChoice.Changed += async value => await ChangeAsync(() => level = int.Parse(value, CultureInfo.InvariantCulture), browse.Levels, value);
        levelChoice.Widget.AddCssClass("compact");
        choiceRow.Row.Prepend(levelChoice.Widget);
        choiceRow.Fit();
    }

    private async Task ChangeAsync(Action change, IReadOnlyList<Choice> choices, string chosenValue)
    {
        var previousState = state;
        change();

        var nextState = await RequestBrowseAsync();

        if (nextState is null)
        {
            return;
        }

        var slide = ChooseSlide(previousState, choices, chosenValue);
        ShowTiles(nextState, slide);
    }

    /// <summary>A choice further right brings the new cards in from the right.</summary>
    private static Gtk.StackTransitionType ChooseSlide(BrowseState? previousState, IReadOnlyList<Choice> choices, string chosenValue)
    {
        var values = choices.Select(choice => choice.ValueText).ToList();
        var chosenPosition = values.IndexOf(chosenValue);
        var previousPosition = values.IndexOf(FindPreviousValue(previousState, values));

        return chosenPosition >= previousPosition ? Gtk.StackTransitionType.SlideLeft : Gtk.StackTransitionType.SlideRight;
    }

    private static string FindPreviousValue(BrowseState? previousState, List<string> values)
    {
        if (previousState is null)
        {
            return "";
        }

        string[] previousValues = [previousState.Script, previousState.Level.ToString(CultureInfo.InvariantCulture), previousState.Filter];

        return previousValues.FirstOrDefault(values.Contains) ?? "";
    }

    /// <summary>"12 of 79 learned", the learned number brighter, and how many are shown when a filter hides some.</summary>
    private void ShowCount(BrowseState browse)
    {
        App.LastCardSelection = ExamCategory.From(browse);
        lastExam.SetText(browse.LastExamText);
        lastExam.SetVisible(browse.LastExamText.Length > 0);
        countText.SetOpacity(1);
        lastExam.SetOpacity(1);
        examButton.SetSensitive(browser.CanStartExam);

        if (browse.LearnedCount is int learned && browse.TotalCount is int total && total > 0)
        {
            var shown = browse.Tiles.Count != total ? $" · {Ui.Escape(browse.CountText)} shown" : "";
            countText.SetMarkup($"<b>{learned:N0}</b> of {total:N0} learned{shown}");

            return;
        }

        countText.SetText(browse.CountText);
    }

    /// <summary>
    /// Fills the hidden grid and slides over to it, or, without a slide (search, the first load),
    /// refills the grid on screen.
    /// </summary>
    private void ShowTiles(BrowseState browse, Gtk.StackTransitionType? slide)
    {
        if (state?.Script != browse.Script)
        {
            ShowLevelChoiceFor(browse);
        }

        state = browse;
        ShowCount(browse);

        var slidesIn = slide is not null && Theme.UsesAnimations;

        if (!slidesIn)
        {
            grids[shownGridIndex].Show(browse);

            return;
        }

        var nextGridIndex = 1 - shownGridIndex;
        grids[nextGridIndex].Show(browse);
        slides.SetVisibleChildFull(nextGridIndex == 0 ? "first" : "second", slide!.Value);
        shownGridIndex = nextGridIndex;
    }

    /// <summary>Searches when typing pauses, not on every key.</summary>
    private async Task SearchSoonAsync(string text)
    {
        if (search == text.Trim())
        {
            return;
        }

        search = text.Trim();
        var nextState = await RequestBrowseAsync(afterTyping: true);

        if (nextState is not null)
        {
            ShowTiles(nextState, slide: null);
        }
    }
}
