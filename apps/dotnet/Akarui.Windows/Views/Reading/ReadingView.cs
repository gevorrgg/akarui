using System.Globalization;
using Akarui.Shared;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views.Reading;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// Reading, as on the Mac. Quick Reading at the top: Find a Text chooses the best text of the library
/// for the learner now, with topic, difficulty, length and script as optional settings. Below it, what
/// was read lately, and the whole library with its filters; the search finds texts by title, author,
/// word or kanji. A text opens in the reader, and Back returns here as it was. The list of texts, with
/// its search and paging, is in ReadingView.TextList.cs.
/// </summary>
public sealed partial class ReadingView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Grid libraryHost = new();
    private readonly TextBox searchBox = new() { PlaceholderText = "Search: titles, authors, words, kanji", MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel quickPanelHost = Ui.Column(0);
    private readonly StackPanel continueHost = Ui.Column(0);
    private readonly StackPanel textRows = new();
    private readonly Dictionary<int, TextBlock> knownLabels = [];
    private readonly List<ReadingTextSummary> texts = [];
    private TextBlock libraryTitle = null!;
    private TextBlock totalText = null!;
    private TextBlock emptyText = null!;
    private ProgressRing moreRing = null!;
    private Border listBox = null!;
    private PageStack? stack;
    private ScrollViewer? scroller;
    private ReadingFilter filter = new();
    private int total;
    private bool isLoading;
    private int listNumber;
    private CancellationTokenSource? searchDelay;
    private ReaderPage? reader;

    private ReadingState Reading => App.Reading;
    private ReadingPreferences Choices => App.Preferences.Reading;

    public override async Task LoadAsync()
    {
        stack = new PageStack(Theme);
        stack.Popped += () =>
        {
            reader?.Leave();
            reader = null;
            ShowContinueReading();
            RefreshFinishedMarks();
        };

        libraryHost.Children.Add(CreatePreparingMessage());
        stack.SetRoot(stack.CreatePage("Reading", libraryHost, showsBack: false));
        Content = stack.Host;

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

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        if (stack?.HandleKey(args) == true)
        {
            return;
        }

        if (reader is not null)
        {
            reader.HandleKey(args);

            return;
        }

        var isControlDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (isControlDown && args.Key == VirtualKey.F && Reading.Library is not null)
        {
            searchBox.Focus(FocusState.Keyboard);
            args.Handled = true;
        }
    }

    private UIElement CreatePreparingMessage()
    {
        var ring = new ProgressRing { IsActive = true, Width = 32, Height = 32 };
        var column = Ui.Column(12, ring, Ui.Centered(Ui.Muted("Preparing the reading library…", Theme)));
        column.VerticalAlignment = VerticalAlignment.Center;
        column.HorizontalAlignment = HorizontalAlignment.Center;

        return column;
    }

    private void ShowProblem()
    {
        var column = Ui.Column(8, Ui.Centered(Ui.Heading("The Reading Library Is Missing", Theme)), Ui.Centered(Ui.Muted(Reading.Problem ?? "", Theme)));
        column.VerticalAlignment = VerticalAlignment.Center;
        column.Padding = new Thickness(24);
        libraryHost.Children.Clear();
        libraryHost.Children.Add(column);
    }

    // The page

    private void ShowLibrary()
    {
        quickPanelHost.Children.Add(new QuickReadingPanel(App, Reading, OpenText).Element);
        quickPanelHost.Margin = new Thickness(0, 0, 0, 10);
        ShowContinueReading();

        libraryTitle = Ui.Heading("Library", Theme, Ui.HeadlineSize);
        totalText = Ui.Muted("", Theme);
        totalText.VerticalAlignment = VerticalAlignment.Bottom;
        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleRow.Children.Add(libraryTitle);
        Grid.SetColumn(totalText, 1);
        titleRow.Children.Add(totalText);

        listBox = ListGroup.Box([textRows], Theme);
        emptyText = Ui.Centered(Ui.Muted("", Theme));
        emptyText.TextAlignment = TextAlignment.Center;
        emptyText.Margin = new Thickness(0, 32, 0, 32);
        emptyText.Visibility = Visibility.Collapsed;
        moreRing = Ui.Centered(new ProgressRing { IsActive = false, Width = 24, Height = 24, Margin = new Thickness(0, 12, 0, 0) });

        var note = Ui.Muted("Levels are AKARUI's estimates from the kanji, words, grammar and sentence length of each text, not official JLPT classifications.", Theme, Ui.CaptionSize);
        var column = Ui.Column(14, quickPanelHost, continueHost, titleRow, CreateLevelChips(), CreateFilterMenus(), note, listBox, emptyText, moreRing);

        scroller = CreatePage(column, 820);
        scroller.ViewChanged += (_, _) => LoadMoreIfNearEnd();

        AutomationProperties.SetName(searchBox, "Search Texts");
        searchBox.TextChanged += (_, _) => SearchSoon(searchBox.Text.Trim());
        var searchRow = CreateCenteredColumns(Ui.WithMargin(new Border { Child = searchBox }, 24, 4, 24, 0), 820);

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(searchRow);
        Grid.SetRow(scroller, 1);
        layout.Children.Add(scroller);

        libraryHost.Children.Clear();
        libraryHost.Children.Add(layout);
    }

    private UIElement CreateLevelChips()
    {
        var levels = new List<(string, string)> { ("-1", "All") };
        levels.AddRange(ReadingLevels.All.Select(level => (level.Raw().ToString(CultureInfo.InvariantCulture), level.Label())));
        var chips = new ChipChoice(levels, (filter.Level?.Raw() ?? -1).ToString(CultureInfo.InvariantCulture), Theme, "Level");
        chips.Changed += value =>
        {
            var raw = int.Parse(value, CultureInfo.InvariantCulture);
            filter = filter with { Level = ReadingLevels.FromRaw(raw) };
            App.SavePreferences(App.Preferences with { Reading = Choices with { Level = raw } });
            _ = ReloadListAsync();
        };

        return chips.Panel;
    }

    private UIElement CreateFilterMenus()
    {
        var categories = Reading.Categories;
        var categoryLabels = new[] { "All Categories" }.Concat(categories.Select(category => $"{category.Name} ({category.TextCount})")).ToArray();
        var categoryMenu = QuickReadingPanel.Menu(categoryLabels, categories.ToList().FindIndex(category => category.Id == filter.Category) + 1, "Category", index =>
        {
            var id = index > 0 && index <= categories.Count ? categories[index - 1].Id : null;
            filter = filter with { Category = id };
            App.SavePreferences(App.Preferences with { Reading = Choices with { Category = id ?? "" } });
            _ = ReloadListAsync();
        });

        var scripts = Enum.GetValues<ReadingScript>();
        var scriptMenu = QuickReadingPanel.Menu(scripts.Select(script => script.Label()).ToArray(), Array.IndexOf(scripts, filter.Script), "Script", index =>
        {
            var script = scripts[index];
            filter = filter with { Script = script };
            App.SavePreferences(App.Preferences with { Reading = Choices with { Script = script.Raw() } });
            _ = ReloadListAsync();
        });

        return Ui.WrappingRow(8, [categoryMenu, scriptMenu]);
    }

    /// <summary>The texts opened lately and not yet finished, to go back to.</summary>
    private void ShowContinueReading()
    {
        continueHost.Children.Clear();
        var unfinished = Reading.Recent.Where(entry => entry.FinishedAt is null).Take(4).ToList();
        var isSearching = filter.Search.Length > 0;

        if (unfinished.Count == 0 || Reading.Library is null || isSearching)
        {
            continueHost.Visibility = Visibility.Collapsed;

            return;
        }

        var rows = unfinished.Select(entry =>
            (UIElement)ListRow.Create(Theme, entry.Title, "", null, [ListRow.Detail(TimeAgo.Describe(entry.LastOpenedAt, DateTimeOffset.Now, CultureInfo.CurrentCulture), Theme)], () => OpenText(entry.Uid)));

        continueHost.Children.Add(ListGroup.Create("Continue Reading", rows, Theme));
        continueHost.Margin = new Thickness(0, 0, 0, 10);
        continueHost.Visibility = Visibility.Visible;
    }

    /// <summary>The estimated level of a text, in a small rounded label.</summary>
    public static Border LevelBadge(ReadingLevel level, Theme theme)
    {
        var label = new TextBlock
        {
            Text = level.Label(),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(theme.Accent),
        };

        return new Border
        {
            Child = label,
            Background = new SolidColorBrush(theme.AccentSoft),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 2, 9, 3),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
    }

    // Opening a text

    private void OpenText(string uid)
    {
        if (reader is not null || stack is null)
        {
            return;
        }

        reader = new ReaderPage(App, Navigator, stack, uid);
        stack.Push(reader.Element);
        _ = reader.LoadAsync();
    }
}
