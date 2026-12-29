using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Controls;

/// <summary>
/// Pages inside a page, as on the Mac: a library and what opens from it. Each has a header with a back
/// button (on all but the first), a title and actions on the right; Back, Alt+Left and the mouse's back
/// button return.
/// </summary>
public sealed class PageStack
{
    private readonly Grid host = new();
    private readonly List<(UIElement Page, Action? Left)> pages = [];
    private readonly Theme theme;

    public PageStack(Theme theme)
    {
        this.theme = theme;
        host.PointerPressed += (_, args) =>
        {
            if (args.GetCurrentPoint(host).Properties.IsXButton1Pressed && CanGoBack)
            {
                Pop();
                args.Handled = true;
            }
        };
    }

    public Grid Host => host;

    public bool CanGoBack => pages.Count > 1;

    /// <summary>Raised after a page was left by going back.</summary>
    public event Action? Popped;

    /// <summary>A page with its header: back (when there is a page to go back to), title and actions.</summary>
    public FrameworkElement CreatePage(string title, UIElement content, IEnumerable<UIElement>? actions = null, bool showsBack = true, SearchField? search = null)
    {
        if (!showsBack)
        {
            return WithHeader(PageHeader.Create(title, theme, actions, search), content);
        }

        return WithHeader(CreateDetailHeader(title, actions), content);
    }

    private Grid CreateDetailHeader(string title, IEnumerable<UIElement>? actions)
    {
        var header = new Grid { ColumnSpacing = 8, Padding = new Thickness(16, 8, 16, 4), MinHeight = 52 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var back = Ui.IconButton(Glyphs.Back, "Back", (_, _) => Pop(), 36);
        back.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        back.BorderThickness = new Thickness(0);
        header.Children.Add(back);

        var heading = Ui.Text(title, theme, Ui.BodyLargeSize);
        heading.FontWeight = FontWeights.SemiBold;
        heading.TextWrapping = TextWrapping.NoWrap;
        heading.TextTrimming = TextTrimming.CharacterEllipsis;
        heading.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        Grid.SetColumn(heading, 1);
        header.Children.Add(heading);

        var actionRow = Ui.Row(4);
        actionRow.VerticalAlignment = VerticalAlignment.Center;

        foreach (var action in actions ?? [])
        {
            actionRow.Children.Add(action);
        }

        Grid.SetColumn(actionRow, 2);
        header.Children.Add(actionRow);
        KeepClearOfMenuButton(header);

        return header;
    }

    internal static Grid WithHeader(Grid header, UIElement content)
    {
        var page = new Grid();
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.Children.Add(header);

        if (content is FrameworkElement element)
        {
            Grid.SetRow(element, 1);
        }

        page.Children.Add(content);

        return page;
    }

    /// <summary>In a narrow window the menu is only a button that lies over the page's top left corner.</summary>
    private static void KeepClearOfMenuButton(Grid header)
    {
        const double MenuButtonWidth = 48;
        var usualPadding = header.Padding;
        var paddingBesideButton = new Thickness(MenuButtonWidth + 8, usualPadding.Top, usualPadding.Right, usualPadding.Bottom);

        header.SizeChanged += (_, _) => header.DispatcherQueue.TryEnqueue(() =>
        {
            var isMenuOnlyButton = FindPageMenu(header) is { DisplayMode: NavigationViewDisplayMode.Minimal };
            header.Padding = isMenuOnlyButton ? paddingBesideButton : usualPadding;
        });
    }

    internal static NavigationView? FindPageMenu(DependencyObject element)
    {
        var ancestor = VisualTreeHelper.GetParent(element);

        while (ancestor is not null and not NavigationView)
        {
            ancestor = VisualTreeHelper.GetParent(ancestor);
        }

        return ancestor as NavigationView;
    }

    /// <summary>The first page, shown at once.</summary>
    public void SetRoot(UIElement page)
    {
        pages.Clear();
        pages.Add((page, null));
        host.Children.Clear();
        host.Children.Add(page);
    }

    /// <summary>A page that opens from the current one, sliding in from the right.</summary>
    public void Push(UIElement page, Action? left = null)
    {
        pages.Add((page, left));
        Motion.SlideTo(host, page, SlideDirection.FromRight, theme.UsesAnimations);
    }

    public void Pop()
    {
        if (!CanGoBack)
        {
            return;
        }

        var (_, left) = pages[^1];
        pages.RemoveAt(pages.Count - 1);
        Motion.SlideTo(host, pages[^1].Page, SlideDirection.FromLeft, theme.UsesAnimations);
        left?.Invoke();
        Popped?.Invoke();
    }

    internal static bool IsBack(KeyRoutedEventArgs args)
    {
        var isAltDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(global::Windows.System.VirtualKey.Menu).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);
        return (isAltDown && args.Key == global::Windows.System.VirtualKey.Left) || args.Key == global::Windows.System.VirtualKey.GoBack || args.Key == global::Windows.System.VirtualKey.Escape;
    }

    /// <summary>Alt+Left and Esc go back; true when the key was used.</summary>
    public bool HandleKey(KeyRoutedEventArgs args)
    {
        if (IsBack(args) && CanGoBack)
        {
            Pop();
            args.Handled = true;

            return true;
        }

        return false;
    }
}

/// <summary>Rows in a rounded box with lines between them, like the cards of Windows Settings.</summary>
public static class ListGroup
{
    public static StackPanel Create(string title, IEnumerable<UIElement> rows, Theme theme)
    {
        var column = Ui.Column(8);

        if (title.Length > 0)
        {
            column.Children.Add(Heading(title, theme));
        }

        column.Children.Add(Box(rows, theme));

        return column;
    }

    /// <summary>The title over a group of rows.</summary>
    public static TextBlock Heading(string title, Theme theme)
    {
        var heading = Ui.Text(title, theme, Ui.BodySize);
        heading.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);

        return heading;
    }

    public static Border Box(IEnumerable<UIElement> rows, Theme theme)
    {
        var stack = new StackPanel();
        var isFirst = true;

        foreach (var row in rows)
        {
            if (!isFirst)
            {
                stack.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(theme.Ghost) });
            }

            stack.Children.Add(row);
            isFirst = false;
        }

        return new Border
        {
            Child = stack,
            Background = new SolidColorBrush(theme.Surface),
            BorderBrush = new SolidColorBrush(theme.Ghost),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
        };
    }
}

/// <summary>
/// A row that opens something: what it starts with (a few kanji), a title with a line below it, things
/// at the end and a chevron. It answers a click and Enter; a page may let it be held for a look (see PeekLayer).
/// </summary>
public static class ListRow
{
    public static Button Create(
        Theme theme,
        string title,
        string subtitle,
        UIElement? prefix,
        IEnumerable<UIElement> suffixes,
        Action open,
        Func<Button, bool>? shouldOpen = null,
        bool showsChevron = true,
        bool wrapText = false,
        int subtitleLines = 0)
    {
        var grid = new Grid { ColumnSpacing = 14, MinHeight = 56 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        if (prefix is FrameworkElement prefixElement)
        {
            prefixElement.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(prefixElement);
        }

        var titleBlock = Ui.Text(title, theme, Ui.BodySize);
        if (!wrapText)
        {
            titleBlock.TextWrapping = TextWrapping.NoWrap;
            titleBlock.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        var text = Ui.Column(2, titleBlock);

        if (subtitle.Length > 0)
        {
            var subtitleBlock = Ui.Muted(subtitle, theme, Ui.CaptionSize);
            if (!wrapText || subtitleLines > 0)
            {
                subtitleBlock.MaxLines = subtitleLines > 0 ? subtitleLines : 2;
                subtitleBlock.TextTrimming = TextTrimming.CharacterEllipsis;
            }
            text.Children.Add(subtitleBlock);
        }

        text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var end = Ui.Row(10);
        end.VerticalAlignment = VerticalAlignment.Center;

        foreach (var suffix in suffixes)
        {
            end.Children.Add(suffix);
        }

        if (showsChevron)
        {
            var chevron = Ui.Icon(Glyphs.Next, 12);
            chevron.Foreground = new SolidColorBrush(theme.Muted);
            end.Children.Add(chevron);
        }

        Grid.SetColumn(end, 2);
        grid.Children.Add(end);

        var button = new Button
        {
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(16, 8, 16, 8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
        };

        AutomationProperties.SetName(button, subtitle.Length > 0 ? $"{title}, {subtitle}" : title);
        // A row held for a look at it opens nothing when it is let go.
        button.Click += (_, _) =>
        {
            if (shouldOpen?.Invoke(button) ?? true)
            {
                open();
            }
        };

        return button;
    }

    /// <summary>A short muted text at the end of a row, kept on one line.</summary>
    public static TextBlock Detail(string text, Theme theme)
    {
        var block = Ui.Muted(text, theme, Ui.CaptionSize);
        block.TextWrapping = TextWrapping.NoWrap;
        block.VerticalAlignment = VerticalAlignment.Center;

        return block;
    }
}

/// <summary>Pill-shaped toggles for one choice among a few, like the Mac's level chips.</summary>
public sealed class ChipChoice
{
    private readonly List<ToggleButton> chips = [];
    private bool isUpdating;

    public ChipChoice(IEnumerable<(string Value, string Label)> choices, string chosen, Theme theme, string name)
    {
        Panel = new WrapPanel { Spacing = 8 };
        AutomationProperties.SetName(Panel, name);

        foreach (var (value, label) in choices)
        {
            var chip = new ToggleButton
            {
                Content = label,
                Tag = value,
                IsChecked = value == chosen,
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(14, 5, 14, 6),
                FontSize = Ui.CaptionSize + 1,
            };

            chip.Click += (_, _) => Choose(value);
            chips.Add(chip);
            Panel.Children.Add(chip);
        }

        Value = chosen;
        _ = theme;
    }

    public WrapPanel Panel { get; }

    public string Value { get; private set; }

    public event Action<string>? Changed;

    private void Choose(string value)
    {
        if (isUpdating)
        {
            return;
        }

        isUpdating = true;

        foreach (var chip in chips)
        {
            chip.IsChecked = (string)chip.Tag == value;
        }

        isUpdating = false;
        var hasChanged = value != Value;
        Value = value;

        if (hasChanged)
        {
            Changed?.Invoke(value);
        }
    }
}
