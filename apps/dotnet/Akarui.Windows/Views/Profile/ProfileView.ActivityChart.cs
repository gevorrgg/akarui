using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Akarui.Windows.Views;

/// <summary>
/// The Activity section of Progress: time, answers or learned characters as bars over the latest week,
/// month or year, or over days chosen on a calendar, which arrows move back and forward.
/// </summary>
public sealed partial class ProfileView
{
    private const double ChartHeight = 160;

    private Grid CreateChartSection(ActivityChart chart)
    {
        var metrics = new[] { CreateChoice("time", "Time"), CreateChoice("answers", "Answers"), CreateChoice("learned", "Learned") };
        var ranges = new[] { CreateChoice("week", "Week"), CreateChoice("month", "Month"), CreateChoice("year", "Year") };

        var metricChoice = new SegmentedChoice("Measure", metrics, metric, Theme);
        metricChoice.Changed += async value => await ChangeChartAsync(() => metric = value);
        var rangeChoice = new SegmentedChoice("Period", ranges, chartDays is null ? range : "", Theme);
        // Chosen days take the place of the latest week, month or year until one is chosen again.
        rangeChoice.Changed += async value => await ChangeChartAsync(() =>
        {
            range = value;
            chartDays = null;
        });

        var choices = new WrapPanel { Spacing = 12, LineSpacing = 8 };
        choices.Children.Add(metricChoice);
        choices.Children.Add(rangeChoice);

        var total = Ui.Text(chart.TotalText, Theme, Ui.TitleSize);
        total.FontWeight = FontWeights.SemiBold;
        var content = Ui.Column(12, choices, CreateChartDays(), Ui.Column(0, total, Ui.Muted(chart.Caption, Theme, Ui.CaptionSize)), CreateBars(chart));

        return CreateSection("Activity", content, Theme);
    }

    private static Choice CreateChoice(string value, string label) => new(AkaruiJson.ToElement(value), label);

    /// <summary>
    /// The chart's days: the latest ones, or a first and last day chosen on a calendar, with arrows that
    /// move chosen days back or forward by their own length, never past today.
    /// </summary>
    private StackPanel CreateChartDays()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var label = chartDays is { } shown ? shown.Text : ChartDays.LatestDaysName(range);

        var picker = new Button
        {
            Content = Ui.Row(8, Ui.Icon(Glyphs.Calendar, 14), new TextBlock { Text = label, FontSize = Ui.BodySize }),
            Padding = new Thickness(12, 6, 12, 7),
            CornerRadius = new CornerRadius(Theme.ControlRadius),
        };
        AutomationProperties.SetName(picker, $"Days for the Chart: {label}");
        ToolTipService.SetToolTip(picker, "Days for the Chart");
        picker.Flyout = CreateDaysFlyout(today);

        var row = Ui.Row(4, picker);

        if (chartDays is { } days)
        {
            void Move(int lengths) => _ = ChangeChartAsync(() => chartDays = days.MovedBy(lengths, today));

            var earlier = Ui.IconButton(Glyphs.Previous, "The Same Number of Days Before", (_, _) => Move(-1), 34);
            var later = Ui.IconButton(Glyphs.Next, "The Same Number of Days After", (_, _) => Move(1), 34);
            later.IsEnabled = days.Last < today;
            var latest = Ui.TextButton("Latest", (_, _) => _ = ChangeChartAsync(() => chartDays = null));
            row.Children.Add(earlier);
            row.Children.Add(later);
            row.Children.Add(latest);
        }

        return row;
    }

    /// <summary>A month calendar: the first click chooses the first day, the second the last; Show applies them.</summary>
    private Flyout CreateDaysFlyout(DateOnly today)
    {
        var flyout = new Flyout();
        DateOnly? first = chartDays?.First;
        DateOnly? last = chartDays?.Last;
        var isMarking = false;

        var calendar = new CalendarView
        {
            SelectionMode = CalendarViewSelectionMode.Multiple,
            MaxDate = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue)),
            FirstDayOfWeek = global::Windows.Globalization.DayOfWeek.Monday,
        };
        var hint = Ui.Muted("", Theme, Ui.CaptionSize);
        var show = Ui.PrimaryButton("Show", (_, _) =>
        {
            if (first is DateOnly start)
            {
                var end = last ?? start;
                flyout.Hide();
                _ = ChangeChartAsync(() => chartDays = ChartDays.Between(start, end));
            }
        });
        show.Padding = new Thickness(16, 6, 16, 7);

        void Mark()
        {
            isMarking = true;
            calendar.SelectedDates.Clear();

            if (first is DateOnly start)
            {
                var end = last ?? start;
                var (low, high) = start <= end ? (start, end) : (end, start);

                for (var day = low; day <= high; day = day.AddDays(1))
                {
                    calendar.SelectedDates.Add(new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue)));
                }
            }

            isMarking = false;
            hint.Text = ChartDays.PickingHint(first, last);
            show.IsEnabled = first is not null;
        }

        calendar.SelectedDatesChanged += (_, args) =>
        {
            if (isMarking)
            {
                return;
            }

            // A click adds a day, or takes one away when it was already marked: either way, it is the day clicked.
            var clicked = args.AddedDates.Concat(args.RemovedDates).Select(date => DateOnly.FromDateTime(date.Date)).FirstOrDefault();

            if (clicked == default || clicked > today)
            {
                return;
            }

            if (first is null || last is not null)
            {
                first = clicked;
                last = null;
            }
            else
            {
                last = clicked;
            }

            // Changing the selection while it is being changed is refused: mark the days just after.
            DispatcherQueue.TryEnqueue(Mark);
        };

        flyout.Opened += (_, _) =>
        {
            Mark();

            if (first is DateOnly shownDay)
            {
                calendar.SetDisplayDate(new DateTimeOffset(shownDay.ToDateTime(TimeOnly.MinValue)));
            }
        };

        var cancel = Ui.QuietButton("Cancel", (_, _) => flyout.Hide());
        cancel.Padding = new Thickness(16, 6, 16, 7);
        var buttons = Ui.Row(8, cancel, show);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var heading = Ui.Text("Days for the Chart", Theme);
        heading.FontWeight = FontWeights.SemiBold;
        flyout.Content = Ui.Column(10, heading, calendar, hint, buttons);

        return flyout;
    }

    private async Task ChangeChartAsync(Action change)
    {
        change();
        prepared = null;
        await LoadAsync();
    }

    private Grid CreateBars(ActivityChart chart)
    {
        var bars = new Grid { ColumnSpacing = chart.Bars.Count > 12 ? 2 : 8, Height = ChartHeight + 24 };
        var labelEvery = Math.Max(1, chart.Bars.Count / 8);
        AutomationProperties.SetName(bars, $"{chart.Caption}: {chart.TotalText}");

        for (var index = 0; index < chart.Bars.Count; index++)
        {
            var bar = chart.Bars[index];
            bars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var share = chart.ScaleTop > 0 ? bar.Value / chart.ScaleTop : 0;
            var barHeight = Math.Max(bar.Value > 0 ? 3 : 0, share * ChartHeight);
            var rectangle = new Rectangle
            {
                Height = barHeight,
                RadiusX = 3,
                RadiusY = 3,
                Fill = new SolidColorBrush(Theme.Accent),
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 22),
            };

            ToolTipService.SetToolTip(rectangle, $"{bar.Title}: {bar.ValueText}");
            Grid.SetColumn(rectangle, index);
            bars.Children.Add(rectangle);

            var showsLabel = index % labelEvery == 0;

            if (showsLabel)
            {
                var axisLabel = Ui.Muted(bar.AxisLabel, Theme, 11);
                axisLabel.VerticalAlignment = VerticalAlignment.Bottom;
                axisLabel.HorizontalAlignment = HorizontalAlignment.Center;
                axisLabel.TextWrapping = TextWrapping.NoWrap;
                Grid.SetColumn(axisLabel, index);
                bars.Children.Add(axisLabel);
            }
        }

        var baseline = new Rectangle { Height = 1, Fill = new SolidColorBrush(Theme.Ghost), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 21) };
        Grid.SetColumnSpan(baseline, Math.Max(1, chart.Bars.Count));
        bars.Children.Add(baseline);

        return bars;
    }
}
