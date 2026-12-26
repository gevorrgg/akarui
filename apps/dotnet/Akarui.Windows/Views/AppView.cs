using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Akarui.Windows.Views;

/// <summary>
/// A page of the app. It is built in code from what the engine returns, and rebuilt when the
/// learner changes the appearance.
/// </summary>
public abstract class AppView : UserControl
{
    protected AppView(AppState app, INavigator navigator)
    {
        App = app;
        Navigator = navigator;
    }

    protected AppState App { get; }
    protected INavigator Navigator { get; }
    protected Theme Theme => App.Theme;

    /// <summary>Asks the engine for what to show and shows it.</summary>
    public abstract Task LoadAsync();

    /// <summary>Brings the page up to date where it is: without an animation, and scrolled to the same place.</summary>
    public virtual async Task RefreshAsync()
    {
        var placeInPage = PageScroller?.VerticalOffset ?? 0;
        await LoadAsync();

        if (PageScroller is ScrollViewer page)
        {
            ScrollTo(page, placeInPage);
        }
    }

    /// <summary>Simple pages may have a fixed header above their scroller.</summary>
    private ScrollViewer? PageScroller => Content as ScrollViewer ?? (Content as Grid)?.Children.OfType<ScrollViewer>().FirstOrDefault();

    /// <summary>Scrolls a page that was only just put on screen, before it is drawn for the first time.</summary>
    public static void ScrollTo(ScrollViewer page, double place)
    {
        page.UpdateLayout();
        page.ChangeView(null, place, null, disableAnimation: true);
    }

    /// <summary>Called before another page takes this one's place.</summary>
    public virtual void Leave()
    {
    }

    public virtual void HandleKey(KeyRoutedEventArgs args)
    {
    }

    /// <summary>The same scrolling page, for parts of pages that are not views themselves.</summary>
    public static ScrollViewer CreateScrollingPage(UIElement content, double maximumWidth = 760) => CreatePage(content, maximumWidth);

    /// <summary>A scrolling page with the content centred at a readable width.</summary>
    protected static ScrollViewer CreatePage(UIElement content, double maximumWidth = 760)
    {
        var centered = new Border { Child = content, Padding = new Thickness(24, 24, 24, 48) };
        var columns = CreateCenteredColumns(centered, maximumWidth);

        var page = new ScrollViewer
        {
            Content = columns,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            // Scrolls with wheel, touch and keyboard, without a visible scroll bar.
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        };

        return page;
    }

    /// <summary>Puts the element in a middle column that grows up to the maximum width.</summary>
    public static Grid CreateCenteredColumns(FrameworkElement element, double maximumWidth)
    {
        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1000, GridUnitType.Star), MaxWidth = maximumWidth });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(element, 1);
        columns.Children.Add(element);

        return columns;
    }

    /// <summary>Whether the learner is typing in a box, where letter and number keys belong to the box.</summary>
    protected static bool IsTypingInTextBox(KeyRoutedEventArgs args)
    {
        return args.OriginalSource is TextBox or PasswordBox or AutoSuggestBox;
    }

    /// <summary>
    /// Whether Enter belongs to the focused control: a text box, a navigation item, or a button
    /// other than the page's main one.
    /// </summary>
    protected static bool IsEnterForFocusedControl(KeyRoutedEventArgs args, Control? mainButton)
    {
        var isOtherButton = args.OriginalSource is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase button && button != mainButton;
        var isNavigationItem = args.OriginalSource is NavigationViewItem;

        return IsTypingInTextBox(args) || isOtherButton || isNavigationItem;
    }
}
