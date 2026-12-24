using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views.Cards;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// All characters, by level, with a line under each that grows as it becomes familiar. Search finds
/// characters by meaning, reading or the character itself. The controls are made once; choosing a
/// level, script or filter slides the new cards in like the next slide.
/// </summary>
public sealed class CardsView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Cards";

    private readonly Gtk.Box controls = Ui.Column(12);
    private readonly Gtk.Box choiceRow = Ui.Row(12);
    private readonly Gtk.Label countText = Ui.Muted("", "caption-text");
    private readonly Gtk.Stack slides = Gtk.Stack.New();
    private readonly Gtk.SearchBar searchBar = Gtk.SearchBar.New();
    private readonly Gtk.SearchEntry searchEntry = Gtk.SearchEntry.New();
    private TileGrid[] grids = [];
    private int shownGridIndex;
    private SegmentedChoice? levelChoice;
    private BrowseState? state;
    private string script = "kanji";
    private int level = 5;
    private string filter = "all";
    private string search = "";
    private CancellationTokenSource? searchDelay;
    private int browseRequestNumber;

    public override async Task LoadAsync()
    {
        script = App.Settings.Study.Script;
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

        var column = Ui.Column(14, controls, countText, slides);
        column.SetMarginTop(20);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(980);
        clamp.SetChild(column);

        // Search as in Decks: a button at the end of the header bar, or Ctrl+F, brings a search bar under it.
        var header = Navigator.CreateHeaderBar(Title);
        var searchButton = Gtk.ToggleButton.New();
        searchButton.SetIconName(Ui.Icons.Search);
        searchButton.SetTooltipText("Search Cards (Ctrl+F)");
        searchButton.BindProperty("active", searchBar, "search-mode-enabled", GObject.BindingFlags.Bidirectional | GObject.BindingFlags.SyncCreate);
        header.PackEnd(searchButton);

        searchEntry.SetPlaceholderText("Meaning, reading or character");
        searchEntry.SetHexpand(true);
        var searchClamp = Adw.Clamp.New();
        searchClamp.SetMaximumSize(560);
        searchClamp.SetChild(searchEntry);
        searchBar.SetChild(searchClamp);
        searchBar.ConnectEntry(searchEntry);
        searchEntry.OnSearchChanged += async (_, _) => await SearchSoonAsync(searchEntry.GetText().Trim());
        searchBar.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "search-mode-enabled" && !searchBar.GetSearchMode())
            {
                searchEntry.SetText("");
            }
        };

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.AddTopBar(searchBar);
        toolbar.SetContent(clamp);
        SetContentWithoutHeader(toolbar);
    }

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;

        if (isControl && key == Gdk.Constants.KEY_f)
        {
            searchBar.SetSearchMode(true);
            searchEntry.GrabFocus();

            return true;
        }

        return false;
    }

    /// <summary>
    /// Asks the engine for the cards to show. When the learner has already asked for something
    /// else in the meantime, the older answer is dropped so it cannot replace the newer one.
    /// </summary>
    private async Task<BrowseState?> RequestBrowseAsync()
    {
        var requestNumber = ++browseRequestNumber;
        var answer = await App.Engine.SendAsync<BrowseState>("browse", new { script, level, filter, search });
        var isLatestRequest = requestNumber == browseRequestNumber;

        return isLatestRequest ? answer : null;
    }

    private void BuildControls(BrowseState browse)
    {
        Choice[] scripts =
        [
            new(AkaruiJson.ToElement("kanji"), "Kanji"),
            new(AkaruiJson.ToElement("hiragana"), "Hiragana"),
            new(AkaruiJson.ToElement("katakana"), "Katakana"),
        ];

        var scriptChoice = new SegmentedChoice("Script", scripts, browse.Script);
        scriptChoice.Changed += async value => await ChangeAsync(() => script = value, scripts, value);
        scriptChoice.Widget.SetHalign(Gtk.Align.Start);

        var filterChoice = new SegmentedChoice("Show", browse.Filters, browse.Filter);
        filterChoice.Changed += async value => await ChangeAsync(() => filter = value, browse.Filters, value);
        choiceRow.Append(filterChoice.Widget);

        controls.Append(scriptChoice.Widget);
        controls.Append(choiceRow);
        ShowLevelChoiceFor(browse);
    }

    /// <summary>
    /// Levels exist only for kanji. The choice is made again when the script changes, since the
    /// engine sends the levels with the cards; switching levels keeps the same choice.
    /// </summary>
    private void ShowLevelChoiceFor(BrowseState browse)
    {
        if (levelChoice is not null)
        {
            choiceRow.Remove(levelChoice.Widget);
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
        choiceRow.Prepend(levelChoice.Widget);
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
        var scriptHasChanged = previousState?.Script != nextState.Script;

        if (scriptHasChanged)
        {
            ShowLevelChoiceFor(nextState);
        }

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
        state = browse;
        ShowCount(browse);

        var slidesIn = slide is not null && Theme.UsesAnimations;

        if (!slidesIn)
        {
            grids[shownGridIndex].Show(browse.Tiles);

            return;
        }

        var nextGridIndex = 1 - shownGridIndex;
        grids[nextGridIndex].Show(browse.Tiles);
        slides.SetVisibleChildFull(nextGridIndex == 0 ? "first" : "second", slide!.Value);
        shownGridIndex = nextGridIndex;
    }

    /// <summary>Searches when typing pauses, not on every key.</summary>
    private async Task SearchSoonAsync(string text)
    {
        searchDelay?.Cancel();
        var delay = new CancellationTokenSource();
        searchDelay = delay;

        try
        {
            await Task.Delay(250, delay.Token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        search = text;
        var nextState = await RequestBrowseAsync();

        if (nextState is not null)
        {
            ShowTiles(nextState, slide: null);
        }
    }
}
