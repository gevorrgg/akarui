using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Akarui.Windows.Controls;

/// <summary>Which way new content arrives from: the side of the item that was chosen.</summary>
public enum SlideDirection
{
    FromRight,
    FromLeft,
}

/// <summary>
/// The few motions of the app, all short and quiet: a slide between pages and between groups of
/// cards, a fade between colour themes. With animations turned off, every change is immediate.
/// </summary>
public static class Motion
{
    private static readonly TimeSpan SlideDuration = TimeSpan.FromMilliseconds(240);
    private static readonly TimeSpan ThemeFadeDuration = TimeSpan.FromMilliseconds(320);
    private const double SlideDistance = 48;

    private static readonly EasingFunctionBase GentleEasing = new CubicEase { EasingMode = EasingMode.EaseOut };

    /// <summary>
    /// Replaces the content of a host with a new element, the old one sliding away while the new
    /// one slides in, like turning to the next slide.
    /// </summary>
    public static void SlideTo(Grid host, UIElement next, SlideDirection direction, bool animates)
    {
        // A page being returned to may still be sliding away; and it stopped taking clicks when it left.
        host.Children.Remove(next);
        next.IsHitTestVisible = true;

        var previousChildren = host.Children.ToList();
        host.Children.Add(next);

        if (!animates || previousChildren.Count == 0)
        {
            RemoveAll(host, previousChildren);

            return;
        }

        var arrivingOffset = direction == SlideDirection.FromRight ? SlideDistance : -SlideDistance;
        var leavingOffset = -arrivingOffset;
        var storyboard = new Storyboard();

        AddSlide(storyboard, next, from: arrivingOffset, to: 0, fromOpacity: 0, toOpacity: 1);

        foreach (var previous in previousChildren)
        {
            previous.IsHitTestVisible = false;
            AddSlide(storyboard, previous, from: 0, to: leavingOffset, fromOpacity: 1, toOpacity: 0);
        }

        storyboard.Completed += (_, _) =>
        {
            // One that was returned to in the meantime takes clicks again, and stays.
            var pagesThatLeft = previousChildren.Where(page => !page.IsHitTestVisible).ToList();
            RemoveAll(host, pagesThatLeft);
        };
        storyboard.Begin();
    }

    /// <summary>
    /// Fade a newly built, opaque page body over its predecessor. When the learner switches
    /// again mid-fade, earlier pages keep their current opacity rather than flashing back in.
    /// </summary>
    public static void CrossfadeTo(Grid host, UIElement next, bool animates)
    {
        var previous = host.Children.ToList();
        host.Children.Add(next);

        if (!animates || previous.Count == 0)
        {
            RemoveAll(host, previous);

            return;
        }

        foreach (var page in previous)
        {
            page.IsHitTestVisible = false;
        }

        next.Opacity = 0;
        var fade = new DoubleAnimation { From = 0, To = 1, Duration = TimeSpan.FromMilliseconds(180) };
        Storyboard.SetTarget(fade, next);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var storyboard = new Storyboard();
        storyboard.Children.Add(fade);
        storyboard.Completed += (_, _) => RemoveAll(host, previous);
        storyboard.Begin();
    }

    /// <summary>Slides an element in place, for content whose data changed under it.</summary>
    public static void SlideIn(UIElement element, SlideDirection direction, bool animates)
    {
        if (!animates)
        {
            return;
        }

        var arrivingOffset = direction == SlideDirection.FromRight ? SlideDistance / 2 : -SlideDistance / 2;
        var storyboard = new Storyboard();
        AddSlide(storyboard, element, from: arrivingOffset, to: 0, fromOpacity: 0, toOpacity: 1);
        storyboard.Begin();
    }

    /// <summary>
    /// Changes the colours of everything without a jump: a picture of the window as it was lies
    /// over it while the change happens underneath, then fades away. What the picture cannot hold (the
    /// window's own buttons) follows through the share of the fade that is done, from 0 to 1.
    /// </summary>
    public static async Task CrossfadeAsync(Grid root, Func<Task> change, Action<double> follow, bool animates)
    {
        var canTakePicture = animates && root.ActualWidth > 0 && root.ActualHeight > 0;

        if (!canTakePicture)
        {
            await change();

            return;
        }

        var picture = new RenderTargetBitmap();
        await picture.RenderAsync(root);

        var overlay = new Image
        {
            Source = picture,
            Stretch = Stretch.Fill,
            Width = root.ActualWidth,
            Height = root.ActualHeight,
            // Exactly over what it shows: centred, it would lie higher than the window's content.
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
        };

        Grid.SetRowSpan(overlay, Math.Max(1, root.RowDefinitions.Count));
        Grid.SetColumnSpan(overlay, Math.Max(1, root.ColumnDefinitions.Count));
        root.Children.Add(overlay);

        try
        {
            await change();
        }
        finally
        {
            await FadeOutAsync(overlay, ThemeFadeDuration, follow);
            root.Children.Remove(overlay);
        }
    }

    private static void AddSlide(Storyboard storyboard, UIElement element, double from, double to, double fromOpacity, double toOpacity)
    {
        var shift = new TranslateTransform { X = from };
        element.RenderTransform = shift;
        element.Opacity = fromOpacity;

        var movement = new DoubleAnimation { From = from, To = to, Duration = SlideDuration, EasingFunction = GentleEasing };
        Storyboard.SetTarget(movement, shift);
        Storyboard.SetTargetProperty(movement, "X");

        var fade = new DoubleAnimation { From = fromOpacity, To = toOpacity, Duration = SlideDuration, EasingFunction = GentleEasing };
        Storyboard.SetTarget(fade, element);
        Storyboard.SetTargetProperty(fade, "Opacity");

        storyboard.Children.Add(movement);
        storyboard.Children.Add(fade);
    }

    private static async Task FadeOutAsync(UIElement element, TimeSpan duration, Action<double> follow)
    {
        var clock = Stopwatch.StartNew();

        void FollowFade(object? sender, object args)
        {
            var elapsedShare = Math.Min(1, clock.Elapsed / duration);
            follow(GentleEasing.Ease(elapsedShare));
        }

        CompositionTarget.Rendering += FollowFade;

        try
        {
            await FadeOutAsync(element, duration);
        }
        finally
        {
            CompositionTarget.Rendering -= FollowFade;
        }
    }

    private static Task FadeOutAsync(UIElement element, TimeSpan duration)
    {
        var finished = new TaskCompletionSource();
        var fade = new DoubleAnimation { From = 1, To = 0, Duration = duration, EasingFunction = GentleEasing };
        Storyboard.SetTarget(fade, element);
        Storyboard.SetTargetProperty(fade, "Opacity");

        var storyboard = new Storyboard();
        storyboard.Children.Add(fade);
        storyboard.Completed += (_, _) => finished.TrySetResult();
        storyboard.Begin();

        return finished.Task;
    }

    private static void RemoveAll(Grid host, List<UIElement> elements)
    {
        foreach (var element in elements)
        {
            host.Children.Remove(element);
        }
    }
}
