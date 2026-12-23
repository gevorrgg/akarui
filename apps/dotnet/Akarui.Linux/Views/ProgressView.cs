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
    private const int ChartHeight = 160;
    private const int AxisHeight = 22;

    private string metric = "time";
    private string range = "week";

    public override async Task LoadAsync()
    {
        var statistics = await App.Engine.SendAsync<StatisticsState>("statistics", new { metric, range });
        SetContent(Ui.Page(CreateContent(statistics), 820));
    }

    private Gtk.Box CreateContent(StatisticsState statistics)
    {
        var column = Ui.Column(Theme.Gap * 2);
        column.Append(CreateTotals(statistics.Totals));
        column.Append(ActivitySquaresView.Create(statistics.Activity, Theme));
        column.Append(CreateChartSection(statistics.Chart));
        column.Append(CreateLevels(statistics.Levels));
        column.Append(CreateForecast(statistics.Forecast));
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

    // Activity chart

    private Gtk.Box CreateChartSection(ActivityChart chart)
    {
        Choice[] metrics = [CreateChoice("time", "Time"), CreateChoice("answers", "Answers"), CreateChoice("learned", "Learned")];
        Choice[] ranges = [CreateChoice("week", "Week"), CreateChoice("month", "Month"), CreateChoice("year", "Year")];

        var metricChoice = new SegmentedChoice("Measure", metrics, metric);
        metricChoice.Changed += async value => await ChangeChartAsync(() => metric = value);
        var rangeChoice = new SegmentedChoice("Period", ranges, range);
        rangeChoice.Changed += async value => await ChangeChartAsync(() => range = value);

        var choices = Ui.WrappingRow(12);
        choices.Append(metricChoice.Widget);
        choices.Append(rangeChoice.Widget);

        var total = Ui.Column(0, Ui.Text(chart.TotalText, "title-text"), Ui.Muted(chart.Caption, "caption-text"));
        var content = Ui.Column(12, choices, total, CreateBars(chart));

        return CreateSection("Activity", content);
    }

    private static Choice CreateChoice(string value, string label) => new(AkaruiJson.ToElement(value), label);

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
        var nameText = Ui.Text(name);
        nameText.SetSizeRequest(120, -1);

        var bar = Gtk.ProgressBar.New();
        bar.SetFraction(share);
        bar.SetHexpand(true);
        bar.SetValign(Gtk.Align.Center);
        bar.SetTooltipText($"{name}: {detail}");

        var detailText = Ui.Muted(detail, "caption-text");
        detailText.SetSizeRequest(260, -1);
        detailText.SetValign(Gtk.Align.Center);

        return Ui.Row(14, nameText, bar, detailText);
    }

    private static Gtk.Box CreateForecast(IReadOnlyList<ForecastDay> forecast)
    {
        var days = Ui.WrappingRow(20);

        foreach (var day in forecast)
        {
            var count = Ui.Centered(Ui.Text(Format(day.Count), "title-text"));
            var label = Ui.Centered(Ui.Muted(day.Label, "caption-text"));
            days.Append(Ui.Column(0, count, label));
        }

        return CreateSection("Reviews coming up", days);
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
