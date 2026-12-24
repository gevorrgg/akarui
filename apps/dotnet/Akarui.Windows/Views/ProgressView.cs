using System.Globalization;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Akarui.Windows.Views;

/// <summary>
/// How learning is going: totals, retention and accuracy, activity over time, progress per JLPT
/// level, upcoming reviews, the strength of each skill, and the characters that are hardest.
/// Every number comes from the saved review history.
/// </summary>
public sealed class ProgressView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const double ChartHeight = 160;

    // Kept while the app runs, so that coming back to Progress shows what was chosen.
    private static string metric = "time";
    private static string range = "week";
    private static (DateOnly First, DateOnly Last)? chartDays;
    private static int? squaresYear;

    public override async Task LoadAsync()
    {
        var request = new Dictionary<string, object?> { ["metric"] = metric, ["range"] = range };

        if (chartDays is var (first, last))
        {
            request["chartStart"] = first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            request["chartEnd"] = last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        // A whole year of squares: a calendar year, or the last 53 weeks.
        if (squaresYear is int year)
        {
            request["squaresYear"] = year;
        }
        else
        {
            request["squaresWeeks"] = 53;
        }

        var statistics = await App.Engine.SendAsync<StatisticsState>("statistics", request);
        Content = CreatePage(CreateContent(statistics), 820);
    }

    private StackPanel CreateContent(StatisticsState statistics)
    {
        var column = Ui.Column(Theme.Gap * 2);
        column.Children.Add(CreateTotals(statistics.Totals));

        if (statistics.Coverage is StatisticsCoverage coverage)
        {
            var rings = new WrapPanel { Spacing = 24, LineSpacing = 16 };
            rings.Children.Add(CoverageRing("Characters", coverage.LearnedCharacterCount, coverage.CharacterCount, "learned, of every kanji and kana"));
            rings.Children.Add(CoverageRing("Words You Can Read", coverage.ReadableWordCount, coverage.WordCount, "with every character learned"));
            column.Children.Add(rings);
        }

        column.Children.Add(CreateStudyDays(statistics));
        column.Children.Add(CreateChartSection(statistics.Chart));
        column.Children.Add(CreateLevels(statistics.Levels));
        column.Children.Add(CreateForecast(statistics.Forecast));
        column.Children.Add(CreateSkills(statistics.Skills));
        column.Children.Add(CreateDifficultCharacters(statistics.DifficultCharacters));
        column.Children.Add(CreateTraps(statistics.Traps));

        return column;
    }

    private static Grid CreateSection(string title, UIElement content, Theme theme)
    {
        var section = new Grid { RowSpacing = 10 };
        section.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        section.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var heading = Ui.Heading(title, theme, Ui.BodyLargeSize);
        Grid.SetRow((FrameworkElement)content, 1);
        section.Children.Add(heading);
        section.Children.Add(content);

        return section;
    }

    private static string Format(int number) => number.ToString(CultureInfo.CurrentCulture);

    // Totals

    private WrapPanel CreateTotals(StatisticsTotals totals)
    {
        var figures = new WrapPanel { Spacing = 36, CentersLines = true };
        figures.Children.Add(CreateFigure(Format(totals.LearnedCount), "learned", $"{totals.StartedCount} started"));
        figures.Children.Add(CreateFigure(Format(totals.ReviewCount), "answers", ""));
        figures.Children.Add(CreateFigure(totals.RetentionText, "retention", "remembered when due"));
        figures.Children.Add(CreateFigure(totals.AccuracyText, "accuracy", "of all answers"));
        figures.Children.Add(CreateFigure(totals.TimeText, "study time", ""));

        return figures;
    }

    private StackPanel CreateFigure(string value, string label, string detail)
    {
        var valueText = Ui.Text(value, Theme, Ui.HeadlineSize);
        valueText.FontWeight = FontWeights.SemiBold;
        var column = Ui.Column(0, valueText, Ui.Muted(label, Theme));

        if (detail != "")
        {
            column.Children.Add(Ui.Muted(detail, Theme, Ui.CaptionSize));
        }

        return column;
    }

    // Coverage

    /// <summary>A share of what AKARUI teaches: a ring with the percentage in it, and how many of how many.</summary>
    private StackPanel CoverageRing(string title, int count, int total, string detail)
    {
        const double size = 76;
        const double stroke = 8;
        var share = total == 0 ? 0 : (double)count / total;
        var percent = share * 100;
        // Whole percentages, with one decimal while it is under one percent but not nothing.
        var percentText = percent is > 0 and < 1 ? $"{percent.ToString("0.0", CultureInfo.InvariantCulture)}%" : $"{(int)percent}%";

        var ring = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        ring.Children.Add(new Ellipse { Stroke = new SolidColorBrush(Theme.Ghost), StrokeThickness = stroke });

        // From the top, clockwise; a little arc shows as soon as anything is learned.
        if (count > 0)
        {
            var sweep = Math.Max(0.02, Math.Min(1, share));

            if (sweep >= 0.9999)
            {
                ring.Children.Add(new Ellipse { Stroke = new SolidColorBrush(Theme.Good), StrokeThickness = stroke });
            }
            else
            {
                var radius = size / 2 - stroke / 2;
                var angle = sweep * 2 * Math.PI;
                var center = size / 2;
                var figure = new PathFigure { StartPoint = new Point(center, center - radius), IsClosed = false };
                figure.Segments.Add(new ArcSegment
                {
                    Point = new Point(center + radius * Math.Sin(angle), center - radius * Math.Cos(angle)),
                    Size = new Size(radius, radius),
                    SweepDirection = SweepDirection.Clockwise,
                    IsLargeArc = sweep > 0.5,
                });
                var geometry = new PathGeometry();
                geometry.Figures.Add(figure);
                ring.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
                {
                    Data = geometry,
                    Stroke = new SolidColorBrush(Theme.Good),
                    StrokeThickness = stroke,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                });
            }
        }

        var value = Ui.Text(percentText, Theme, Ui.BodyLargeSize);
        value.FontWeight = FontWeights.SemiBold;
        value.HorizontalAlignment = HorizontalAlignment.Center;
        value.VerticalAlignment = VerticalAlignment.Center;
        ring.Children.Add(value);

        var titleText = Ui.Text(title, Theme);
        titleText.FontWeight = FontWeights.SemiBold;
        var counts = Ui.Text($"{count.ToString("N0", CultureInfo.InvariantCulture)} of {total.ToString("N0", CultureInfo.InvariantCulture)}", Theme);
        var text = Ui.Column(3, titleText, counts, Ui.Muted(detail, Theme, Ui.CaptionSize));
        text.VerticalAlignment = VerticalAlignment.Center;

        var row = Ui.Row(16, ring, text);
        var description = $"{title}: {percentText}, {count} of {total} {detail}";
        ToolTipService.SetToolTip(row, description);
        AutomationProperties.SetName(row, description);

        return row;
    }

    // Study days

    private Grid CreateStudyDays(StatisticsState statistics)
    {
        var years = statistics.ActivityYears ?? [];
        var yearMenu = new ComboBox { VerticalAlignment = VerticalAlignment.Center, MinWidth = 120 };
        yearMenu.Items.Add("Past Year");

        foreach (var year in years)
        {
            yearMenu.Items.Add(year.ToString(CultureInfo.InvariantCulture));
        }

        var chosenIndex = squaresYear is int chosenYear ? years.ToList().IndexOf(chosenYear) + 1 : 0;
        yearMenu.SelectedIndex = Math.Max(0, chosenIndex);
        AutomationProperties.SetName(yearMenu, "Year");
        ToolTipService.SetToolTip(yearMenu, "Year");
        yearMenu.SelectionChanged += async (_, _) =>
        {
            var index = yearMenu.SelectedIndex;
            await ChangeChartAsync(() => squaresYear = index > 0 && index <= years.Count ? years[index - 1] : null);
        };

        var heading = Ui.Heading("Study Days", Theme, Ui.BodyLargeSize);
        heading.VerticalAlignment = VerticalAlignment.Center;
        var headingRow = new Grid { ColumnSpacing = 12 };
        headingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(yearMenu, 1);
        headingRow.Children.Add(heading);
        headingRow.Children.Add(yearMenu);

        var calendar = new ActivityCalendar(statistics.Activity, squaresYear?.ToString(CultureInfo.InvariantCulture) ?? "the past year", Theme);

        var section = new Grid { RowSpacing = 10 };
        section.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        section.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(calendar, 1);
        section.Children.Add(headingRow);
        section.Children.Add(calendar);

        return section;
    }

    // Activity chart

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

    /// <summary>"17–23 Dec 2026", "24 Nov – 23 Dec 2026", "29 Dec 2025 – 4 Jan 2026", "Thu 10 Dec 2026"</summary>
    private static string DaysText((DateOnly First, DateOnly Last) days)
    {
        var (first, last) = days;
        var culture = CultureInfo.InvariantCulture;
        var lastText = last.ToString("d MMM yyyy", culture);

        if (first == last)
        {
            return last.ToString("ddd d MMM yyyy", culture);
        }

        if (first.Year == last.Year && first.Month == last.Month)
        {
            return $"{first.Day}–{lastText}";
        }

        return first.Year == last.Year ? $"{first.ToString("d MMM", culture)} – {lastText}" : $"{first.ToString("d MMM yyyy", culture)} – {lastText}";
    }

    /// <summary>
    /// The chart's days: the latest ones, or a first and last day chosen on a calendar, with arrows that
    /// move chosen days back or forward by their own length, never past today.
    /// </summary>
    private StackPanel CreateChartDays()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var latestName = range switch { "month" => "Last 30 Days", "year" => "Last 12 Months", _ => "Last 7 Days" };
        var label = chartDays is { } shown ? DaysText(shown) : latestName;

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
            void Move(int steps)
            {
                var length = (days.Last.DayNumber - days.First.DayNumber + 1) * steps;
                var first = days.First.AddDays(length);
                var last = days.Last.AddDays(length);

                if (last > today)
                {
                    first = first.AddDays(-(last.DayNumber - today.DayNumber));
                    last = today;
                }

                _ = ChangeChartAsync(() => chartDays = (first, last));
            }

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
                _ = ChangeChartAsync(() => chartDays = start <= end ? (start, end) : (end, start));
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
            hint.Text = first is null ? "Click the first day." : last is null ? "Now click the last day." : DaysText(first.Value <= last.Value ? (first.Value, last.Value) : (last.Value, first.Value));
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

    // Levels, forecast, skills

    private Grid CreateLevels(IReadOnlyList<LevelProgress> levels)
    {
        var rows = Ui.Column(10);

        foreach (var level in levels)
        {
            var learnedShare = level.TotalCount > 0 ? (double)level.LearnedCount / level.TotalCount : 0;
            var detail = $"{level.LearnedCount} learned · {level.StartedCount} started · {level.TotalCount} in all";
            rows.Children.Add(CreateBarRow(level.Name, learnedShare, detail));
        }

        return CreateSection("By JLPT level", rows, Theme);
    }

    private Grid CreateBarRow(string name, double share, string detail)
    {
        // The name and the figures above the bar, so that the row fits a narrow window too.
        var row = new Grid { ColumnSpacing = 14, RowSpacing = 6 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var nameText = Ui.Text(name, Theme);
        nameText.TextTrimming = TextTrimming.CharacterEllipsis;
        nameText.TextWrapping = TextWrapping.NoWrap;
        var detailText = Ui.Muted(detail, Theme, Ui.CaptionSize);
        detailText.TextTrimming = TextTrimming.CharacterEllipsis;
        detailText.TextWrapping = TextWrapping.NoWrap;
        detailText.VerticalAlignment = VerticalAlignment.Bottom;
        var bar = new ProgressBar { Minimum = 0, Maximum = 1, Value = share };
        AutomationProperties.SetName(bar, $"{name}: {detail}");
        ToolTipService.SetToolTip(bar, $"{name}: {detail}");

        Grid.SetColumn(detailText, 1);
        Grid.SetRow(bar, 1);
        Grid.SetColumnSpan(bar, 2);
        row.Children.Add(nameText);
        row.Children.Add(detailText);
        row.Children.Add(bar);

        return row;
    }

    private Grid CreateForecast(IReadOnlyList<ForecastDay> forecast)
    {
        var days = new WrapPanel { Spacing = 20 };

        foreach (var day in forecast)
        {
            var count = Ui.Text(Format(day.Count), Theme, Ui.TitleSize);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            var label = Ui.Muted(day.Label, Theme, Ui.CaptionSize);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            days.Children.Add(Ui.Column(0, count, label));
        }

        return CreateSection("Reviews coming up", days, Theme);
    }

    private Grid CreateSkills(IReadOnlyList<SkillStrength> skills)
    {
        var rows = Ui.Column(10);

        foreach (var skill in skills)
        {
            var percentage = Math.Round(skill.Strength * 100);
            rows.Children.Add(CreateBarRow(skill.Name, skill.Strength, $"{percentage}% average strength"));
        }

        return CreateSection("Skills", rows, Theme);
    }

    // Difficult characters and traps

    private Grid CreateDifficultCharacters(IReadOnlyList<DifficultCharacter> characters)
    {
        if (characters.Count == 0)
        {
            return CreateSection("Hardest characters", Ui.Muted("None yet. Characters you miss often will be listed here.", Theme), Theme);
        }

        var list = new WrapPanel { Spacing = 10 };

        foreach (var character in characters)
        {
            var content = Ui.Column(0, Ui.Centered(Ui.Japanese(character.Symbol, Theme, 34)), Ui.Centered(Ui.Muted($"{character.MissCount} missed", Theme, Ui.CaptionSize)));
            var button = new Button
            {
                Content = content,
                Background = new SolidColorBrush(Theme.Surface),
                CornerRadius = new CornerRadius(Theme.ControlRadius),
                Padding = new Thickness(14, 6, 14, 8),
            };

            ToolTipService.SetToolTip(button, $"Weakest: {character.WeakestSkill}");
            AutomationProperties.SetName(button, $"{character.Symbol}, missed {character.MissCount} times");
            button.Click += async (_, _) => await Navigator.OpenCharacterAsync(character.Symbol);
            list.Children.Add(button);
        }

        var studyButton = Ui.QuietButton("Study these now", (_, _) => Navigator.StartSession(characters.Select(character => character.Symbol).ToList()));

        return CreateSection("Hardest characters", Ui.Column(12, list, studyButton), Theme);
    }

    private Grid CreateTraps(IReadOnlyList<TrapCount> traps)
    {
        var rows = Ui.Column(12);

        foreach (var trap in traps)
        {
            var title = Ui.Text($"{trap.Name} · {trap.Count}×", Theme);
            title.FontWeight = FontWeights.SemiBold;
            rows.Children.Add(Ui.Column(2, title, Ui.Muted(trap.Advice, Theme)));
        }

        if (traps.Count == 0)
        {
            rows.Children.Add(Ui.Muted("No pattern in your mistakes yet.", Theme));
        }

        return CreateSection("Common mistakes", rows, Theme);
    }
}
