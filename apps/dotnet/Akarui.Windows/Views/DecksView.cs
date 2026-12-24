using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// The deck library, as on the Mac: the JLPT levels side by side, each level's decks in a list, and the
/// learner's own decks above them. Search finds decks by name, topic and the meanings of their kanji.
/// A deck opens on a page of its own, with Start Exercise, Add to Study and its kanji; a right click
/// or a long press shows a deck at a glance.
/// </summary>
public sealed class DecksView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Grid levelHost = new();
    private readonly StackPanel searchResults = Ui.Column(12);
    private readonly StackPanel levelControls = Ui.Column(10);
    private readonly TextBox searchBox = new() { PlaceholderText = "Search: names, topics, meanings or kanji" };
    private readonly Grid contentHost = new();
    private PageStack? stack;
    private ScrollViewer? libraryPage;
    private ScrollViewer? searchPage;
    private DeckLibrary? library;
    private SegmentedChoice? levelChoice;
    private TextBlock? learnedLine;
    private int chosenLevel;
    private CancellationTokenSource? searchDelay;
    private int searchNumber;
    private DeckPage? openDeck;

    public override async Task LoadAsync()
    {
        chosenLevel = App.Preferences.DecksLevel;
        library = await App.Engine.SendAsync<DeckLibrary>("decks");
        stack = new PageStack(Theme);
        stack.Popped += () =>
        {
            openDeck = null;
            _ = ReloadLibraryAsync();
        };
        stack.SetRoot(CreateLibraryPage());
        ShowLibrary(slide: null);
        Content = stack.Host;
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        if (stack?.HandleKey(args) == true)
        {
            return;
        }

        var isControlDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (isControlDown && args.Key == VirtualKey.F && openDeck is null)
        {
            searchBox.Focus(FocusState.Keyboard);
            args.Handled = true;
        }
    }

    // The library

    private FrameworkElement CreateLibraryPage()
    {
        searchBox.MaxWidth = 560;
        searchBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(searchBox, "Search Decks");
        searchBox.TextChanged += (_, _) => SearchSoon(searchBox.Text.Trim());

        var libraryColumn = Ui.Column(14, levelControls, levelHost);
        libraryPage = CreatePage(libraryColumn, 820);
        searchPage = CreatePage(searchResults, 820);
        contentHost.Children.Add(libraryPage);

        // The search box stays above the library or the results, whichever is shown.
        var searchRow = CreateCenteredColumns(Ui.WithMargin(new Border { Child = searchBox }, 24, 4, 24, 0), 820);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(searchRow);
        Grid.SetRow(contentHost, 1);
        layout.Children.Add(contentHost);

        var add = Ui.IconButton(Glyphs.Add, "New Deck", (_, _) => _ = CreateDeckAsync(), 36);

        return stack!.CreatePage("Decks", layout, [add], showsBack: false);
    }

    private void ShowLibrary(SlideDirection? slide)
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
            levelChoice = new SegmentedChoice("Level", choices, (level?.Level ?? 5).ToString(), Theme) { HorizontalAlignment = HorizontalAlignment.Center };
            levelChoice.Changed += value => ChooseLevel(int.Parse(value));
            learnedLine = Ui.Centered(Ui.Muted("", Theme, Ui.CaptionSize));
            levelControls.Children.Add(levelChoice);
            levelControls.Children.Add(learnedLine);
        }

        if (learnedLine is not null)
        {
            var hasCounts = level?.LearnedCount is not null && level.TotalCount is not null;
            learnedLine.Text = hasCounts ? $"{level!.LearnedCount} of {level.TotalCount} learned" : "";
            learnedLine.Visibility = hasCounts ? Visibility.Visible : Visibility.Collapsed;
        }

        var list = CreateLevelList(library.Custom ?? [], level);

        if (slide is SlideDirection direction)
        {
            Motion.SlideTo(levelHost, list, direction, Theme.UsesAnimations);
        }
        else
        {
            levelHost.Children.Clear();
            levelHost.Children.Add(list);
        }
    }

    private void ChooseLevel(int level)
    {
        var order = (library?.Levels ?? []).Select(entry => entry.Level).ToList();
        var isForward = order.IndexOf(level) >= order.IndexOf(chosenLevel);
        chosenLevel = level;
        App.SavePreferences(App.Preferences with { DecksLevel = level });
        ShowLibrary(isForward ? SlideDirection.FromRight : SlideDirection.FromLeft);
    }

    private StackPanel CreateLevelList(IReadOnlyList<DeckSummary> custom, DeckLevel? level)
    {
        var column = Ui.Column(22);

        if (custom.Count > 0)
        {
            column.Children.Add(CreateDeckGroup("My Decks", custom, showsLevel: false));
        }

        if (level is not null)
        {
            column.Children.Add(CreateDeckGroup(level.Name, level.Decks, showsLevel: false));

            if (level.Description.Length > 0)
            {
                var description = Ui.Muted(level.Description, Theme, Ui.CaptionSize);
                description.Margin = new Thickness(4, -12, 0, 0);
                column.Children.Add(description);
            }
        }

        return column;
    }

    private StackPanel CreateDeckGroup(string title, IReadOnlyList<DeckSummary> decks, bool showsLevel)
    {
        return ListGroup.Create(title, decks.Select(deck => (UIElement)CreateDeckRow(deck, showsLevel)), Theme);
    }

    /// <summary>A deck in the library: its first kanji, its name, its size and how much of it is learned.</summary>
    private Button CreateDeckRow(DeckSummary deck, bool showsLevel)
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

        var preview = Ui.Japanese(string.Concat(deck.Preview.EnumerateRunes().Take(3).Select(rune => rune.ToString())), Theme, 20);
        preview.TextWrapping = TextWrapping.NoWrap;
        preview.Width = 70;

        var suffixes = new List<UIElement>();

        if (deck.IsInStudy)
        {
            var check = Ui.Icon(Glyphs.Check, 14);
            check.Foreground = new SolidColorBrush(Theme.Good);
            ToolTipService.SetToolTip(check, "In your study list");
            suffixes.Add(check);
        }

        if (deck.LearnedCount > 0 || deck.LearningCount > 0)
        {
            var count = ListRow.Detail($"{deck.LearnedCount}/{deck.Count}", Theme);
            ToolTipService.SetToolTip(count, $"{deck.LearnedCount} of {deck.Count} learned");
            suffixes.Add(count);
        }

        return ListRow.Create(Theme, deck.Name, string.Join(" · ", details), preview, suffixes,
            open: () => _ = OpenDeckAsync(deck.Id),
            peek: anchor => _ = PeekAsync(anchor, deck.Id));
    }

    private async Task ReloadLibraryAsync()
    {
        try
        {
            library = await App.Engine.SendAsync<DeckLibrary>("decks");
            ShowLibrary(slide: null);

            if (searchBox.Text.Trim().Length > 0)
            {
                await SearchAsync(searchBox.Text.Trim());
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
            ShowContent(libraryPage!);

            return;
        }

        var delay = new CancellationTokenSource();
        searchDelay = delay;
        _ = SearchAfterPauseAsync(query, delay.Token);
    }

    private async Task SearchAfterPauseAsync(string query, CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(200, cancellation);
            await SearchAsync(query);
        }
        catch (TaskCanceledException)
        {
            // More was typed.
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The decks could not be searched", error);
        }
    }

    private async Task SearchAsync(string query)
    {
        var number = ++searchNumber;
        var found = await App.Engine.SendAsync<DeckLibrary>("decks", new { search = query });

        if (number != searchNumber)
        {
            return;
        }

        // The search box stays on top, with the results below it.
        searchResults.Children.Clear();
        var results = found.Results ?? [];

        if (results.Count == 0)
        {
            var title = Ui.Centered(Ui.Heading("No Decks Found", Theme, Ui.BodyLargeSize));
            var explanation = Ui.Centered(Ui.Muted("Searched in deck names, topics and related words, and in what each kanji means.", Theme));
            explanation.TextAlignment = TextAlignment.Center;
            searchResults.Children.Add(Ui.WithMargin(Ui.Column(6, title, explanation), 0, 40, 0, 0));
        }
        else
        {
            searchResults.Children.Add(CreateDeckGroup("Decks", results, showsLevel: true));
        }

        ShowContent(searchPage!);
    }

    private void ShowContent(ScrollViewer page)
    {
        if (contentHost.Children.Count == 1 && contentHost.Children[0] == page)
        {
            return;
        }

        contentHost.Children.Clear();
        contentHost.Children.Add(page);
    }

    // A deck at a glance

    private async Task PeekAsync(FrameworkElement anchor, string id)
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

        var flyout = new Flyout();
        var column = Ui.Column(12);
        column.Width = 320;

        var title = Ui.Centered(Ui.Heading(detail.Name, Theme, Ui.BodyLargeSize));
        column.Children.Add(title);

        if (detail.Description.Length > 0)
        {
            var description = Ui.Centered(Ui.Muted(detail.Description, Theme));
            description.TextAlignment = TextAlignment.Center;
            column.Children.Add(description);
        }

        var tiles = new WrapPanel { Spacing = 6, CentersLines = true };

        foreach (var kanji in detail.Kanji.Take(24))
        {
            tiles.Children.Add(KanjiTiles.Peek(kanji, Theme));
        }

        column.Children.Add(tiles);
        column.Children.Add(Ui.Centered(Ui.Muted(PeekSummary(detail), Theme, Ui.CaptionSize)));

        var open = Ui.Centered(Ui.PrimaryButton("Open", (_, _) =>
        {
            flyout.Hide();
            _ = OpenDeckAsync(id);
        }));
        column.Children.Add(open);

        flyout.Content = column;
        flyout.ShowAt(anchor);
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
            openDeck = new DeckPage(App, Navigator, stack!, detail, deleted: () => stack!.Pop());
            stack!.Push(openDeck.Element);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The deck could not be opened", error);
        }
    }

    private async Task CreateDeckAsync()
    {
        var made = await DeckEditor.EditAsync(Navigator, Theme, "New Deck", "", "", "", async (name, description, symbols) =>
            await App.Engine.SendAsync<DeckDetail>("deck.create", new { name, description, symbols }));

        if (made is not null)
        {
            await ReloadLibraryAsync();
            await OpenDeckAsync(made.Id);
        }
    }
}

/// <summary>Kanji drawn by how well they are known: green when learned, the accent while learning.</summary>
public static class KanjiTiles
{
    public static global::Windows.UI.Color? StateColor(string state, Theme theme) => state switch
    {
        "learned" => theme.Good,
        "learning" => Theme.Mix(theme.Accent, theme.Surface, 0.45),
        _ => null,
    };

    /// <summary>A small tile in a deck's peek.</summary>
    public static Border Peek(DeckKanji kanji, Theme theme)
    {
        var color = StateColor(kanji.State, theme);
        var symbol = Ui.Japanese(kanji.Symbol, theme, 22);
        symbol.HorizontalAlignment = HorizontalAlignment.Center;
        symbol.VerticalAlignment = VerticalAlignment.Center;
        symbol.TextWrapping = TextWrapping.NoWrap;

        return new Border
        {
            Child = symbol,
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(theme.Ghost) { Opacity = 0.5 },
            BorderBrush = color is { } stroke ? new SolidColorBrush(stroke) : null,
            BorderThickness = new Thickness(color is null ? 0 : 1.5),
        };
    }
}

/// <summary>
/// One deck: what it is, Start Exercise and Add to Study, and its kanji in centred rows, each with its
/// meaning and reading, outlined by how well it is known. A kanji opens the same character dialog as
/// everywhere else; on the learner's own decks a right click offers to take one out.
/// </summary>
public sealed class DeckPage
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly PageStack stack;
    private readonly Action deleted;
    private readonly StackPanel column = Ui.Column(18);
    private readonly Grid pageHost = new();
    private DeckDetail detail;

    public DeckPage(AppState app, INavigator navigator, PageStack stack, DeckDetail detail, Action deleted)
    {
        this.app = app;
        this.navigator = navigator;
        this.stack = stack;
        this.detail = detail;
        this.deleted = deleted;
        Element = pageHost;
        Show();
    }

    public FrameworkElement Element { get; }

    private Theme Theme => app.Theme;

    private UIElement CreateMenuButton()
    {
        var menu = new MenuFlyout();
        var edit = new MenuFlyoutItem { Text = "Edit Deck…", Icon = new FontIcon { Glyph = Glyphs.Edit, FontFamily = Theme.SymbolFont } };
        edit.Click += (_, _) => _ = EditAsync();
        var delete = new MenuFlyoutItem { Text = "Delete Deck…", Icon = new FontIcon { Glyph = Glyphs.Delete, FontFamily = Theme.SymbolFont } };
        delete.Click += (_, _) => _ = DeleteAsync();
        menu.Items.Add(edit);
        menu.Items.Add(delete);

        var button = Ui.IconButton(Glyphs.More, "Edit or Delete This Deck", (sender, _) => menu.ShowAt((FrameworkElement)sender), 36);

        return button;
    }

    private void Show()
    {
        column.Children.Clear();
        var about = Ui.Column(4);

        if (detail.Description.Length > 0)
        {
            about.Children.Add(Ui.Text(detail.Description, Theme, Ui.BodyLargeSize));
        }

        var newCount = detail.Count - detail.LearnedCount - detail.LearningCount;
        var size = detail.Count == 1 ? "1 kanji" : $"{detail.Count} kanji";
        about.Children.Add(Ui.Muted($"{size} · {detail.LearnedCount} learned · {detail.LearningCount} learning · {newCount} not started", Theme));
        column.Children.Add(about);

        var start = Ui.PrimaryButton("Start Exercise", (_, _) => navigator.StartSession(detail.Kanji.Select(kanji => kanji.Symbol).ToList()));
        start.IsEnabled = detail.Kanji.Count > 0;

        var study = Ui.QuietButton(detail.IsInStudy ? "Remove from Study" : "Add to Study", (_, _) => _ = ToggleStudyAsync());
        study.IsEnabled = detail.Kanji.Count > 0;
        column.Children.Add(Ui.Row(12, start, study));

        if (detail.StudyCount > 0 && !detail.IsInStudy)
        {
            column.Children.Add(Ui.Muted($"{detail.StudyCount} of {detail.Count} already in My list", Theme, Ui.CaptionSize));
        }

        if (detail.Kanji.Count == 0)
        {
            column.Children.Add(Ui.Muted("No kanji yet. Add kanji to this deck with Edit Deck.", Theme));
        }
        else
        {
            var tiles = new WrapPanel { Spacing = 6, CentersLines = true };

            foreach (var kanji in detail.Kanji)
            {
                tiles.Children.Add(CreateKanjiItem(kanji));
            }

            column.Children.Add(tiles);
            var legend = Ui.Centered(Ui.Row(16, LegendItem("learned", "Learned"), LegendItem("learning", "Learning")));
            column.Children.Add(legend);
        }

        var actions = detail.IsCustom ? new[] { CreateMenuButton() } : [];
        var page = stack.CreatePage(detail.Name, AppView.CreateScrollingPage(column, 820), actions);
        pageHost.Children.Clear();
        pageHost.Children.Add(page);
    }

    private StackPanel LegendItem(string state, string label)
    {
        var swatch = new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(4),
            BorderBrush = new SolidColorBrush(KanjiTiles.StateColor(state, Theme)!.Value),
            BorderThickness = new Thickness(1.5),
            VerticalAlignment = VerticalAlignment.Center,
        };

        return Ui.Row(6, swatch, Ui.Muted(label, Theme, Ui.CaptionSize));
    }

    /// <summary>One kanji, without a box: the character, its meaning and its kun reading (or on reading).</summary>
    private Button CreateKanjiItem(DeckKanji kanji)
    {
        var reading = kanji.KunReading.Length > 0 ? kanji.KunReading : kanji.OnReading;
        var meaning = Ui.Centered(Ui.Text(kanji.Meaning, Theme, Ui.CaptionSize));
        meaning.FontWeight = FontWeights.SemiBold;
        meaning.TextWrapping = TextWrapping.NoWrap;
        meaning.TextTrimming = TextTrimming.CharacterEllipsis;
        meaning.MaxWidth = 80;

        var readingText = Ui.Centered(Ui.Japanese(reading, Theme, 11, Theme.Muted));
        readingText.TextWrapping = TextWrapping.NoWrap;
        readingText.TextTrimming = TextTrimming.CharacterEllipsis;
        readingText.MaxWidth = 80;

        var symbol = Ui.Centered(Ui.Japanese(kanji.Symbol, Theme, 36));
        var color = KanjiTiles.StateColor(kanji.State, Theme);
        var button = new Button
        {
            Content = Ui.Column(2, symbol, meaning, readingText),
            Width = 88,
            Padding = new Thickness(4, 8, 4, 8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderBrush = color is { } stroke ? new SolidColorBrush(stroke) : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12),
        };

        var stateName = kanji.State switch { "learned" => "learned", "learning" => "learning", _ => "not started" };
        var description = $"{kanji.Symbol}, {kanji.Meaning}, {reading}, {stateName}";
        AutomationProperties.SetName(button, description);
        ToolTipService.SetToolTip(button, description);
        button.Click += (_, _) => _ = OpenCharacterAsync(kanji.Symbol);

        if (detail.IsCustom)
        {
            var menu = new MenuFlyout();
            var remove = new MenuFlyoutItem { Text = "Remove from Deck" };
            remove.Click += (_, _) =>
            {
                var symbols = string.Concat(detail.Kanji.Where(other => other.Symbol != kanji.Symbol).Select(other => other.Symbol));
                _ = SaveAsync(new { id = detail.Id, symbols }, $"{kanji.Symbol} could not be removed");
            };
            menu.Items.Add(remove);
            button.ContextFlyout = menu;
        }

        return button;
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
        catch (EngineException)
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

    private async Task SaveAsync(object changes, string failure)
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.save", changes);
            Show();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync(failure, error);
        }
    }

    private async Task EditAsync()
    {
        var symbols = string.Concat(detail.Kanji.Select(kanji => kanji.Symbol));
        await DeckEditor.EditAsync(navigator, Theme, "Edit Deck", detail.Name, detail.Description, symbols, async (name, description, chosen) =>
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
    public static async Task<DeckDetail?> EditAsync(
        INavigator navigator,
        Theme theme,
        string heading,
        string name,
        string description,
        string symbols,
        Func<string, string, string, Task<DeckDetail>> save)
    {
        var nameBox = new TextBox { Header = "Name", Text = name };
        var descriptionBox = new TextBox { Header = "Description (optional)", Text = description };
        var kanjiBox = new TextBox
        {
            Header = "Kanji",
            Text = symbols,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 120,
            FontFamily = theme.CharacterFont,
            FontSize = 22,
            Language = "ja",
        };
        var note = Ui.Muted("Type or paste kanji. Only kanji are kept, each once. Progress with them is shared with every other deck.", theme, Ui.CaptionSize);
        var error = Ui.Text("", theme, Ui.CaptionSize, theme.Missed);
        error.Visibility = Visibility.Collapsed;

        var dialog = new ContentDialog
        {
            Title = heading,
            Content = Ui.Column(12, nameBox, descriptionBox, kanjiBox, note, error),
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = name.Trim().Length > 0,
            XamlRoot = navigator.XamlRoot,
            RequestedTheme = theme.ElementTheme,
        };

        nameBox.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = nameBox.Text.Trim().Length > 0;
        DeckDetail? saved = null;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            // The dialog stays open until the engine has saved the deck, and shows what went wrong if not.
            var deferral = args.GetDeferral();

            try
            {
                saved = await save(nameBox.Text.Trim(), descriptionBox.Text.Trim(), kanjiBox.Text);
            }
            catch (Exception failure)
            {
                error.Text = failure.Message;
                error.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
            finally
            {
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();

        return saved;
    }
}
