using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>The header reserves equal space on either side of the Lessons title.</summary>
internal sealed class CourseIndicator
{
    private readonly ProgressRing ring;
    private readonly TextBlock percent;
    private readonly TextBlock detail;
    private OverallCourseProgress? shown;

    public Button Button { get; } = new()
    {
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        BorderThickness = new Thickness(0),
        Padding = new Thickness(4, 0, 4, 0),
        MinHeight = 36,
        Visibility = Visibility.Collapsed,
    };

    public CourseIndicator(Theme theme)
    {
        ring = new ProgressRing
        {
            IsIndeterminate = false,
            IsActive = true,
            Maximum = 100,
            Width = 20,
            Height = 20,
            Foreground = new SolidColorBrush(theme.Accent),
            Background = new SolidColorBrush(theme.Ghost),
        };
        percent = Ui.Text("", theme, Ui.CaptionSize);
        percent.TextWrapping = TextWrapping.NoWrap;
        percent.VerticalAlignment = VerticalAlignment.Center;
        // Shrink the pair together if the compact navigation button shares this side.
        Button.Content = new Viewbox { Child = Ui.Row(6, ring, percent), Stretch = Stretch.Uniform, MaxHeight = 24 };
        detail = Ui.Text("", theme);
        Button.Flyout = new Flyout
        {
            Content = Ui.Column(5, Ui.Heading(OverallCourseProgress.Title, theme, Ui.BodySize), detail),
        };
    }

    public void Show(OverallCourseProgress? progress)
    {
        if (shown == progress) return;
        shown = progress;
        Button.Visibility = progress is null ? Visibility.Collapsed : Visibility.Visible;
        if (progress is null) return;

        ring.Value = progress.Percent;
        percent.Text = progress.Label;
        detail.Text = $"{progress.Label} · {progress.Detail}";
        ToolTipService.SetToolTip(Button, progress.Announcement);
        AutomationProperties.SetName(Button, progress.Announcement);
    }
}

/// <summary>Both parts of the thin, decorative meter share the same rounded geometry.
/// The adjacent text already announces the local stage and its progress.</summary>
internal sealed class LessonStageBar
{
    private const double Width = 164;
    private readonly Border fill;
    public Border Track { get; }

    public LessonStageBar(Theme theme)
    {
        fill = new Border
        {
            Background = new SolidColorBrush(theme.Accent),
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(1),
        };
        Track = new Border
        {
            Width = Width, Height = 2,
            Background = new SolidColorBrush(theme.Ghost),
            CornerRadius = fill.CornerRadius,
            Child = fill,
        };
    }

    public void Show(double fraction) => fill.Width = Width * Math.Clamp(fraction, 0, 1);
}
