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
/// How learning is going: totals, retention and accuracy, activity over time, progress per JLPT
/// level, upcoming reviews, the strength of each skill, and the characters that are hardest.
/// Every number comes from the saved review history.
/// </summary>
public sealed class ProgressView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const double ChartHeight = 160;

    private string metric = "time";
    private string range = "week";

    public override async Task LoadAsync()
    {
        var statistics = await App.Engine.SendAsync<StatisticsState>("statistics", new { metric, range });
        Content = CreatePage(CreateContent(statistics), 820);
    }

    private StackPanel CreateContent(StatisticsState statistics)
    {
        var column = Ui.Column(Theme.Gap * 2);
        column.Children.Add(CreateTotals(statistics.Totals));
        column.Children.Add(ActivitySquaresView.Create(statistics.Activity, Theme));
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

    // Totals

    private WrapPanel CreateTotals(StatisticsTotals totals)
    {
        var figures = new WrapPanel { Spacing = 36, CentersLines = true };
        figures.Children.Add(CreateFigure(totals.LearnedCount.ToString(), "learned", $"{totals.StartedCount} started"));
        figures.Children.Add(CreateFigure(totals.ReviewCount.ToString(), "answers", ""));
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

    // Activity chart

    private Grid CreateChartSection(ActivityChart chart)
    {
        var metrics = new[] { CreateChoice("time", "Time"), CreateChoice("answers", "Answers"), CreateChoice("learned", "Learned") };
        var ranges = new[] { CreateChoice("week", "Week"), CreateChoice("month", "Month"), CreateChoice("year", "Year") };

        var metricChoice = new SegmentedChoice("Measure", metrics, metric, Theme);
        metricChoice.Changed += async value => await ChangeChartAsync(() => metric = value);
        var rangeChoice = new SegmentedChoice("Period", ranges, range, Theme);
        rangeChoice.Changed += async value => await ChangeChartAsync(() => range = value);

        var choices = new WrapPanel { Spacing = 12 };
        choices.Children.Add(metricChoice);
        choices.Children.Add(rangeChoice);

        var total = Ui.Text(chart.TotalText, Theme, Ui.TitleSize);
        total.FontWeight = FontWeights.SemiBold;
        var content = Ui.Column(12, choices, Ui.Column(0, total, Ui.Muted(chart.Caption, Theme, Ui.CaptionSize)), CreateBars(chart));

        return CreateSection("Activity", content, Theme);
    }

    private static Choice CreateChoice(string value, string label) => new(AkaruiJson.ToElement(value), label);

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
        var row = new Grid { ColumnSpacing = 14 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });

        var nameText = Ui.Text(name, Theme);
        var bar = new ProgressBar { Minimum = 0, Maximum = 1, Value = share, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(bar, $"{name}: {detail}");
        var detailText = Ui.Muted(detail, Theme, Ui.CaptionSize);
        detailText.VerticalAlignment = VerticalAlignment.Center;

        Grid.SetColumn(bar, 1);
        Grid.SetColumn(detailText, 2);
        row.Children.Add(nameText);
        row.Children.Add(bar);
        row.Children.Add(detailText);

        return row;
    }

    private Grid CreateForecast(IReadOnlyList<ForecastDay> forecast)
    {
        var days = new WrapPanel { Spacing = 20 };

        foreach (var day in forecast)
        {
            var count = Ui.Text(day.Count.ToString(), Theme, Ui.TitleSize);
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
