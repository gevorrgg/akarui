using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views;

/// <summary>
/// The library's list of texts: searched when typing pauses, filled a page at a time as it is scrolled,
/// each row showing how much of the text's kanji the learner knows.
/// </summary>
public sealed partial class ReadingView
{
    private const int PageSize = 60;

    /// <summary>Each row's check mark for a finished text, by the text's uid.</summary>
    private readonly Dictionary<string, Gtk.Image> finishedMarks = [];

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
        knownLabels.Clear();
        finishedMarks.Clear();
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
                label.SetText(text.UniqueKanji == 0 ? "Kana only" : $"{Math.Round(share * 100, MidpointRounding.AwayFromZero)}% known");
                label.SetVisible(true);
            }
        }
    }

    /// <summary>Shows or hides each row's check mark, after a text was marked read or unread in the reader.</summary>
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
        var details = TextRowDetails(text);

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
        var known = Ui.Muted(text.IsHiraganaMode ? "Hiragana Only" : "", "caption-text");
        known.SetVisible(text.IsHiraganaMode);
        known.SetHalign(Gtk.Align.End);
        knownLabels[text.Id] = known;

        var side = Ui.Column(4, badge, known, FinishedMark(text.Uid));
        side.SetValign(Gtk.Align.Start);

        var content = Ui.Row(12, main, side);
        content.AddCssClass("reading-row");

        var row = Gtk.ListBoxRow.New();
        row.SetChild(content);
        row.SetActivatable(true);

        return row;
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
        if (!text.IsHiraganaMode) details.Add($"{text.Characters.ToString("N0", CultureInfo.InvariantCulture)} characters");

        return details;
    }

    /// <summary>The check mark of a finished text, remembered so it can follow changes made in the reader.</summary>
    private Gtk.Image FinishedMark(string uid)
    {
        var mark = Gtk.Image.NewFromIconName("emblem-ok-symbolic");
        mark.AddCssClass("tone-good");
        mark.SetTooltipText("You finished this text");
        mark.SetHalign(Gtk.Align.End);
        mark.SetVisible(Reading.Entry(uid)?.FinishedAt is not null);
        finishedMarks[uid] = mark;

        return mark;
    }
}
