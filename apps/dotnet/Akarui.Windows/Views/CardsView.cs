using System.Collections.ObjectModel;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views.Cards;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Akarui.Windows.Views;

/// <summary>
/// Kanji by level and kana by row, with a line under each that grows as it becomes familiar. Search finds
/// characters by meaning, reading or the character itself.
/// </summary>
public sealed partial class CardsView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    internal const int TileSize = 72;
    internal const int TileGap = 8;

    private static readonly string TileTemplate = $"""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <Grid Width="{TileSize}" Height="{TileSize}" CornerRadius="16">
            <TextBlock HorizontalAlignment="Center" VerticalAlignment="Center" FontSize="34" />
            <Rectangle Height="4" RadiusX="2" RadiusY="2" HorizontalAlignment="Left" VerticalAlignment="Bottom" Margin="12,0,12,8" />
          </Grid>
        </DataTemplate>
        """;

    private PageStack stack = null!;
    private CollectionPanel? collection;
    private int level = 5;
    private string filter = "all";
    private string search = "";
    private BrowseState? state;
    private ObservableCollection<CharacterTile> shownTiles = [];
    private readonly Grid layout = new() { RowSpacing = 14, Padding = new Thickness(24, 20, 24, 0) };
    private readonly GridView tiles = new() { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
    private readonly ScrollViewer kana = new()
    {
        Visibility = Visibility.Collapsed,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
    };
    private readonly TextBlock countText = new();
    private readonly StackPanel controls = new() { Spacing = 12 };
    private readonly WrapPanel choiceRow = new() { Spacing = 12, CentersLines = true };
    private SegmentedChoice? levelChoice;
    private readonly CardBrowser browser = new(app.Engine);
    private TileBrushes? brushes;

    /// <summary>Made once per page instead of once per tile, since tiles are filled while scrolling.</summary>
    private sealed record TileBrushes(SolidColorBrush Ink, SolidColorBrush Muted, SolidColorBrush Strength);

    public override async Task LoadAsync()
    {
        brushes = new TileBrushes(new SolidColorBrush(Theme.Ink), new SolidColorBrush(Theme.Muted), new SolidColorBrush(Theme.Good));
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
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        countText.Foreground = new SolidColorBrush(Theme.Muted);
        countText.FontSize = Ui.CaptionSize;

        tiles.ItemTemplate = (DataTemplate)XamlReader.Load(TileTemplate);
        tiles.ItemContainerStyle = CreateTileContainerStyle();
        // The grid slides as a whole when its cards change; tiles do not each fly in on their own.
        tiles.ItemContainerTransitions = [];
        UseTileColors(tiles.Resources);
        tiles.ContainerContentChanging += FillTile;
        tiles.ItemClick += async (_, args) =>
        {
            // A tile held for a look at its character opens nothing when it is let go.
            var isPeeked = tiles.ContainerFromItem(args.ClickedItem) is UIElement container && !Navigator.Peek.ShouldOpen(container);

            if (!isPeeked)
            {
                await Navigator.OpenCharacterAsync(((CharacterTile)args.ClickedItem).Symbol);
            }
        };
        ScrollViewer.SetVerticalScrollBarVisibility(tiles, ScrollBarVisibility.Hidden);
        AutomationProperties.SetName(tiles, "Characters");

        countText.TextWrapping = TextWrapping.Wrap;
        countText.TextAlignment = TextAlignment.Center;
        lastExam.TextAlignment = TextAlignment.Center;
        lastExam.Foreground = Theme.MutedBrush;
        var open = Ui.Centered(Ui.TextButton("Words & collections", (_, _) => OpenCollection()));
        var counts = Ui.Column(2, countText, lastExam, open);
        Grid.SetRow(counts, 1);
        Grid.SetRow(tiles, 2);
        Grid.SetRow(kana, 2);
        layout.Children.Add(controls);
        layout.Children.Add(counts);
        layout.Children.Add(tiles);
        layout.Children.Add(kana);
        stack = new PageStack(Theme);
        stack.SetRoot(PageStack.WithHeader(CreateHeader(), CreateCenteredColumns(layout, 980)));
        stack.Popped += async () =>
        {
            collection = null;
            await RefreshAsync();
        };
        Content = stack.Host;
    }

    private void OpenCollection()
    {
        // An in-flight exam setup belongs to the grid, never to the collection that replaced it.
        browser.Invalidate();
        collection = new CollectionPanel(App, Navigator);
        stack.Push(stack.CreatePage("Words & collections", CreatePage(collection.Widget, 680)));
    }

    /// <summary>
    /// Asks the engine for the cards to show. When the learner has already asked for something
    /// else in the meantime, the older answer is dropped so it cannot replace the newer one.
    /// </summary>
    private Task<BrowseState?> RequestBrowseAsync(bool afterTyping = false)
    {
        examButton.IsEnabled = false;
        countText.Opacity = 0;
        lastExam.Opacity = 0;

        return browser.LoadAsync(new ExamCategory(App.LibraryScript, level, filter, search), afterTyping);
    }

    public override void Leave() => browser.Invalidate();

    /// <summary>The controls are made once; afterwards only the cards under them change.</summary>
    private void BuildControls(BrowseState browse)
    {
        var scripts = BrowseState.ScriptChoices;
        var scriptChoice = new SegmentedChoice("Script", scripts, browse.Script, Theme);
        scriptChoice.Changed += async value => await ChangeAsync(() => App.LibraryScript = value, scripts, value);

        scriptChoice.HorizontalAlignment = HorizontalAlignment.Center;

        var filterChoice = new SegmentedChoice("Show", browse.Filters, browse.Filter, Theme, compact: true);
        filterChoice.Changed += async value => await ChangeAsync(() => filter = value, browse.Filters, value);

        choiceRow.Children.Add(filterChoice);
        controls.Children.Add(scriptChoice);
        controls.Children.Add(choiceRow);
    }

    /// <summary>
    /// Levels exist only for kanji. The choice is made again when the script changes, since the
    /// engine sends the levels with the cards; switching levels keeps the same choice.
    /// </summary>
    private void ShowLevelChoiceFor(BrowseState browse)
    {
        if (levelChoice is not null)
        {
            choiceRow.Children.Remove(levelChoice);
            levelChoice = null;
        }

        var isKanji = browse.Script == "kanji";

        if (!isKanji)
        {
            return;
        }

        levelChoice = new SegmentedChoice("Level", browse.Levels, browse.Level.ToString(), Theme, compact: true);
        levelChoice.Changed += async value => await ChangeAsync(() => level = int.Parse(value), browse.Levels, value);
        choiceRow.Children.Insert(0, levelChoice);
    }

    /// <summary>
    /// Applies a choice and slides the new cards in from the side of the chosen button, as if
    /// turning to the next slide.
    /// </summary>
    private async Task ChangeAsync(Action change, IReadOnlyList<Choice> choices, string chosenValue)
    {
        var previousState = state;
        change();

        var nextState = await RequestBrowseAsync();

        if (nextState is null)
        {
            return;
        }

        var slide = ChooseSlideDirection(previousState, choices, chosenValue);
        ShowTiles(nextState, slide);
    }

    private static SlideDirection ChooseSlideDirection(BrowseState? previousState, IReadOnlyList<Choice> choices, string chosenValue)
    {
        var values = choices.Select(choice => choice.ValueText).ToList();
        var chosenPosition = values.IndexOf(chosenValue);
        var previousValue = FindPreviousValue(previousState, values);
        var previousPosition = values.IndexOf(previousValue);

        return chosenPosition >= previousPosition ? SlideDirection.FromRight : SlideDirection.FromLeft;
    }

    /// <summary>Which of these choices was in effect before: the script, the level or the filter.</summary>
    private static string FindPreviousValue(BrowseState? previousState, List<string> values)
    {
        if (previousState is null)
        {
            return "";
        }

        string[] previousValues = [previousState.Script, previousState.Level.ToString(), previousState.Filter];

        return previousValues.FirstOrDefault(values.Contains) ?? "";
    }

    /// <summary>"12 of 79 learned", the learned number brighter, and how many are shown when a filter hides some.</summary>
    private void ShowCount(BrowseState browse)
    {
        App.LastCardSelection = ExamCategory.From(browse);
        lastExam.Text = browse.LastExamText;
        lastExam.Visibility = browse.LastExamText.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        countText.Opacity = 1;
        lastExam.Opacity = 1;
        examButton.IsEnabled = browser.CanStartExam;

        countText.Inlines.Clear();

        if (browse.LearnedCount is int learned && browse.TotalCount is int total && total > 0)
        {
            var number = new Microsoft.UI.Xaml.Documents.Run
            {
                Text = learned.ToString("N0", System.Globalization.CultureInfo.CurrentCulture),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Theme.Ink),
            };
            var shown = browse.Tiles.Count != total ? $" · {browse.CountText} shown" : "";
            countText.Inlines.Add(number);
            countText.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = $" of {total:N0} learned{shown}" });

            return;
        }

        countText.Text = browse.CountText;
    }

    private void ShowTiles(BrowseState browse, SlideDirection? slide)
    {
        if (state?.Script != browse.Script)
        {
            ShowLevelChoiceFor(browse);
        }

        state = browse;
        ShowCount(browse);

        if (browse.KanaRows is { } rows)
        {
            tiles.Visibility = Visibility.Collapsed;
            kana.Visibility = Visibility.Visible;
            ShowKanaRows(rows, browse.Tiles, scrollPosition: 0);
        }
        else
        {
            kana.Visibility = Visibility.Collapsed;
            kana.Content = null;
            tiles.Visibility = Visibility.Visible;
            shownTiles = new ObservableCollection<CharacterTile>(browse.Tiles);
            tiles.ItemsSource = shownTiles;
        }

        if (slide is SlideDirection direction)
        {
            Motion.SlideIn(browse.KanaRows is null ? tiles : kana, direction, Theme.UsesAnimations);
        }
    }

    private void ShowKanaRows(IReadOnlyList<BrowseKanaRow> rows, IReadOnlyList<CharacterTile> cards, double scrollPosition)
    {
        var tilesBySymbol = cards.ToDictionary(tile => tile.Symbol);
        kana.Content = KanaRows.Create(rows, symbol => CreateKanaTile(tilesBySymbol[symbol]), Theme);
        ScrollTo(kana, scrollPosition);
    }

    private Button CreateKanaTile(CharacterTile tile)
    {
        var content = (Grid)tiles.ItemTemplate.LoadContent();
        FillTileContent(content, tile);
        var button = new Button
        {
            Content = new Viewbox { Child = content, StretchDirection = StretchDirection.DownOnly },
            MaxWidth = TileSize,
            MaxHeight = TileSize,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            CornerRadius = content.CornerRadius,
            MinWidth = 0,
        };
        AutomationProperties.SetName(button, DescribeTile(tile));
        Navigator.Peek.AttachCharacter(button, () => tile.Symbol, App.Engine, Theme);
        button.Click += async (_, _) =>
        {
            if (Navigator.Peek.ShouldOpen(button))
            {
                await Navigator.OpenCharacterAsync(tile.Symbol);
            }
        };

        return button;
    }

    /// <summary>
    /// Changes only the tiles that are different now, so the level, the filter, the search and the place
    /// in the list all stay.
    /// </summary>
    public override async Task RefreshAsync()
    {
        var newState = await RequestBrowseAsync();

        if (newState is null)
        {
            return;
        }

        // Opening a collection may have interrupted a script or search change in the grid.
        if (newState.Script != state?.Script || (newState.KanaRows is null) != (state?.KanaRows is null))
        {
            ShowTiles(newState, slide: null);
            return;
        }

        state = newState;
        ShowCount(newState);

        if (newState.KanaRows is { } rows)
        {
            ShowKanaRows(rows, newState.Tiles, kana.VerticalOffset);

            return;
        }

        var newSymbols = newState.Tiles.Select(tile => tile.Symbol).ToHashSet();
        var tilesThatLeft = shownTiles.Where(tile => !newSymbols.Contains(tile.Symbol)).ToList();

        foreach (var tile in tilesThatLeft)
        {
            shownTiles.Remove(tile);
        }

        for (var index = 0; index < newState.Tiles.Count; index++)
        {
            PlaceTile(newState.Tiles[index], index);
        }
    }

    private void PlaceTile(CharacterTile tile, int index)
    {
        var isSameCharacter = index < shownTiles.Count && shownTiles[index].Symbol == tile.Symbol;

        if (!isSameCharacter)
        {
            shownTiles.Insert(index, tile);
        }
        else if (shownTiles[index] != tile)
        {
            shownTiles[index] = tile;
        }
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

    /// <summary>The item container draws nothing itself; the rounded tile shows hover and press.</summary>
    private static Style CreateTileContainerStyle()
    {
        var hasDefaultStyle = Application.Current.Resources.TryGetValue("DefaultGridViewItemStyle", out var defaultStyle);
        var style = new Style(typeof(GridViewItem));

        if (hasDefaultStyle)
        {
            style.BasedOn = (Style)defaultStyle;
        }

        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(TileGap / 2)));

        return style;
    }

    private static void UseTileColors(ResourceDictionary resources)
    {
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        string[] containerBrushKeys =
        [
            "GridViewItemBackground",
            "GridViewItemBackgroundPointerOver",
            "GridViewItemBackgroundPressed",
            "GridViewItemPointerOverBorderBrush",
            "GridViewItemSelectedBorderBrush",
        ];

        foreach (var key in containerBrushKeys)
        {
            resources[key] = transparent;
        }
    }

    /// <summary>
    /// Hovering lightens the tile a little and pressing a little more, in the tile's own rounded
    /// shape. Tiles are recycled while scrolling, so this is set up once per tile.
    /// </summary>
    private void AddHoverOnce(Grid tile)
    {
        var isAlreadySetUp = tile.Tag is true;

        if (isAlreadySetUp)
        {
            return;
        }

        tile.Tag = true;
        var restingBrush = new SolidColorBrush(Theme.Surface);
        var hoverBrush = new SolidColorBrush(Theme.Mix(Theme.Surface, Theme.Ink, 0.07));
        var pressedBrush = new SolidColorBrush(Theme.Mix(Theme.Surface, Theme.Ink, 0.12));

        tile.Background = restingBrush;
        tile.PointerEntered += (_, _) => tile.Background = hoverBrush;
        tile.PointerExited += (_, _) => tile.Background = restingBrush;
        tile.PointerCanceled += (_, _) => tile.Background = restingBrush;
        tile.PointerPressed += (_, _) => tile.Background = pressedBrush;
        tile.PointerReleased += (_, _) => tile.Background = hoverBrush;
    }

    private readonly HashSet<SelectorItem> peekContainers = [];

    /// <summary>A tile held down shows its character; containers are reused, so the symbol is read when it is held.</summary>
    private void AddPeekOnce(SelectorItem container)
    {
        if (peekContainers.Add(container))
        {
            Navigator.Peek.AttachCharacter(container, () => (container.Content as CharacterTile)?.Symbol ?? "", App.Engine, Theme);
        }
    }

    /// <summary>Fills a tile as it scrolls into view; only visible tiles exist.</summary>
    private void FillTile(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        var tile = (CharacterTile)args.Item;
        var grid = (Grid)args.ItemContainer.ContentTemplateRoot;
        FillTileContent(grid, tile);
        AddPeekOnce(args.ItemContainer);
        AutomationProperties.SetName(args.ItemContainer, DescribeTile(tile));
    }

    private void FillTileContent(Grid grid, CharacterTile tile)
    {
        var symbolText = (TextBlock)grid.Children[0];
        var strengthLine = (Rectangle)grid.Children[1];
        AddHoverOnce(grid);

        symbolText.Text = tile.Symbol;
        symbolText.FontSize = tile.Symbol.EnumerateRunes().Skip(1).Any() ? 24 : 34;
        symbolText.FontFamily = Theme.CharacterFont;
        symbolText.Foreground = tile.IsIntroduced ? brushes!.Ink : brushes!.Muted;

        var lineWidth = (TileSize - 24) * Math.Clamp(tile.Strength, 0, 1);
        strengthLine.Width = tile.IsIntroduced ? Math.Max(4, lineWidth) : 0;
        strengthLine.Fill = brushes.Strength;
    }

    private static string DescribeTile(CharacterTile tile)
    {
        if (!tile.IsIntroduced)
        {
            return $"{tile.Symbol}, not studied yet";
        }

        var percentage = Math.Round(tile.Strength * 100);

        return $"{tile.Symbol}, {percentage}% strong";
    }
}
