using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.System;

namespace Akarui.Windows.Controls;

/// <summary>
/// The two sides always get the same space. Search changes its column span, not its parent,
/// so resizing through the inline breakpoint keeps the active text box and its selection.
/// </summary>
internal static class PageHeader
{
    private const double ControlSize = 36;
    private const double Gap = 8;
    private const double MinimumSearchWidth = 144;

    public static Grid Create(string title, Theme theme, IEnumerable<UIElement>? actions = null,
        SearchField? search = null, Button? leading = null, string? leadingIcon = null)
    {
        var header = new Grid { Padding = new Thickness(16, 8, 16, 4), MinHeight = 52, ColumnSpacing = Gap };
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = Ui.Heading(title, theme, Ui.BodyLargeSize);
        heading.VerticalAlignment = VerticalAlignment.Center;
        heading.TextWrapping = TextWrapping.NoWrap;
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        Grid.SetColumn(heading, 1);
        header.Children.Add(heading);
        var trailing = Ui.Row(4);
        trailing.HorizontalAlignment = HorizontalAlignment.Right;
        trailing.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(trailing, 2);
        header.Children.Add(trailing);

        foreach (var action in actions ?? [])
        {
            trailing.Children.Add(action);
        }

        var caption = leading?.Content as FrameworkElement;
        var icon = leadingIcon is null ? null : Ui.Icon(leadingIcon, 15);
        if (leading is not null)
        {
            leading.HorizontalAlignment = HorizontalAlignment.Left;
            header.Children.Add(leading);
        }

        if (search is not null)
        {
            AttachSearch(header, trailing, search, title, theme);
        }

        void Fit()
        {
            if (header.ActualWidth <= header.Padding.Left + header.Padding.Right)
            {
                return;
            }

            var side = (header.ActualWidth - header.Padding.Left - header.Padding.Right - heading.ActualWidth) / 2 - Gap;
            if (leading is not null)
            {
                var menu = PageStack.FindPageMenu(header) is { DisplayMode: NavigationViewDisplayMode.Minimal };
                leading.Margin = new Thickness(menu ? 40 : 0, 0, 0, 0);
                if (caption is not null && icon is not null)
                {
                    caption.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    var compact = caption.DesiredSize.Width + 28 + leading.Margin.Left > side;
                    leading.Padding = compact ? new Thickness(0) : new Thickness(12, 0, 12, 0);
                    leading.Width = compact ? ControlSize : double.NaN;
                    leading.Content = compact ? icon : caption;
                }
            }

            if (search is not null && search.Visibility == Visibility.Visible)
            {
                var available = side - trailing.ActualWidth - Gap;
                var below = available < MinimumSearchWidth;
                Grid.SetRow(search, below ? 1 : 0);
                Grid.SetColumn(search, below ? 0 : 2);
                Grid.SetColumnSpan(search, below ? 3 : 1);
                search.Margin = below ? new Thickness(0, Gap, 0, 0) : new Thickness(0, 0, trailing.ActualWidth + Gap, 0);
                search.Width = below ? header.ActualWidth - header.Padding.Left - header.Padding.Right : Math.Min(350, available);
            }
        }

        header.SizeChanged += (_, _) => Fit();
        heading.SizeChanged += (_, _) => Fit();
        trailing.SizeChanged += (_, _) => Fit();
        if (search is not null)
        {
            search.Opened += Fit;
        }

        return header;
    }

    private static void AttachSearch(Grid header, StackPanel actions, SearchField field, string title, Theme theme)
    {
        field.Visibility = field.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        field.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(field, 2);
        header.Children.Add(field);

        var toggle = Ui.IconButton(Glyphs.Search, $"Search {title} (Ctrl+F)", (_, _) =>
        {
            if (field.Visibility == Visibility.Visible)
            {
                field.Text = "";
                field.Visibility = Visibility.Collapsed;
            }
            else
            {
                field.FocusText();
            }
        }, ControlSize);
        actions.Children.Add(toggle);
        field.Opened += () =>
        {
            if (!theme.UsesAnimations || !new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
            {
                return;
            }

            var fade = new DoubleAnimation { From = 0, To = 1, Duration = TimeSpan.FromMilliseconds(120) };
            Storyboard.SetTarget(fade, field);
            Storyboard.SetTargetProperty(fade, "Opacity");
            var transition = new Storyboard();
            transition.Children.Add(fade);
            transition.Begin();
        };
        field.KeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Escape && !args.Handled)
            {
                field.Visibility = Visibility.Collapsed;
                toggle.Focus(FocusState.Keyboard);
                args.Handled = true;
            }
        };
    }
}
