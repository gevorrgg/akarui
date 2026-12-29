using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Akarui.Windows.Views;

public sealed partial class DecksView
{
    private FrameworkElement TopicLabel(string text)
    {
        var caption = Ui.Heading(text, Theme, Ui.BodySize);
        AutomationProperties.SetHeadingLevel(caption, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level3);
        caption.Margin = new Thickness(12, 18, 4, 6);
        return caption;
    }

    /// <summary>
    /// Animate a viewport-sized prefix, not a storyboard per lesson. Clipping a full-size child
    /// avoids squeezing text while the changing height moves the following virtual rows.
    /// </summary>
    private (FrameworkElement Body, Action Animate) DisclosureBody(
        Button button, DeckLibrary page, LessonListRow heading, Action<LessonListRow> apply)
    {
        var clip = new RectangleGeometry();
        var strip = new Border { Height = 0, Clip = clip, IsHitTestVisible = false };
        strip.SizeChanged += (_, args) => clip.Rect = new global::Windows.Foundation.Rect(0, 0, args.NewSize.Width, args.NewSize.Height);
        Storyboard? running = null;
        var fullHeight = 0.0;
        strip.Unloaded += (_, _) =>
        {
            // Recycling a heading can interrupt a storyboard. Finish outside container generation.
            if (running is null) return;
            strip.DispatcherQueue.TryEnqueue(() =>
            {
                if (running is not null && !strip.IsLoaded) Finish();
            });
        };
        return (Ui.Column(0, button, strip), Animate);

        void Finish()
        {
            running?.Stop();
            running = null;
            strip.Height = 0;
            strip.Child = null;
            apply(heading);
        }

        void Animate()
        {
            if (!AnimateChanges || visibleList is not { } list || button.ActualWidth <= 0 || heading.Section?.Decks.Count == 0)
            {
                Finish();
                return;
            }

            var from = strip.ActualHeight;
            if (running is null)
            {
                var prefix = heading.VisiblePrefix(list.ViewportHeight);
                var children = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
                for (var index = 0; index < prefix.Count; index++)
                {
                    var row = prefix[index];
                    children.Children.Add(row.Deck is { } deck
                        ? LessonRow(deck, page, index == 0 || prefix[index - 1].IsTopic, index == prefix.Count - 1 || prefix[index + 1].IsTopic)
                        : TopicLabel(row.Title));
                }
                children.Measure(new global::Windows.Foundation.Size(button.ActualWidth, double.PositiveInfinity));
                fullHeight = children.DesiredSize.Height;
                strip.Child = children;
                if (!heading.IsExpanded)
                {
                    from = fullHeight;
                    apply(heading);
                }
            }

            running?.Stop();
            strip.Height = from;
            var motion = new Storyboard();
            running = motion;
            var height = new DoubleAnimation
            {
                From = from, To = heading.IsExpanded ? fullHeight : 0,
                Duration = TimeSpan.FromMilliseconds(180),
                EnableDependentAnimation = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTarget(height, strip);
            Storyboard.SetTargetProperty(height, "Height");
            motion.Children.Add(height);
            motion.Completed += (_, _) =>
            {
                if (running == motion) Finish();
            };
            motion.Begin();
        }
    }
}
