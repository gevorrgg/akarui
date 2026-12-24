using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Akarui.Windows.Controls;

/// <summary>One small square per day, darker green the more was studied, a column per week.</summary>
public static class ActivitySquaresView
{
    private const double SquareSize = 12;
    private const double SquareGap = 3;

    public static StackPanel Create(ActivitySquares activity, Theme theme)
    {
        var weeks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = SquareGap, HorizontalAlignment = HorizontalAlignment.Center };

        foreach (var week in activity.Weeks)
        {
            weeks.Children.Add(CreateWeekColumn(week, theme));
        }

        AutomationProperties.SetName(weeks, $"Study activity. {activity.StreakText}");

        var streak = Ui.Muted(activity.StreakText, theme, Ui.CaptionSize);
        streak.HorizontalAlignment = HorizontalAlignment.Center;

        return Ui.Column(8, weeks, streak);
    }

    private static StackPanel CreateWeekColumn(IReadOnlyList<DaySquare> week, Theme theme)
    {
        var column = new StackPanel { Spacing = SquareGap, VerticalAlignment = VerticalAlignment.Top };

        foreach (var day in week)
        {
            // Days before the first or after the last stay empty, keeping the rows in line.
            if (day.IsOutside)
            {
                column.Children.Add(new Border { Width = SquareSize, Height = SquareSize });

                continue;
            }

            var shadeIndex = Math.Clamp(day.Shade, 0, theme.ActivityShades.Count - 1);
            var square = new Rectangle
            {
                Width = SquareSize,
                Height = SquareSize,
                RadiusX = 3,
                RadiusY = 3,
                Fill = new SolidColorBrush(theme.ActivityShades[shadeIndex]),
            };

            ToolTipService.SetToolTip(square, day.Description);
            column.Children.Add(square);
        }

        return column;
    }
}
