using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;

namespace Akarui.Windows.Controls;

/// <summary>
/// Lets a dialog appear smoothly. Windows starts its own short fade before the dialog is laid out, so
/// with much inside, the fade is over by the time there is anything to see.
/// </summary>
public static class DialogOpening
{
    private static readonly TimeSpan OpeningDuration = TimeSpan.FromMilliseconds(220);
    private const double ScaleAtStart = 0.96;

    /// <summary>The frame in which the dialog is first drawn takes long; the motion starts after it.</summary>
    private const int FramesToWaitAfterLayout = 2;

    public static ContentDialog OpeningSmoothly(this ContentDialog dialog, bool animates)
    {
        if (!animates)
        {
            return dialog;
        }

        dialog.Opacity = 0;
        dialog.Opened += (_, _) => AppearOnceDrawn(dialog);

        return dialog;
    }

    private static void AppearOnceDrawn(ContentDialog dialog)
    {
        var framesSinceLayout = 0;

        void WaitForDrawing(object? sender, object args)
        {
            var isLaidOut = dialog.ActualHeight > 0;

            if (!isLaidOut)
            {
                return;
            }

            framesSinceLayout++;

            if (framesSinceLayout > FramesToWaitAfterLayout)
            {
                CompositionTarget.Rendering -= WaitForDrawing;
                Appear(dialog);
            }
        }

        CompositionTarget.Rendering += WaitForDrawing;
        dialog.Closed += (_, _) => CompositionTarget.Rendering -= WaitForDrawing;
    }

    private static void Appear(ContentDialog dialog)
    {
        var scale = new ScaleTransform { ScaleX = ScaleAtStart, ScaleY = ScaleAtStart };
        dialog.RenderTransformOrigin = new Point(0.5, 0.5);
        dialog.RenderTransform = scale;

        var storyboard = new Storyboard();
        AddMotion(storyboard, dialog, "Opacity", from: 0);
        AddMotion(storyboard, scale, "ScaleX", from: ScaleAtStart);
        AddMotion(storyboard, scale, "ScaleY", from: ScaleAtStart);
        storyboard.Begin();

        // Its own value, under the motion: while that is 0, screen readers take the dialog for hidden.
        dialog.Opacity = 1;
    }

    private static void AddMotion(Storyboard storyboard, DependencyObject target, string property, double from)
    {
        var motion = new DoubleAnimation
        {
            From = from,
            To = 1,
            Duration = OpeningDuration,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(motion, target);
        Storyboard.SetTargetProperty(motion, property);
        storyboard.Children.Add(motion);
    }
}
