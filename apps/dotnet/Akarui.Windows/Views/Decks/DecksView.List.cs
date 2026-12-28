using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Akarui.Windows.Views;

/// <summary>One virtual list for the path, topics, individual levels and search results.</summary>
public sealed partial class DecksView
{
    private DeckLibrary? visiblePage;
    private ScrollViewer? visibleList;
    private ListView? activeList;
    private LessonViewport? viewport;
    private readonly DataTemplate rowTemplate = (DataTemplate)XamlReader.Load("""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <Border HorizontalAlignment="Stretch"/>
        </DataTemplate>
        """);

    private void RememberPosition()
    {
        if (visiblePage is not { } page || visibleList is not { } scroller || viewport is null
            || activeList?.ItemsPanelRoot is not ItemsStackPanel panel) return;
        var first = panel.FirstVisibleIndex;
        if (first < 0 || first >= viewport.Rows.Count || activeList.ContainerFromIndex(first) is not FrameworkElement element) return;
        var top = element.TransformToVisual(scroller).TransformPoint(new global::Windows.Foundation.Point(0, 0)).Y;
        var current = viewport.Rows.Skip(first).Take(panel.LastVisibleIndex - first + 1)
            .FirstOrDefault(row => row.Deck?.IsCurrent == true);
        App.Lessons.Remember(page, viewport.Rows[first].Id, top, current?.Deck?.Id);
    }

    private void ShowRows(DeckLibrary page)
    {
        courseIndicator.Show(page.Overall);
        RememberPosition();
        var target = App.Lessons.Prepare(page, App.Preferences);
        var rows = target.Rows;
        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.None,
            ItemContainerTransitions = [],
            ItemTemplate = rowTemplate,
            Padding = new Thickness(16, 0, 16, 32),
            Background = Theme.PageBrush,
        };
        // Buttons inside the rows own their hover treatment. Never tint the entire list container.
        list.Resources["ListViewItemBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        AutomationProperties.SetName(list, page.IsPath ? "My Path" : "Lessons");
        list.ContainerContentChanging += (_, args) =>
        {
            if (args.InRecycleQueue || args.Item is not LessonListRow entry) return;
            var container = args.ItemContainer;
            container.IsHitTestVisible = !entry.IsTopic;
            container.IsTabStop = !entry.IsTopic;
            container.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            container.Padding = new Thickness(0);
            container.Margin = new Thickness(0);
            var host = (Border)container.ContentTemplateRoot;
            var index = args.ItemIndex;
            host.Child = entry.Deck is { } deck
                ? LessonRow(deck, page, index == 0 || rows[index - 1].Deck is null,
                    index == rows.Count - 1 || rows[index + 1].Deck is null)
                : Heading(page, entry, ToggleSection);
            args.Handled = true;
        };
        list.ItemsSource = rows;
        activeList = list;
        viewport = target;
        visibleList = null;
        visiblePage = page;
        PositionBeforeDisplay(list, target);
        Motion.CrossfadeTo(scriptHost, CreateCenteredColumns(list, 852), AnimateChanges);

        void ToggleSection(LessonListRow heading)
        {
            if (browser.IsLoading || list != activeList || SearchText.Length > 0) return;
            heading.Toggle(rows);
            App.SavePreferences(App.Lessons.SaveExpansion(page, heading, App.Preferences));
        }
    }

    /// <summary>Realise just the anchor before layout and align from the measured position, not a row count.</summary>
    private void PositionBeforeDisplay(ListView list, LessonViewport target)
    {
        list.Loaded += FirstLayout;
        void FirstLayout(object sender, RoutedEventArgs args)
        {
            list.Loaded -= FirstLayout;
            if (list != activeList) return;
            visibleList = FindScroller(list);
            if (visibleList is not { } scroller || target.Rows.Count == 0 || target.Index == 0 && target.Top is null or 0) return;
            list.ScrollIntoView(target.Rows[target.Index], ScrollIntoViewAlignment.Leading);
            list.UpdateLayout();
            if (list.ContainerFromIndex(target.Index) is not FrameworkElement element) return;
            var top = element.TransformToVisual(scroller).TransformPoint(new global::Windows.Foundation.Point(0, 0)).Y;
            var offset = scroller.VerticalOffset + top - target.TargetTop(scroller.ViewportHeight);
            scroller.ChangeView(null, Math.Max(0, offset), null, disableAnimation: true);
        }
    }

    /// <summary>Use the ListView's own scroller. An enclosing ScrollViewer would disable row virtualisation.</summary>
    private static ScrollViewer? FindScroller(DependencyObject element)
    {
        if (element is ScrollViewer scroller) return scroller;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
        {
            if (FindScroller(VisualTreeHelper.GetChild(element, index)) is { } nested) return nested;
        }

        return null;
    }

    private Border LessonRow(DeckSummary deck, DeckLibrary page, bool first, bool last)
    {
        const int radius = 8;
        var inPath = page.IsPath && page.Results is null;
        return new Border
        {
            Background = Theme.SurfaceBrush,
            BorderBrush = Theme.GhostBrush,
            BorderThickness = inPath ? new Thickness(0, 0, 0, last ? 0 : 1) : new Thickness(1, first ? 1 : 0, 1, 1),
            CornerRadius = new CornerRadius(first ? radius : 0, first ? radius : 0, last ? radius : 0, last ? radius : 0),
            Child = CreateDeckRow(deck, page.Results is not null),
        };
    }

    private FrameworkElement Heading(DeckLibrary page, LessonListRow entry, Action<LessonListRow> toggle)
    {
        if (entry.IsTopic)
        {
            var caption = Ui.Heading(entry.Title, Theme, Ui.BodySize);
            AutomationProperties.SetHeadingLevel(caption, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level3);
            caption.Margin = new Thickness(12, 18, 4, 6);
            return caption;
        }

        if (page.Results is { Count: 0 })
        {
            return Ui.Column(6, Ui.Centered(Ui.Heading(entry.Title, Theme, Ui.BodyLargeSize)),
                Ui.Centered(Ui.Muted(DeckWording.EmptySearch(page), Theme)));
        }

        var title = ListGroup.Heading(entry.Title, Theme);
        if (entry.Section is not { } section)
        {
            title.Margin = new Thickness(4, 20, 4, 8);
            return title;
        }
        var disclosure = Ui.Icon(Glyphs.Next, 14);
        var rotation = new RotateTransform { Angle = entry.IsExpanded ? 90 : 0 };
        disclosure.RenderTransform = rotation;
        disclosure.RenderTransformOrigin = new global::Windows.Foundation.Point(0.5, 0.5);
        var progress = ListRow.Detail(section.HeaderProgress, Theme);
        if (section.IsCurrent) title.Foreground = Theme.AccentBrush;
        var layout = new Grid { ColumnSpacing = 10 };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(title, 1);
        Grid.SetColumn(progress, 2);
        layout.Children.Add(disclosure);
        layout.Children.Add(title);
        layout.Children.Add(progress);
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var button = new Button
        {
            Content = layout,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 0, 4, 0),
            Margin = new Thickness(0, 20, 0, 8),
            MinHeight = 30,
        };
        button.Resources["ButtonBackgroundPointerOver"] = transparent;
        button.Resources["ButtonBackgroundPressed"] = transparent;
        var motion = new Storyboard();
        button.Click += (_, _) =>
        {
            toggle(entry);
            var start = rotation.Angle;
            motion.Stop();
            rotation.Angle = entry.IsExpanded ? 90 : 0;
            if (AnimateChanges)
            {
                var turn = new DoubleAnimation
                {
                    From = start, To = rotation.Angle,
                    Duration = TimeSpan.FromMilliseconds(140),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                };
                Storyboard.SetTarget(turn, rotation);
                Storyboard.SetTargetProperty(turn, "Angle");
                motion.Children.Clear();
                motion.Children.Add(turn);
                motion.Begin();
            }
            UpdateDisclosure();
        };
        UpdateDisclosure();
        return button;

        void UpdateDisclosure()
        {
            ToolTipService.SetToolTip(button, entry.DisclosureLabel);
            AutomationProperties.SetName(button, $"{entry.DisclosureLabel}, {progress.Text}");
        }
    }
}
