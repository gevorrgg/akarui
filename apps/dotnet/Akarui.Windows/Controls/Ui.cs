using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.Text;

namespace Akarui.Windows.Controls;

/// <summary>
/// Small builders for the elements every view uses, so that views read as a description of what is
/// on screen rather than as property assignments.
/// </summary>
public static class Ui
{
    public const double CaptionSize = 13;
    public const double BodySize = 15;
    public const double BodyLargeSize = 17;
    public const double TitleSize = 22;
    public const double HeadlineSize = 28;
    public const double DisplaySize = 40;

    // Text

    public static TextBlock Text(string text, Theme theme, double size = BodySize, Color? color = null)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = new SolidColorBrush(color ?? theme.Ink),
            TextWrapping = TextWrapping.Wrap,
            FontFamily = Theme.InterfaceFont,
        };
    }

    public static TextBlock Muted(string text, Theme theme, double size = BodySize)
    {
        return Text(text, theme, size, theme.Muted);
    }

    public static TextBlock Heading(string text, Theme theme, double size = TitleSize)
    {
        var heading = Text(text, theme, size);
        heading.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);

        return heading;
    }

    /// <summary>Japanese text in the character font the learner chose.</summary>
    public static TextBlock Japanese(string text, Theme theme, double size = BodyLargeSize, Color? color = null)
    {
        var block = Text(text, theme, size, color);
        block.FontFamily = theme.CharacterFont;
        block.Language = "ja";
        block.IsTextScaleFactorEnabled = false;

        return block;
    }

    // Buttons

    public static Button PrimaryButton(string label, RoutedEventHandler onClick)
    {
        var button = new Button
        {
            Content = label,
            Style = (Style)Application.Current.Resources["AccentButtonStyle"],
            Padding = new Thickness(22, 10, 22, 11),
            FontSize = BodySize,
            CornerRadius = new CornerRadius(Theme.ControlRadius),
        };

        button.Click += onClick;

        return button;
    }

    public static Button QuietButton(string label, RoutedEventHandler onClick)
    {
        var button = new Button
        {
            Content = label,
            Padding = new Thickness(18, 9, 18, 10),
            FontSize = BodySize,
            CornerRadius = new CornerRadius(Theme.ControlRadius),
        };

        button.Click += onClick;

        return button;
    }

    /// <summary>A button with a Segoe Fluent icon and a label.</summary>
    public static Button ToolButton(string glyph, string label, RoutedEventHandler onClick)
    {
        var content = Row(6, Icon(glyph, 14), new TextBlock { Text = label, FontSize = BodySize });
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(14, 8, 14, 9),
            CornerRadius = new CornerRadius(Theme.ControlRadius),
        };

        AutomationProperties.SetName(button, label);
        button.Click += onClick;

        return button;
    }

    /// <summary>A round icon-only button, named for screen readers and with a tooltip.</summary>
    public static Button IconButton(string glyph, string name, RoutedEventHandler onClick, double size = 40)
    {
        var button = new Button
        {
            Content = Icon(glyph, size * 0.4),
            Width = size,
            Height = size,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(size / 2),
        };

        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += onClick;

        return button;
    }

    /// <summary>A link-like button without a frame, for secondary actions.</summary>
    public static HyperlinkButton TextButton(string label, RoutedEventHandler onClick)
    {
        var button = new HyperlinkButton { Content = label, FontSize = BodySize, Padding = new Thickness(8, 4, 8, 4) };
        button.Click += onClick;

        return button;
    }

    public static FontIcon Icon(string glyph, double size)
    {
        return new FontIcon { Glyph = glyph, FontSize = size, FontFamily = Theme.SymbolFont };
    }

    // Layout

    public static StackPanel Column(double spacing, params UIElement[] children)
    {
        var column = new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
        AddAll(column, children);

        return column;
    }

    public static StackPanel Row(double spacing, params UIElement[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        AddAll(row, children);

        return row;
    }

    /// <summary>Children that wrap onto the next line when there is no room.</summary>
    public static WrapPanel WrappingRow(double spacing, IEnumerable<UIElement> children)
    {
        var panel = new WrapPanel { Spacing = spacing };

        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }

    private static void AddAll(Panel panel, UIElement[] children)
    {
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }
    }

    /// <summary>A thin line between sections, instead of boxes around them.</summary>
    public static Border Divider(Theme theme)
    {
        return new Border { Height = 1, Background = new SolidColorBrush(theme.Ghost), Margin = new Thickness(0, 4, 0, 4) };
    }

    /// <summary>A soft rounded area, used sparingly: for the card and for feedback.</summary>
    public static Border Surface(UIElement child, Color background, double radius = Theme.CardRadius, double padding = 24)
    {
        return new Border
        {
            Child = child,
            Background = new SolidColorBrush(background),
            CornerRadius = new CornerRadius(radius),
            Padding = new Thickness(padding),
        };
    }

    public static T Centered<T>(T element) where T : FrameworkElement
    {
        element.HorizontalAlignment = HorizontalAlignment.Center;

        return element;
    }

    public static T WithMargin<T>(T element, double left, double top, double right, double bottom) where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);

        return element;
    }

    public static T Named<T>(T element, string name) where T : UIElement
    {
        AutomationProperties.SetName(element, name);

        return element;
    }
}

/// <summary>Segoe Fluent Icons code points used in the app.</summary>
public static class Glyphs
{
    public const string Speaker = "\uE767";
    public const string Play = "\uE768";
    public const string Close = "\uE711";
    public const string Undo = "\uE7A7";
    public const string Clear = "\uE894";
    public const string Hint = "\uE82F";
    public const string Learn = "\uE7BE";
    public const string Progress = "\uE9D2";
    public const string Pencil = "\uED63";
    public const string Search = "\uE721";
    public const string Star = "\uE734";
    public const string StarFilled = "\uE735";
    public const string Back = "\uE72B";
    public const string Check = "\uE73E";
    public const string Sync = "\uE895";
    public const string Decks = "\uE8F1";
    public const string Reading = "\uE736";
    public const string Exercises = "\uE9D5";
    public const string Add = "\uE710";
    public const string Next = "\uE76C";
    public const string Previous = "\uE76B";
    public const string More = "\uE712";
    public const string Calendar = "\uE787";
    public const string TextSize = "\uE8E9";
    public const string Edit = "\uE70F";
    public const string Delete = "\uE74D";
    public const string Copy = "\uE8C8";
    public const string Options = "\uE713";
}
