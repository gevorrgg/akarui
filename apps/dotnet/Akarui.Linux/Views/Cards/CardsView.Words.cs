using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>The saved toggle narrows the existing category. Words use a page, never one widget per dictionary entry.</summary>
public sealed partial class CardsView
{
    private readonly Gtk.ScrolledWindow wordScroller = Gtk.ScrolledWindow.New();
    private SegmentedChoice? strengthChoice;
    private int savedWidth;
    private bool openingWord;

    private void ShowFilters(BrowseState browse)
    {
        var picker = new SegmentedChoice("Show", browse.Filters, browse.Filter);
        strengthChoice = picker;
        picker.Changed += async value => await ChangeAsync(() => filter = value, browse.Filters, value);
        picker.Widget.AddCssClass("compact");

        var toggle = Gtk.ToggleButton.New();
        toggle.SetActive(savedOnly);
        toggle.SetIconName("akarui-book-symbolic");
        toggle.AddCssClass("saved-filter");
        toggle.SetTooltipText("Show Saved");
        toggle.OnToggled += async (_, _) =>
        {
            savedOnly = toggle.GetActive();
            await LoadOffsetAsync(0);
        };

        var frame = Ui.Row(0, toggle);
        frame.AddCssClass("segmented");
        frame.AddCssClass("compact");
        var filters = Ui.Row(8, picker.Widget, frame);
        filters.SetHalign(Gtk.Align.Center);
        choiceRow.Row.Append(filters);
        frame.Measure(Gtk.Orientation.Horizontal, -1, out _, out var width, out _, out _);
        savedWidth = width + 8;
        choiceRow.Fit();
    }

    private async Task LoadOffsetAsync(int start)
    {
        offset = start;
        if (await RequestBrowseAsync() is { } page)
        {
            ShowTiles(page, slide: null);
        }
    }

    /// <summary>Keep the underlying scroller in place when a detail closes or a saved row leaves.</summary>
    public async Task RefreshAsync()
    {
        var scroller = state?.IsWords == true ? wordScroller : grids[shownGridIndex].Scroller;
        var position = scroller.GetVadjustment()?.GetValue() ?? 0;
        if (await RequestBrowseAsync() is not { } page)
        {
            return;
        }

        ShowTiles(page, slide: null);
        var revision = browser.Revision;
        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            if (revision == browser.Revision)
            {
                scroller.GetVadjustment()?.SetValue(position);
            }
            return false;
        });
    }

    private void ShowWordPage(BrowseState page)
    {
        var column = Ui.Column(8);
        if (page.ResultCount == 0)
        {
            column.Append(Ui.Centered(Ui.Muted(page.EmptyText)));
        }
        else
        {
            if (WordList.Pager(page, offset, LoadOffsetAsync) is { } pager)
            {
                column.Append(pager);
            }

            column.Append(WordList.Create(page.Entries ?? [], App, Navigator, OpenWordAsync, () =>
            {
                if (savedOnly && state == page)
                {
                    _ = RefreshAsync();
                }
            }));
        }

        wordScroller.SetChild(column);
        wordScroller.GetVadjustment()?.SetValue(0);
        slides.SetVisibleChildName("words");
    }

    private async Task OpenWordAsync(CollectionEntry entry)
    {
        if (openingWord || browser.IsLoading)
        {
            return;
        }

        var revision = browser.Revision;
        openingWord = true;
        try
        {
            var word = await App.Engine.SendAsync<WordPresentation>("word.detail", new { id = entry.Mark.Id });
            if (revision == browser.Revision && Widget.GetMapped())
            {
                await new WordDetailDialog(App, Navigator).ShowAsync(word);
                if (revision == browser.Revision && Widget.GetMapped())
                {
                    await RefreshAsync();
                }
            }
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("This word could not be opened", error);
        }
        finally
        {
            openingWord = false;
        }
    }
}
