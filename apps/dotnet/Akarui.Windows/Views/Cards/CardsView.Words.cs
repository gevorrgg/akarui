using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>The saved toggle narrows the existing category. Words use a page, never one widget per dictionary entry.</summary>
public sealed partial class CardsView
{
    private readonly ScrollViewer wordScroller = new()
    {
        Visibility = Visibility.Collapsed,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };
    private SegmentedChoice? filters;
    private Border? savedFrame;
    private bool openingWord;

    private void ShowFilters(BrowseState browse)
    {
        filters = new SegmentedChoice("Show", browse.Filters, browse.Filter, Theme, compact: true);
        filters.Changed += async value => await ChangeAsync(() => filter = value, browse.Filters, value);
        var toggle = new ToggleButton
        {
            IsChecked = savedOnly,
            Content = Ui.Icon(Glyphs.Reading, 17),
            CornerRadius = new CornerRadius(Theme.ControlRadius),
            Padding = new Thickness(8, 0, 8, 0),
            MinWidth = 0,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        AutomationProperties.SetName(toggle, "Show Saved");
        ToolTipService.SetToolTip(toggle, "Show Saved");
        toggle.Resources["ToggleButtonBackgroundChecked"] = Theme.Brush(Theme.AccentFill);
        toggle.Resources["ToggleButtonForegroundChecked"] = Theme.OnAccentBrush;
        toggle.Click += async (_, _) =>
        {
            savedOnly = toggle.IsChecked == true;
            await LoadOffsetAsync(0);
        };

        var frame = new Border
        {
            Child = toggle,
            CornerRadius = new CornerRadius(Theme.ControlRadius + 3),
            Padding = new Thickness(3),
            Background = Theme.AccentSoftBrush,
        };
        filters.SizeChanged += (_, args) => frame.Height = args.NewSize.Height;
        frame.VerticalAlignment = VerticalAlignment.Center;
        savedFrame = frame;
        // Wrap the level picker separately; never orphan the books button on a third line.
        choiceRow.Children.Add(Ui.Row(choiceRow.Spacing, filters, frame));
    }

    private void FitFilters(double width)
    {
        levelChoice?.Fit(width);
        if (savedFrame is not null)
        {
            savedFrame.Measure(new global::Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            filters?.Fit(width - savedFrame.DesiredSize.Width - choiceRow.Spacing);
        }
    }

    private async Task LoadOffsetAsync(int start)
    {
        offset = start;
        if (await RequestBrowseAsync() is { } page)
        {
            ShowTiles(page, slide: null);
        }
    }

    private void ShowWordPage(BrowseState page, double position = 0)
    {
        var column = Ui.Column(8);
        if (page.ResultCount == 0)
        {
            column.Children.Add(Ui.Centered(Ui.Muted(page.EmptyText, Theme)));
        }
        else
        {
            if (WordList.Pager(page, offset, LoadOffsetAsync, Theme) is { } pager)
            {
                column.Children.Add(pager);
            }

            column.Children.Add(WordList.Create(page.Entries ?? [], App, Navigator, OpenWordAsync, () =>
            {
                if (savedOnly && state == page)
                {
                    _ = RefreshAsync();
                }
            }));
        }

        tiles.Visibility = kana.Visibility = Visibility.Collapsed;
        wordScroller.Content = column;
        wordScroller.Visibility = Visibility.Visible;
        ScrollTo(wordScroller, position);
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
            if (revision == browser.Revision && IsLoaded)
            {
                await new WordDetailDialog(App, Navigator).ShowAsync(word);
                if (revision == browser.Revision && IsLoaded)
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
