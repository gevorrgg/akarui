using System.Globalization;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>
/// The days as squares, read like a calendar: the months over their weeks, the weekdays beside the
/// rows, a key from less to more, and what a day held when it is clicked. Where the width allows, the
/// squares grow to fill it; in a narrow window the weeks scroll sideways, starting at the latest. The
/// same calendar as the Mac's, iPhone's and Android's.
/// </summary>
public sealed class ActivityCalendar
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
    private bool showsLatest;
    private readonly Gtk.DrawingArea area = Gtk.DrawingArea.New();
    private readonly Gtk.DrawingArea weekdays = Gtk.DrawingArea.New();
    private readonly Gtk.ScrolledWindow scroller = Gtk.ScrolledWindow.New();
    private readonly Gtk.Label caption;
    private DaySquare? chosenDay;
    private double step = LargestStep;
    private int laidOutWidth = -1;

    public ActivityCalendar(ActivitySquares activity, string? periodName, Theme theme)
    {
        this.activity = activity;
        this.theme = theme;
        summary = Summary(activity, periodName);

        area.SetDrawFunc((_, context, _, _) => Draw(context));
        area.SetTooltipText(summary);

        var click = Gtk.GestureClick.New();
        click.OnReleased += (_, args) => Choose(args.X, args.Y);
        area.AddController(click);

        scroller.SetPolicy(Gtk.PolicyType.External, Gtk.PolicyType.Never);
        var adjustment = scroller.GetHadjustment()!;
        adjustment.OnChanged += (_, _) =>
        {
            // Set after the change is handled: during it, the viewport puts the value back.
            if (showsLatest)
            {
                GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
                {
                    if (showsLatest)
                    {
                        adjustment.SetValue(adjustment.GetUpper() - adjustment.GetPageSize());
                    }

                    return false;
                });
            }
        };
        // Once someone scrolls back, the calendar stays where they put it.
        var scrolling = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.Horizontal | Gtk.EventControllerScrollFlags.Vertical);
        scrolling.OnScrollBegin += (_, _) => showsLatest = false;
        scrolling.OnScroll += (_, _) =>
        {
            showsLatest = false;

            return false;
        };
        scroller.AddController(scrolling);
        scroller.SetChild(area);
        scroller.SetHexpand(true);
        scroller.SetPropagateNaturalHeight(true);

        caption = Ui.Muted(summary, "caption-text");
        caption.SetHexpand(true);
        caption.SetLines(2);
        caption.SetEllipsize(Pango.EllipsizeMode.End);

        var less = Ui.Muted("Less", "caption-text");
        less.SetWrap(false);
        var key = Ui.Row(4, less);

        for (var shade = 0; shade < theme.Colors.ActivityShades.Count; shade++)
        {
            var swatch = Gtk.DrawingArea.New();
            swatch.SetContentWidth(10);
            swatch.SetContentHeight(10);
            swatch.SetValign(Gtk.Align.Center);
            var shown = shade;
            swatch.SetDrawFunc((_, context, _, _) =>
            {
                theme.ActivityShade(shown).Use(context);
                DrawRoundedSquare(context, 0, 0, 10, 2.5);
                context.Fill();
            });
            key.Append(swatch);
        }

        var more = Ui.Muted("More", "caption-text");
        more.SetWrap(false);
        key.Append(more);
        key.SetValign(Gtk.Align.Center);

        var footer = Ui.Row(12, caption, key);
        weekdays.SetContentWidth((int)WeekdayColumn);
        weekdays.SetDrawFunc((_, context, _, _) => DrawWeekdays(context));
        weekdays.SetValign(Gtk.Align.Start);
        Widget = Ui.Column(10, Ui.Row(0, weekdays, scroller), footer);

        // The squares' size follows the width the calendar is given.
        var sizeWatch = Gtk.DrawingArea.New();
        sizeWatch.SetHexpand(true);
        sizeWatch.SetContentHeight(0);
        sizeWatch.OnResize += (_, args) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
        {
            Fit(args.Width);

            return false;
        });
        Widget.Prepend(sizeWatch);
    }

    public Gtk.Box Widget { get; }

    private int WeekCount => Math.Max(1, activity.Weeks.Count);

    private void Fit(int width)
    {
        if (width <= 0 || width == laidOutWidth)
        {
            return;
        }

        laidOutWidth = width;
        var fitting = Math.Floor((width - WeekdayColumn) / WeekCount);
        var scrolls = fitting < SmallestStep;
        step = scrolls ? ScrollingStep : Math.Min(LargestStep, fitting);
        area.SetContentWidth((int)Math.Ceiling(step * WeekCount));
        area.SetContentHeight((int)Math.Ceiling(MonthRow + step * 7));
        weekdays.SetContentHeight((int)Math.Ceiling(MonthRow + step * 7));
        weekdays.QueueDraw();

        // Starting at the latest weeks, once the new width is laid out.
        showsLatest = scrolls;

        area.QueueDraw();
    }

    private double Gap => Math.Max(2, Math.Round(step * 0.2));

    /// <summary>The weekdays' names, in a column of their own that stays while the weeks scroll.</summary>
    private void DrawWeekdays(Cairo.Context context)
    {
        var square = step - Gap;
        context.SelectFontFace("sans-serif", Cairo.FontSlant.Normal, Cairo.FontWeight.Normal);
        context.SetFontSize(10);
        theme.Muted.Use(context);

        for (var day = 0; day < WeekdayNames.Length; day++)
        {
            if (WeekdayNames[day].Length > 0)
            {
                context.MoveTo(0, MonthRow + day * step + square / 2 + 3.5);
                context.ShowText(WeekdayNames[day]);
            }
        }
    }

    private void Draw(Cairo.Context context)
    {
        var square = step - Gap;
        var muted = theme.Muted;

        context.SelectFontFace("sans-serif", Cairo.FontSlant.Normal, Cairo.FontWeight.Normal);
        context.SetFontSize(10);
        muted.Use(context);

        // Each month's name over the first of its weeks.
        for (var week = 0; week < activity.MonthLabels.Count; week++)
        {
            var label = activity.MonthLabels[week];

            if (label.Length > 0)
            {
                context.MoveTo(week * step, MonthRow - 6);
                context.ShowText(label);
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

                var left = weekIndex * step;
                var top = MonthRow + dayIndex * step;
                theme.ActivityShade(day.Shade).Use(context);
                DrawRoundedSquare(context, left, top, square, square * 0.25);
                context.Fill();

                if (day.Key == chosenDay?.Key)
                {
                    theme.Ink.WithAlpha(0.7).Use(context);
                    context.LineWidth = 1.5;
                    DrawRoundedSquare(context, left, top, square, square * 0.25);
                    context.Stroke();
                }
            }
        }
    }

    /// <summary>A click shows the day; a second click on it hides it again.</summary>
    private void Choose(double x, double y)
    {
        var weekIndex = (int)Math.Floor(x / step);
        var dayIndex = (int)Math.Floor((y - MonthRow) / step);
        var clicked = weekIndex >= 0 && weekIndex < activity.Weeks.Count && dayIndex >= 0 && dayIndex < activity.Weeks[weekIndex].Count
            ? activity.Weeks[weekIndex][dayIndex]
            : null;

        if (clicked?.IsOutside == true)
        {
            clicked = null;
        }

        chosenDay = clicked?.Key == chosenDay?.Key ? null : clicked;
        caption.SetText(chosenDay?.Description ?? summary);
        caption.RemoveCssClass("muted");

        if (chosenDay is null)
        {
            caption.AddCssClass("muted");
        }

        area.QueueDraw();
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

    private static void DrawRoundedSquare(Cairo.Context context, double left, double top, double size, double radius)
    {
        var right = left + size;
        var bottom = top + size;
        context.NewSubPath();
        context.Arc(right - radius, top + radius, radius, -Math.PI / 2, 0);
        context.Arc(right - radius, bottom - radius, radius, 0, Math.PI / 2);
        context.Arc(left + radius, bottom - radius, radius, Math.PI / 2, Math.PI);
        context.Arc(left + radius, top + radius, radius, Math.PI, 3 * Math.PI / 2);
        context.ClosePath();
    }
}
