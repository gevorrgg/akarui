using System.Globalization;
using Akarui.Shared;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>
/// The library's list of texts: searched when typing pauses, filled a page at a time as it is scrolled,
/// each row showing how much of the text's kanji the learner knows.
/// </summary>
public sealed partial class ReadingView
{
    private const int PageSize = 60;

    /// <summary>Each row's check mark for a finished text, by the text's uid.</summary>
    private readonly Dictionary<string, FontIcon> finishedMarks = [];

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
        if (shown.Count == 0 || shown[0].IsHiraganaMode || Reading.Library is null)
        {
            return;
        }

        var number = listNumber;
        var profiles = await Reading.Library.ProfilesAsync(shown.Select(text => text.Id).ToList(), withVocabulary: false);
        if (number != listNumber) return;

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

    /// <summary>Shows or hides each row's check mark, after a text was marked read or unread in the reader.</summary>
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
        var details = TextRowDetails(text);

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

        var known = ListRow.Detail(text.IsHiraganaMode ? "Hiragana Only" : "", Theme);
        known.Visibility = text.IsHiraganaMode ? Visibility.Visible : Visibility.Collapsed;
        known.HorizontalAlignment = HorizontalAlignment.Right;
        knownLabels[text.Id] = known;

        var side = Ui.Column(4, LevelBadge(text.Level, Theme), known, FinishedMark(text.Uid));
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
        button.Click += (_, _) => OpenText(text);

        return button;
    }

    /// <summary>The author, the category, the reading time and the length of a text.</summary>
    private List<string> TextRowDetails(ReadingTextSummary text)
    {
        var details = new List<string>();
        if (!text.IsHiraganaMode) details.Add(text.Author);

        if (Reading.CategoryName(text.PrimaryCategory) is string category)
        {
            details.Add(category);
        }

        details.Add($"{text.ReadingMinutes} min");
        if (!text.IsHiraganaMode) details.Add($"{text.Characters.ToString("N0", CultureInfo.CurrentCulture)} characters");

        return details;
    }

    /// <summary>The check mark of a finished text, remembered so it can follow changes made in the reader.</summary>
    private FontIcon FinishedMark(string uid)
    {
        var mark = Ui.Icon(Glyphs.Check, 14);
        mark.Foreground = new SolidColorBrush(Theme.Good);
        mark.HorizontalAlignment = HorizontalAlignment.Right;
        ToolTipService.SetToolTip(mark, "You finished this text");
        mark.Visibility = Reading.Entry(uid)?.FinishedAt is not null ? Visibility.Visible : Visibility.Collapsed;
        finishedMarks[uid] = mark;

        return mark;
    }
}
