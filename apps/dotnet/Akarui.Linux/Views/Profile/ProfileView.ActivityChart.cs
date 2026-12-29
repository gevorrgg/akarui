using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The Activity section of Progress: time, answers or learned characters as bars over the latest week,
/// month or year, or over days chosen on a calendar, which arrows move back and forward.
/// </summary>
public sealed partial class ProfileView
{
    private const int ChartHeight = 160;
    private const int AxisHeight = 22;

    private Gtk.Box CreateChartSection(ActivityChart chart)
    {
        Choice[] metrics = [CreateChoice("time", "Time"), CreateChoice("answers", "Answers"), CreateChoice("learned", "Learned")];
        Choice[] ranges = [CreateChoice("week", "Week"), CreateChoice("month", "Month"), CreateChoice("year", "Year")];

        var metricChoice = new SegmentedChoice("Measure", metrics, metric);
        metricChoice.Changed += async value => await ChangeChartAsync(() => metric = value);
        var rangeChoice = new SegmentedChoice("Period", ranges, chartDays is null ? range : "");
        // Chosen days take the place of the latest week, month or year until one is chosen again.
        rangeChoice.Changed += async value => await ChangeChartAsync(() =>
        {
            range = value;
            chartDays = null;
        });

        var choices = Ui.WrappingRow(12);
        choices.Append(metricChoice.Widget);
        choices.Append(rangeChoice.Widget);

        var total = Ui.Column(0, Ui.Text(chart.TotalText, "title-text"), Ui.Muted(chart.Caption, "caption-text"));
        var content = Ui.Column(12, choices, CreateChartDays(), total, CreateBars(chart));

        return CreateSection("Activity", content);
    }

    private static Choice CreateChoice(string value, string label) => new(AkaruiJson.ToElement(value), label);

    /// <summary>
    /// The chart's days: the latest ones, or a first and last day chosen on a calendar, with arrows that
    /// move chosen days back or forward by their own length, never past today.
    /// </summary>
    private Gtk.Widget CreateChartDays()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);

        var content = Adw.ButtonContent.New();
        content.SetIconName(Ui.Icons.Calendar);
        content.SetLabel(chartDays is { } shown ? shown.Text : ChartDays.LatestDaysName(range));
        var picker = Gtk.MenuButton.New();
        picker.SetChild(content);
        picker.SetTooltipText("Days for the Chart");
        picker.SetPopover(CreateDaysPopover(today));

        var row = Ui.Row(4, picker);

        if (chartDays is { } days)
        {
            void Move(int lengths) => _ = ChangeChartAsync(() => chartDays = days.MovedBy(lengths, today));

            var earlier = Ui.IconButton(Ui.Icons.Back, "The Same Number of Days Before", () => Move(-1));
            var later = Ui.IconButton(Ui.Icons.Next, "The Same Number of Days After", () => Move(1));
            later.SetSensitive(days.Last < today);
            var latest = Ui.TextButton("Latest", () => _ = ChangeChartAsync(() => chartDays = null));
            row.Append(earlier);
            row.Append(later);
            row.Append(latest);
        }

        return row;
    }

    /// <summary>A month calendar: the first click chooses the first day, the second the last; Show applies them.</summary>
    private Gtk.Popover CreateDaysPopover(DateOnly today)
    {
        var popover = Gtk.Popover.New();
        var calendar = Gtk.Calendar.New();
        DateOnly? first = chartDays?.First;
        DateOnly? last = chartDays?.Last;
        var hint = Ui.Muted("", "caption-text");
        var show = Ui.PrimaryButton("Show", () =>
        {
            if (first is DateOnly start)
            {
                var end = last ?? start;
                popover.Popdown();
                _ = ChangeChartAsync(() => chartDays = ChartDays.Between(start, end));
            }
        });

        DateOnly Chosen()
        {
            var date = calendar.GetDate();

            return new DateOnly(date.GetYear(), date.GetMonth(), date.GetDayOfMonth());
        }

        void Mark()
        {
            calendar.ClearMarks();
            var date = calendar.GetDate();
            var (year, month) = (date.GetYear(), date.GetMonth());

            if (first is DateOnly start)
            {
                var end = last ?? start;
                var (low, high) = start <= end ? (start, end) : (end, start);

                for (var day = 1; day <= DateTime.DaysInMonth(year, month); day++)
                {
                    var current = new DateOnly(year, month, day);

                    if (current >= low && current <= high)
                    {
                        calendar.MarkDay((uint)day);
                    }
                }
            }

            hint.SetText(ChartDays.PickingHint(first, last));
            show.SetSensitive(first is not null);
        }

        calendar.OnDaySelected += (_, _) =>
        {
            var day = Chosen();

            if (day > today)
            {
                return;
            }

            if (first is null || last is not null)
            {
                first = day;
                last = null;
            }
            else
            {
                last = day;
            }

            Mark();
        };
        calendar.OnNextMonth += (_, _) => Mark();
        calendar.OnPrevMonth += (_, _) => Mark();
        calendar.OnNextYear += (_, _) => Mark();
        calendar.OnPrevYear += (_, _) => Mark();
        Mark();

        var cancel = Ui.QuietButton("Cancel", () => popover.Popdown());
        // Ordinary buttons: pills are too large for a popover.
        cancel.RemoveCssClass("pill");
        show.RemoveCssClass("pill");
        var buttons = Ui.Row(8, cancel, show);
        buttons.SetHalign(Gtk.Align.End);
        var column = Ui.Column(10, Ui.Text("Days for the Chart", "heading"), calendar, hint, buttons);
        column.SetMarginTop(8);
        column.SetMarginBottom(8);
        column.SetMarginStart(8);
        column.SetMarginEnd(8);
        popover.SetChild(column);

        return popover;
    }

    private async Task ChangeChartAsync(Action change)
    {
        change();
        prepared = null;
        await LoadAsync();
    }

    private Gtk.DrawingArea CreateBars(ActivityChart chart)
    {
        var area = Gtk.DrawingArea.New();
        area.SetContentHeight(ChartHeight + AxisHeight);
        area.SetHexpand(true);
        area.SetTooltipText($"{chart.Caption}: {chart.TotalText}");
        area.SetDrawFunc((_, context, width, _) => DrawBars(context, width, chart));

        // Each bar tells its own value when the pointer rests on it.
        area.SetHasTooltip(true);
        area.OnQueryTooltip += (_, args) =>
        {
            var barIndex = FindBarAt(args.X, area.GetWidth(), chart.Bars.Count);
            var hasBar = barIndex is int index && index < chart.Bars.Count;

            if (!hasBar)
            {
                return false;
            }

            var bar = chart.Bars[barIndex!.Value];
            args.Tooltip.SetText($"{bar.Title}: {bar.ValueText}");

            return true;
        };

        return area;
    }

    private static int? FindBarAt(int x, int width, int barCount)
    {
        if (barCount == 0 || width <= 0)
        {
            return null;
        }

        var slotWidth = (double)width / barCount;

        return (int)(x / slotWidth);
    }

    private void DrawBars(Cairo.Context context, int width, ActivityChart chart)
    {
        var barCount = chart.Bars.Count;

        if (barCount == 0)
        {
            return;
        }

        var gap = barCount > 12 ? 2.0 : 8.0;
        var slotWidth = (double)width / barCount;
        var barWidth = Math.Max(1, slotWidth - gap);
        var labelEvery = Math.Max(1, barCount / 8);

        Theme.Ghost.Use(context);
        context.Rectangle(0, ChartHeight, width, 1);
        context.Fill();

        context.SelectFontFace("sans-serif", Cairo.FontSlant.Normal, Cairo.FontWeight.Normal);
        context.SetFontSize(11);

        for (var index = 0; index < barCount; index++)
        {
            var bar = chart.Bars[index];
            var left = (index * slotWidth) + (gap / 2);
            var barHeight = MeasureBarHeight(bar.Value, chart.ScaleTop);

            if (barHeight > 0)
            {
                Theme.Accent.Use(context);
                context.Rectangle(left, ChartHeight - barHeight, barWidth, barHeight);
                context.Fill();
            }

            var showsLabel = index % labelEvery == 0;

            if (showsLabel)
            {
                Theme.Muted.Use(context);
                context.TextExtents(bar.AxisLabel, out var extents);
                var labelLeft = left + (barWidth / 2) - (extents.Width / 2);
                context.MoveTo(labelLeft, ChartHeight + AxisHeight - 6);
                context.ShowText(bar.AxisLabel);
            }
        }
    }

    /// <summary>Bars with any value at all stay visible, however small next to the tallest.</summary>
    private static double MeasureBarHeight(double value, double scaleTop)
    {
        if (value <= 0 || scaleTop <= 0)
        {
            return 0;
        }

        var share = value / scaleTop;

        return Math.Max(3, share * ChartHeight);
    }
}
