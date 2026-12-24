using System.Globalization;
using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Akarui.Windows.Controls;

/// <summary>
/// The days as squares, read like a calendar: the months over their weeks, the weekdays beside the
/// rows, a key from less to more, and what a day held when it is clicked. Where the width allows, the
/// squares grow to fill it; in a narrow window the weeks scroll sideways, starting at the latest. The
/// same calendar as the Mac's, iPhone's, Android's and Linux's.
/// </summary>
public sealed class ActivityCalendar : UserControl
{
    private const double WeekdayColumn = 30;
    private const double MonthRow = 18;
    private const double LargestStep = 18;
    private const double SmallestStep = 9;
    private const double ScrollingStep = 13;
    private static readonly string[] WeekdayNames = ["Mon", "", "Wed", "", "Fri", "", ""];

    private readonly ActivitySquares activity;
    private readonly Theme theme;
    private readonly string summary;
    private readonly Canvas squares = new();
    private readonly Canvas weekdays = new() { Width = WeekdayColumn };
    private readonly ScrollViewer scroller;
    private readonly TextBlock caption;
    private readonly Dictionary<string, Rectangle> squareOfDay = [];
    private readonly List<(Rectangle Square, int Week, int Day)> placedSquares = [];
    private readonly List<(TextBlock Name, int Week)> monthNames = [];
    private readonly List<(TextBlock Name, int Day)> weekdayNames = [];
    private DaySquare? chosenDay;
    private double step = LargestStep;
    private double laidOutWidth = -1;
    private bool showsLatest;

    public ActivityCalendar(ActivitySquares activity, string? periodName, Theme theme)
    {
        this.activity = activity;
        this.theme = theme;
        summary = Summary(activity, periodName);

        scroller = new ScrollViewer
        {
            Content = squares,
            HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        // Once someone scrolls back, the calendar stays where they put it.
        scroller.ViewChanged += (_, args) =>
        {
            if (!args.IsIntermediate && scroller.HorizontalOffset < scroller.ScrollableWidth - 1)
            {
                showsLatest = false;
            }
        };
        scroller.SizeChanged += (_, _) => ScrollToLatest();
        AutomationProperties.SetName(squares, summary);
        ToolTipService.SetToolTip(squares, summary);

        var calendarRow = new Grid();
        calendarRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(WeekdayColumn) });
        calendarRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(scroller, 1);
        calendarRow.Children.Add(weekdays);
        calendarRow.Children.Add(scroller);
        calendarRow.SizeChanged += (_, args) => Fit(args.NewSize.Width);

        caption = Ui.Muted(summary, theme, Ui.CaptionSize);
        caption.TextWrapping = TextWrapping.Wrap;
        caption.MaxLines = 2;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        caption.VerticalAlignment = VerticalAlignment.Center;

        var key = Ui.Row(4, NoWrap(Ui.Muted("Less", theme, Ui.CaptionSize)));

        for (var shade = 0; shade < theme.ActivityShades.Count; shade++)
        {
            key.Children.Add(new Rectangle
            {
                Width = 10,
                Height = 10,
                RadiusX = 2.5,
                RadiusY = 2.5,
                Fill = new SolidColorBrush(theme.ActivityShades[shade]),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        key.Children.Add(NoWrap(Ui.Muted("More", theme, Ui.CaptionSize)));
        key.VerticalAlignment = VerticalAlignment.Center;

        var footer = new Grid { ColumnSpacing = 12 };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(key, 1);
        footer.Children.Add(caption);
        footer.Children.Add(key);

        Content = Ui.Column(10, calendarRow, footer);
    }

    private int WeekCount => Math.Max(1, activity.Weeks.Count);

    private double Gap => Math.Max(2, Math.Round(step * 0.2));

    private static TextBlock NoWrap(TextBlock text)
    {
        text.TextWrapping = TextWrapping.NoWrap;
        text.VerticalAlignment = VerticalAlignment.Center;

        return text;
    }

    /// <summary>The squares' size follows the width the calendar is given.</summary>
    private void Fit(double width)
    {
        if (width <= 0 || Math.Abs(width - laidOutWidth) < 0.5)
        {
            return;
        }

        laidOutWidth = width;
        var fitting = Math.Floor((width - WeekdayColumn) / WeekCount);
        var scrolls = fitting < SmallestStep;
        var newStep = scrolls ? ScrollingStep : Math.Min(LargestStep, fitting);

        // Starting at the latest weeks, once the new width is laid out.
        showsLatest = scrolls;

        var isFirstLayout = squares.Children.Count == 0;

        if (isFirstLayout)
        {
            Build();
        }

        if (isFirstLayout || newStep != step)
        {
            step = newStep;
            Place();
        }

        ScrollToLatest();
    }

    private void ScrollToLatest()
    {
        if (showsLatest)
        {
            DispatcherQueue.TryEnqueue(() => scroller.ChangeView(scroller.ScrollableWidth, null, null, disableAnimation: true));
        }
    }

    /// <summary>Makes the squares and names once; their places follow the width, in Place.</summary>
    private void Build()
    {
        // The weekdays' names, in a column of their own that stays while the weeks scroll.
        for (var day = 0; day < WeekdayNames.Length; day++)
        {
            if (WeekdayNames[day].Length > 0)
            {
                var name = NoWrap(Ui.Muted(WeekdayNames[day], theme, 10));
                weekdays.Children.Add(name);
                weekdayNames.Add((name, day));
            }
        }

        // Each month's name over the first of its weeks.
        for (var week = 0; week < activity.MonthLabels.Count; week++)
        {
            var label = activity.MonthLabels[week];

            if (label.Length > 0)
            {
                var month = NoWrap(Ui.Muted(label, theme, 10));
                squares.Children.Add(month);
                monthNames.Add((month, week));
            }
        }

        for (var weekIndex = 0; weekIndex < activity.Weeks.Count; weekIndex++)
        {
            var week = activity.Weeks[weekIndex];

            for (var dayIndex = 0; dayIndex < week.Count; dayIndex++)
            {
                var day = week[dayIndex];

                if (day.IsOutside)
                {
                    continue;
                }

                var shade = Math.Clamp(day.Shade, 0, theme.ActivityShades.Count - 1);
                var rectangle = new Rectangle { Fill = new SolidColorBrush(theme.ActivityShades[shade]) };
                ToolTipService.SetToolTip(rectangle, day.Description);
                AutomationProperties.SetName(rectangle, day.Description);
                rectangle.Tapped += (_, _) => Choose(day);
                squares.Children.Add(rectangle);
                placedSquares.Add((rectangle, weekIndex, dayIndex));
                squareOfDay[day.Key] = rectangle;
            }
        }

        ShowChosen();
    }

    private void Place()
    {
        var square = step - Gap;
        var height = Math.Ceiling(MonthRow + step * 7);
        squares.Width = Math.Ceiling(step * WeekCount);
        squares.Height = height;
        weekdays.Height = height;

        foreach (var (name, day) in weekdayNames)
        {
            Canvas.SetTop(name, MonthRow + day * step + square / 2 - 7);
        }

        foreach (var (name, week) in monthNames)
        {
            Canvas.SetLeft(name, week * step);
        }

        foreach (var (rectangle, week, day) in placedSquares)
        {
            rectangle.Width = square;
            rectangle.Height = square;
            rectangle.RadiusX = square * 0.25;
            rectangle.RadiusY = square * 0.25;
            Canvas.SetLeft(rectangle, week * step);
            Canvas.SetTop(rectangle, MonthRow + day * step);
        }
    }

    /// <summary>A click shows the day; a second click on it hides it again.</summary>
    private void Choose(DaySquare day)
    {
        chosenDay = day.Key == chosenDay?.Key ? null : day;
        caption.Text = chosenDay?.Description ?? summary;
        caption.Foreground = new SolidColorBrush(chosenDay is null ? theme.Muted : theme.Ink);
        ShowChosen();
    }

    private void ShowChosen()
    {
        var outline = new SolidColorBrush(Theme.Mix(theme.Page, theme.Ink, 0.7));

        foreach (var (key, rectangle) in squareOfDay)
        {
            var isChosen = key == chosenDay?.Key;
            rectangle.Stroke = isChosen ? outline : null;
            rectangle.StrokeThickness = isChosen ? 1.5 : 0;
        }
    }

    /// <summary>"48 days of study, 1,312 answers in 2026 · 3 days in a row"</summary>
    private static string Summary(ActivitySquares activity, string? periodName)
    {
        var days = activity.Weeks.SelectMany(week => week).Where(day => !day.IsOutside).ToList();
        var studiedDays = days.Count(day => day.AnswerCount > 0);
        var answers = days.Sum(day => day.AnswerCount);
        var dayWord = studiedDays == 1 ? "day" : "days";
        var answerWord = answers == 1 ? "answer" : "answers";
        var period = periodName is null ? "" : $" in {periodName}";

        return $"{studiedDays} {dayWord} of study, {answers.ToString("N0", CultureInfo.InvariantCulture)} {answerWord}{period} · {activity.StreakText}";
    }
}
