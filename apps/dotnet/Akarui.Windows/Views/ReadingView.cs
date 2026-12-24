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
/// word or kanji. A text opens in the reader, and Back returns here as it was.
/// </summary>
public sealed class ReadingView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const int PageSize = 60;

    private readonly Grid libraryHost = new();
    private readonly TextBox searchBox = new() { PlaceholderText = "Search: titles, authors, words, kanji", MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel quickPanelHost = Ui.Column(0);
    private readonly StackPanel continueHost = Ui.Column(0);
    private readonly StackPanel textRows = new();
    private readonly Dictionary<int, TextBlock> knownLabels = [];
    private readonly Dictionary<string, FontIcon> finishedMarks = [];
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
            (UIElement)ListRow.Create(Theme, entry.Title, "", null, [ListRow.Detail(RelativeTime(entry.LastOpenedAt), Theme)], () => OpenText(entry.Uid)));

        continueHost.Children.Add(ListGroup.Create("Continue Reading", rows, Theme));
        continueHost.Margin = new Thickness(0, 0, 0, 10);
        continueHost.Visibility = Visibility.Visible;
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
            _ => time.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture),
        };
    }

    // The list

    /// <summary>Searches when typing pauses, not on every key.</summary>
    private void SearchSoon(string query)
    {
        searchDelay?.Cancel();
        var delay = new CancellationTokenSource();
        searchDelay = delay;
        _ = SearchAfterPauseAsync(query, delay.Token);
    }

    private async Task SearchAfterPauseAsync(string query, CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(300, cancellation);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (Reading.Library is null)
        {
            return;
        }

        filter = filter with { Search = query };
        var isSearching = query.Length > 0;
        quickPanelHost.Visibility = isSearching ? Visibility.Collapsed : Visibility.Visible;
        ShowContinueReading();
        libraryTitle.Text = isSearching ? "Search Results" : "Library";
        await ReloadListAsync();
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
        moreRing.IsActive = true;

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
                moreRing.IsActive = false;
            }
        }

        if (number != listNumber)
        {
            return;
        }

        texts.Clear();
        knownLabels.Clear();
        finishedMarks.Clear();
        textRows.Children.Clear();
        total = page.Total;
        totalText.Text = total == 1 ? "1 text" : $"{total.ToString("N0", CultureInfo.CurrentCulture)} texts";
        AddRows(page.Texts);

        emptyText.Text = filter.Search.Length > 0
            ? "No texts found. Searched in titles and authors, and in the words and kanji of every text."
            : "No texts here. Try another level or category.";
        emptyText.Visibility = texts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        listBox.Visibility = texts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        await MeasureAsync(page.Texts);
    }

    private void AddRows(IReadOnlyList<ReadingTextSummary> added)
    {
        foreach (var text in added)
        {
            if (texts.Count > 0)
            {
                textRows.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Theme.Ghost) });
            }

            texts.Add(text);
            textRows.Children.Add(CreateTextRow(text));
        }
    }

    /// <summary>More texts as the list nears its end.</summary>
    private void LoadMoreIfNearEnd()
    {
        if (scroller is null || isLoading || texts.Count >= total || Reading.Library is null)
        {
            return;
        }

        var isNearEnd = scroller.VerticalOffset + scroller.ViewportHeight > scroller.ExtentHeight - 900;

        if (isNearEnd)
        {
            _ = LoadMoreAsync();
        }
    }

    private async Task LoadMoreAsync()
    {
        var number = listNumber;
        isLoading = true;
        moreRing.IsActive = true;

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
                moreRing.IsActive = false;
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
                label.Text = text.UniqueKanji == 0 ? "Kana only" : $"{Math.Round(share * 100, MidpointRounding.AwayFromZero)}% known";
                label.Visibility = Visibility.Visible;
            }
        }
    }

    private void RefreshFinishedMarks()
    {
        foreach (var (uid, mark) in finishedMarks)
        {
            mark.Visibility = Reading.Entry(uid)?.FinishedAt is not null ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>One text in the library: title, author, level, reading time, category, and how much of it the learner can read.</summary>
    private Button CreateTextRow(ReadingTextSummary text)
    {
        var details = new List<string> { text.Author };

        if (Reading.CategoryName(text.PrimaryCategory) is string category)
        {
            details.Add(category);
        }

        details.Add($"{text.ReadingMinutes} min");
        details.Add($"{text.Characters.ToString("N0", CultureInfo.CurrentCulture)} characters");

        var title = Ui.Japanese(text.Title, Theme, 18);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var titleRow = Ui.Row(8, title);

        if (text.TitleEnglish is string english)
        {
            var englishText = Ui.Muted(english, Theme);
            englishText.TextWrapping = TextWrapping.NoWrap;
            englishText.TextTrimming = TextTrimming.CharacterEllipsis;
            englishText.VerticalAlignment = VerticalAlignment.Bottom;
            titleRow.Children.Add(englishText);
        }

        var detailText = Ui.Muted(string.Join(" · ", details), Theme, Ui.CaptionSize);
        detailText.TextWrapping = TextWrapping.NoWrap;
        detailText.TextTrimming = TextTrimming.CharacterEllipsis;

        var excerpt = Ui.Japanese(text.Excerpt, Theme, 13, Theme.Muted);
        excerpt.TextWrapping = TextWrapping.NoWrap;
        excerpt.TextTrimming = TextTrimming.CharacterEllipsis;

        var main = Ui.Column(3, titleRow, detailText, excerpt);

        var known = ListRow.Detail("", Theme);
        known.Visibility = Visibility.Collapsed;
        known.HorizontalAlignment = HorizontalAlignment.Right;
        knownLabels[text.Id] = known;

        var finished = Ui.Icon(Glyphs.Check, 14);
        finished.Foreground = new SolidColorBrush(Theme.Good);
        finished.HorizontalAlignment = HorizontalAlignment.Right;
        ToolTipService.SetToolTip(finished, "You finished this text");
        finished.Visibility = Reading.Entry(text.Uid)?.FinishedAt is not null ? Visibility.Visible : Visibility.Collapsed;
        finishedMarks[text.Uid] = finished;

        var side = Ui.Column(4, LevelBadge(text.Level, Theme), known, finished);
        side.VerticalAlignment = VerticalAlignment.Top;

        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(main);
        Grid.SetColumn(side, 1);
        grid.Children.Add(side);

        var button = new Button
        {
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(18, 12, 18, 12),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
        };

        AutomationProperties.SetName(button, $"{text.Title}, {text.Level.Label()}, {string.Join(", ", details)}");
        button.Click += (_, _) => OpenText(text.Uid);

        return button;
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
