using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// How learning is going: totals, retention and accuracy, activity over time, progress per JLPT
/// level, upcoming reviews, the strength of each skill, and the characters that are hardest.
/// Every number comes from the saved review history.
/// </summary>
public sealed class ProgressView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Progress";

    private const int ChartHeight = 160;
    private const int AxisHeight = 22;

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
        SetContent(Ui.Page(CreateContent(statistics), 820));
    }

    private Gtk.Box CreateContent(StatisticsState statistics)
    {
        var column = Ui.Column(Theme.Gap * 2);
        column.Append(CreateTotals(statistics.Totals));

        if (statistics.Coverage is StatisticsCoverage coverage)
        {
            var rings = Ui.WrappingRow(24);
            rings.Append(CoverageRing("Characters", coverage.LearnedCharacterCount, coverage.CharacterCount, "learned, of every kanji and kana"));
            rings.Append(CoverageRing("Words You Can Read", coverage.ReadableWordCount, coverage.WordCount, "with every character learned"));
            column.Append(rings);
        }

        column.Append(CreateStudyDays(statistics));
        column.Append(CreateChartSection(statistics.Chart));
        column.Append(CreateLevels(statistics.Levels));
        if (CreateTomorrow(statistics.Forecast) is { } tomorrow)
        {
            column.Append(tomorrow);
        }

        column.Append(CreateSkills(statistics.Skills));
        column.Append(CreateDifficultCharacters(statistics.DifficultCharacters));
        column.Append(CreateTraps(statistics.Traps));

        return column;
    }

    private static Gtk.Box CreateSection(string title, Gtk.Widget content)
    {
        var heading = Ui.Text(title, "body-large");
        heading.AddCssClass("heading");

        return Ui.Column(10, heading, content);
    }

    private static string Format(int number) => number.ToString(CultureInfo.CurrentCulture);

    // Totals

    private static Gtk.FlowBox CreateTotals(StatisticsTotals totals)
    {
        var figures = Ui.WrappingRow(36, centersLines: true);
        figures.Append(CreateFigure(Format(totals.LearnedCount), "learned", $"{totals.StartedCount} started"));
        figures.Append(CreateFigure(Format(totals.ReviewCount), "answers", ""));
        figures.Append(CreateFigure(totals.RetentionText, "retention", "remembered when due"));
        figures.Append(CreateFigure(totals.AccuracyText, "accuracy", "of all answers"));
        figures.Append(CreateFigure(totals.TimeText, "study time", ""));

        return figures;
    }

    private static Gtk.Box CreateFigure(string value, string label, string detail)
    {
        var column = Ui.Column(0, Ui.Text(value, "headline-text"), Ui.Muted(label));

        if (detail != "")
        {
            column.Append(Ui.Muted(detail, "caption-text"));
        }

        return column;
    }

    // Coverage

    /// <summary>A share of what AKARUI teaches: a ring with the percentage in it, and how many of how many.</summary>
    private Gtk.Widget CoverageRing(string title, int count, int total, string detail)
    {
        var share = total == 0 ? 0 : (double)count / total;
        var percent = share * 100;
        // Whole percentages, with one decimal while it is under one percent but not nothing.
        var percentText = percent is > 0 and < 1 ? $"{percent.ToString("0.0", CultureInfo.InvariantCulture)}%" : $"{(int)percent}%";

        var ring = Gtk.DrawingArea.New();
        ring.SetContentWidth(76);
        ring.SetContentHeight(76);
        ring.SetDrawFunc((_, context, width, height) =>
        {
            const double stroke = 8;
            var radius = Math.Min(width, height) / 2.0 - stroke / 2;
            var centerX = width / 2.0;
            var centerY = height / 2.0;
            context.LineWidth = stroke;
            Theme.Ghost.Use(context);
            context.Arc(centerX, centerY, radius, 0, 2 * Math.PI);
            context.Stroke();

            // From the top, clockwise; a little arc shows as soon as anything is learned.
            if (count > 0)
            {
                var sweep = Math.Max(0.02, Math.Min(1, share)) * 2 * Math.PI;
                context.LineCap = Cairo.LineCap.Round;
                Theme.Good.Use(context);
                context.Arc(centerX, centerY, radius, -Math.PI / 2, -Math.PI / 2 + sweep);
                context.Stroke();
            }
        });

        var value = Ui.Centered(Ui.Text(percentText, "coverage-value"));
        value.SetValign(Gtk.Align.Center);
        var overlay = Gtk.Overlay.New();
        overlay.SetChild(ring);
        overlay.AddOverlay(value);
        overlay.SetValign(Gtk.Align.Center);

        var titleLabel = Ui.Text(title, "heading");
        var counts = Ui.Text($"{count.ToString("N0", CultureInfo.InvariantCulture)} of {total.ToString("N0", CultureInfo.InvariantCulture)}");
        var text = Ui.Column(3, titleLabel, counts, Ui.Muted(detail, "caption-text"));
        text.SetValign(Gtk.Align.Center);

        var row = Ui.Row(16, overlay, text);
        row.SetTooltipText($"{title}: {percentText}, {count} of {total} {detail}");

        return row;
    }

    // Study days

    private Gtk.Box CreateStudyDays(StatisticsState statistics)
    {
        var years = statistics.ActivityYears ?? [];
        var labels = new[] { "Past Year" }.Concat(years.Select(year => year.ToString(CultureInfo.InvariantCulture))).ToArray();
        var yearMenu = Gtk.DropDown.NewFromStrings(labels);
        var chosenIndex = squaresYear is int year ? years.ToList().IndexOf(year) + 1 : 0;
        yearMenu.SetSelected((uint)Math.Max(0, chosenIndex));
        yearMenu.SetTooltipText("Year");
        yearMenu.SetValign(Gtk.Align.Center);
        yearMenu.OnNotify += async (sender, args) =>
        {
            if (args.Pspec.GetName() != "selected")
            {
                return;
            }

            var index = (int)yearMenu.GetSelected();
            await ChangeChartAsync(() => squaresYear = index > 0 && index <= years.Count ? years[index - 1] : null);
        };

        var heading = Ui.Text("Study Days", "body-large");
        heading.AddCssClass("heading");
        heading.SetHexpand(true);
        var headingRow = Ui.Row(12, heading, yearMenu);

        var calendar = new ActivityCalendar(statistics.Activity, squaresYear?.ToString(CultureInfo.InvariantCulture) ?? "the past year", Theme);

        return Ui.Column(10, headingRow, calendar.Widget);
    }

    // Activity chart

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
    private Gtk.Widget CreateChartDays()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var latestName = range switch { "month" => "Last 30 Days", "year" => "Last 12 Months", _ => "Last 7 Days" };

        var content = Adw.ButtonContent.New();
        content.SetIconName(Ui.Icons.Calendar);
        content.SetLabel(chartDays is { } shown ? DaysText(shown) : latestName);
        var picker = Gtk.MenuButton.New();
        picker.SetChild(content);
        picker.SetTooltipText("Days for the Chart");
        picker.SetPopover(CreateDaysPopover(today));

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
                _ = ChangeChartAsync(() => chartDays = start <= end ? (start, end) : (end, start));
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

            hint.SetText(first is null ? "Click the first day." : last is null ? "Now click the last day." : DaysText(first.Value <= last.Value ? (first.Value, last.Value) : (last.Value, first.Value)));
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

    // Levels, forecast, skills

    private static Gtk.Box CreateLevels(IReadOnlyList<LevelProgress> levels)
    {
        var rows = Ui.Column(10);

        foreach (var level in levels)
        {
            var hasCharacters = level.TotalCount > 0;
            var learnedShare = hasCharacters ? (double)level.LearnedCount / level.TotalCount : 0;
            var detail = $"{level.LearnedCount} learned · {level.StartedCount} started · {level.TotalCount} in all";
            rows.Append(CreateBarRow(level.Name, learnedShare, detail));
        }

        return CreateSection("By JLPT level", rows);
    }

    private static Gtk.Box CreateBarRow(string name, double share, string detail)
    {
        // The name and the figures above the bar, so that the row fits a narrow window too.
        var nameText = Ui.Text(name);
        nameText.SetHexpand(true);
        nameText.SetEllipsize(Pango.EllipsizeMode.End);

        var detailText = Ui.Muted(detail, "caption-text");
        detailText.SetEllipsize(Pango.EllipsizeMode.Start);
        detailText.SetValign(Gtk.Align.Baseline);

        var bar = Gtk.ProgressBar.New();
        bar.SetFraction(share);
        bar.SetHexpand(true);
        bar.SetTooltipText($"{name}: {detail}");

        return Ui.Column(6, Ui.Row(14, nameText, detailText), bar);
    }

    /// <summary>What tomorrow brings, only when it brings something: the sessions choose the reviews
    /// themselves, so a week of counts would be more than anyone needs.</summary>
    private static Gtk.Label? CreateTomorrow(IReadOnlyList<ForecastDay> forecast)
    {
        var count = forecast.Count > 1 ? forecast[1].Count : 0;
        return count > 0 ? Ui.Text($"Tomorrow: {Format(count)} {(count == 1 ? "character" : "characters")} to review") : null;
    }

    private static Gtk.Box CreateSkills(IReadOnlyList<SkillStrength> skills)
    {
        var rows = Ui.Column(10);

        foreach (var skill in skills)
        {
            var percentage = Math.Round(skill.Strength * 100);
            rows.Append(CreateBarRow(skill.Name, skill.Strength, $"{percentage}% average strength"));
        }

        return CreateSection("Skills", rows);
    }

    // Difficult characters and traps

    private Gtk.Box CreateDifficultCharacters(IReadOnlyList<DifficultCharacter> characters)
    {
        if (characters.Count == 0)
        {
            return CreateSection("Hardest characters", Ui.Muted("None yet. Characters you miss often will be listed here."));
        }

        var list = Ui.WrappingRow(10);

        foreach (var character in characters)
        {
            var symbol = Ui.Centered(Ui.Japanese(character.Symbol, Theme, 34));
            var missCount = Ui.Centered(Ui.Muted($"{character.MissCount} missed", "caption-text"));

            var button = Gtk.Button.New();
            button.SetChild(Ui.Column(0, symbol, missCount));
            button.AddCssClass("tile");
            button.SetTooltipText($"Weakest: {character.WeakestSkill}");
            button.OnClicked += async (_, _) => await Navigator.OpenCharacterAsync(character.Symbol);
            list.Append(button);
        }

        var hardestSymbols = characters.Select(character => character.Symbol).ToList();
        var studyButton = Ui.QuietButton("Study these now", () => Navigator.StartSession(hardestSymbols));
        studyButton.SetHalign(Gtk.Align.Start);

        return CreateSection("Hardest characters", Ui.Column(12, list, studyButton));
    }

    private static Gtk.Box CreateTraps(IReadOnlyList<TrapCount> traps)
    {
        var rows = Ui.Column(12);

        foreach (var trap in traps)
        {
            var title = Ui.Text($"{trap.Name} · {trap.Count}×");
            title.AddCssClass("heading");
            rows.Append(Ui.Column(2, title, Ui.Muted(trap.Advice)));
        }

        if (traps.Count == 0)
        {
            rows.Append(Ui.Muted("No pattern in your mistakes yet."));
        }

        return CreateSection("Common mistakes", rows);
    }
}
