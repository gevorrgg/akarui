namespace Akarui.Linux.Controls;

/// <summary>
/// The few motions of the app, all short and quiet: pages and groups of cards slide like slides,
/// and colour themes fade into each other. With animations turned off, every change is immediate.
/// </summary>
public static class Motion
{
    public const uint SlideMilliseconds = 240;
    private const uint ThemeFadeMilliseconds = 320;

    /// <summary>The stack transition for slides, or none when animations are off.</summary>
    public static Gtk.StackTransitionType SlideTransition(bool animates)
    {
        return animates ? Gtk.StackTransitionType.SlideLeftRight : Gtk.StackTransitionType.None;
    }

    /// <summary>
    /// Changes the colours of everything without a jump: a still picture of the window as it was
    /// lies over it while the change happens underneath, then fades away.
    /// </summary>
    public static async Task CrossfadeAsync(Gtk.Overlay overlay, Gtk.Widget content, Func<Task> change, bool animates)
    {
        var picture = TakePicture(content, animates);

        if (picture is null)
        {
            await change();

            return;
        }

        overlay.AddOverlay(picture);

        try
        {
            await change();
        }
        finally
        {
            await FadeOutAsync(picture);
            overlay.RemoveOverlay(picture);
        }
    }

    private static Gtk.Picture? TakePicture(Gtk.Widget content, bool animates)
    {
        var hasSize = content.GetWidth() > 0 && content.GetHeight() > 0;

        if (!animates || !hasSize)
        {
            return null;
        }

        var livePaintable = Gtk.WidgetPaintable.New(content);
        var stillImage = livePaintable.GetCurrentImage();
        var picture = Gtk.Picture.NewForPaintable(stillImage);
        picture.SetCanTarget(false);
        picture.SetContentFit(Gtk.ContentFit.Fill);

        return picture;
    }

    private static Task FadeOutAsync(Gtk.Widget widget)
    {
        var finished = new TaskCompletionSource();
        var target = Adw.CallbackAnimationTarget.New(value => widget.SetOpacity(value));
        var fade = Adw.TimedAnimation.New(widget, 1, 0, ThemeFadeMilliseconds, target);
        fade.SetEasing(Adw.Easing.EaseOutCubic);
        fade.OnDone += (_, _) => finished.TrySetResult();
        fade.Play();

        return finished.Task;
    }
}
