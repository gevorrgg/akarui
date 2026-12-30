using System.Globalization;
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
using Windows.Foundation;

namespace Akarui.Windows.Views;

/// <summary>
/// How learning is going: totals, retention and accuracy, activity over time, progress per JLPT
/// level, upcoming reviews, the strength of each skill, and the characters that are hardest.
/// Every number comes from the saved review history. The activity chart is in ProfileView.ActivityChart.cs.
/// </summary>
public sealed partial class ProfileView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    // Kept while the app runs, so that coming back to Progress shows what was chosen.
    private static string metric = "time";
    private static string range = "week";
    private static ChartDays? chartDays;
    private static int? squaresYear;
    private static bool levelsExpanded = true;

    private (long Revision, long Minute)? prepared;
    private int latestRequest;

    public override async Task LoadAsync()
    {
        var stamp = (App.Engine.ProgressRevision, DateTimeOffset.Now.ToUnixTimeSeconds() / 60);
        if (prepared == stamp)
        {
            RestorePosition();
            return;
        }

        var ticket = ++latestRequest;
        var request = new Dictionary<string, object?> { ["metric"] = metric, ["range"] = range };

        if (chartDays is ChartDays days)
        {
            request["chartStart"] = days.First.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            request["chartEnd"] = days.Last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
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
        if (ticket != latestRequest) return;
        prepared = stamp;
        PresentProfile(statistics);
    }

    private StackPanel ProgressSections(StatisticsState statistics)
    {
        var column = Ui.Column(Theme.Gap * 2);
        column.Children.Add(CreateTotals(statistics.Totals));
        column.Children.Add(Ui.Text(statistics.StreakText, Theme));
        column.Children.Add(Ui.Text($"Known words: {statistics.KnownWordCount:N0}", Theme));

        if (statistics.Coverage is StatisticsCoverage coverage)
        {
            column.Children.Add(CoverageRings(coverage));
        }

        calendarSection = CreateStudyDays(statistics);
        column.Children.Add(calendarSection);
        column.Children.Add(CreateChartSection(statistics.Chart));
        column.Children.Add(CreateLevels(statistics.Levels));

        if (CreateTomorrow(statistics.Forecast) is { } tomorrow)
        {
            column.Children.Add(tomorrow);
        }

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

    private WrapPanel CoverageRings(StatisticsCoverage coverage)
    {
        var rings = new WrapPanel { Spacing = 24, LineSpacing = 16 };
        rings.Children.Add(CoverageRing("Characters", coverage.LearnedCharacterCount, coverage.CharacterCount, "learned, of every kanji and kana"));
        rings.Children.Add(CoverageRing("Words You Can Read", coverage.ReadableWordCount, coverage.WordCount, "with every character learned"));

        return rings;
    }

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

    // Levels, forecast, skills

    private Expander CreateLevels(IReadOnlyList<LevelProgress> levels)
    {
        var rows = Ui.Column(10);

        foreach (var level in levels)
        {
            var learnedShare = level.TotalCount > 0 ? (double)level.LearnedCount / level.TotalCount : 0;
            var detail = $"{level.LearnedCount} learned · {level.StartedCount} started · {level.TotalCount} in all";
            rows.Children.Add(CreateBarRow(level.Name, learnedShare, detail));
        }

        const string title = "Scripts and JLPT levels";
        var section = new Expander
        {
            Header = Ui.Heading(title, Theme, Ui.BodyLargeSize),
            Content = rows,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsExpanded = levelsExpanded,
        };
        AutomationProperties.SetName(section, title);
        section.RegisterPropertyChangedCallback(Expander.IsExpandedProperty, static (sender, _) =>
        {
            levelsExpanded = ((Expander)sender).IsExpanded;
        });

        return section;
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

    /// <summary>What tomorrow brings, only when it brings something: the sessions choose the reviews
    /// themselves, so a week of counts would be more than anyone needs.</summary>
    private TextBlock? CreateTomorrow(IReadOnlyList<ForecastDay> forecast)
    {
        var count = forecast.Count > 1 ? forecast[1].Count : 0;

        return count > 0 ? Ui.Text($"Tomorrow: {Format(count)} {(count == 1 ? "character" : "characters")} to review", Theme) : null;
    }

    private Grid CreateSkills(IReadOnlyList<SkillStrength> skills)
    {
        var rows = Ui.Column(10);

        foreach (var skill in skills)
        {
            var percentage = Math.Round(skill.Strength * 100);
            rows.Children.Add(CreateBarRow(skill.Name, skill.Strength, $"{percentage}% average strength"));
            if (!string.IsNullOrEmpty(skill.QuickId))
            {
                var practice = Ui.TextButton($"Practice {skill.Name}", (_, _) => Navigator.StartSession(focus: new SessionFocus(QuickId: skill.QuickId)));

                rows.Children.Add(practice);
            }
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
