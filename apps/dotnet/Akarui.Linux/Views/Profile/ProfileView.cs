using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// How learning is going: totals, retention and accuracy, activity over time, progress per JLPT
/// level, upcoming reviews, the strength of each skill, and the characters that are hardest.
/// Every number comes from the saved review history. The activity chart is in ProfileView.ActivityChart.cs.
/// </summary>
public sealed partial class ProfileView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Profile";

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

    private Gtk.Box ProgressSections(StatisticsState statistics)
    {
        var column = Ui.Column(Theme.Gap * 2);
        column.Append(CreateTotals(statistics.Totals));
        column.Append(Ui.Text(statistics.StreakText));
        column.Append(Ui.Text($"Known words: {statistics.KnownWordCount:N0}"));

        if (statistics.Coverage is StatisticsCoverage coverage)
        {
            column.Append(CoverageRings(coverage));
        }

        calendarSection = CreateStudyDays(statistics);
        column.Append(calendarSection);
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

    private Gtk.FlowBox CoverageRings(StatisticsCoverage coverage)
    {
        var rings = Ui.WrappingRow(24);
        rings.Append(CoverageRing("Characters", coverage.LearnedCharacterCount, coverage.CharacterCount, "learned, of every kanji and kana"));
        rings.Append(CoverageRing("Words You Can Read", coverage.ReadableWordCount, coverage.WordCount, "with every character learned"));

        return rings;
    }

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

    // Levels, forecast, skills

    private static Gtk.Expander CreateLevels(IReadOnlyList<LevelProgress> levels)
    {
        var rows = Ui.Column(10);
        rows.SetMarginTop(10);

        foreach (var level in levels)
        {
            var hasCharacters = level.TotalCount > 0;
            var learnedShare = hasCharacters ? (double)level.LearnedCount / level.TotalCount : 0;
            var detail = $"{level.LearnedCount} learned · {level.StartedCount} started · {level.TotalCount} in all";
            rows.Append(CreateBarRow(level.Name, learnedShare, detail));
        }

        var section = Gtk.Expander.New("Scripts and JLPT levels");
        section.GetLabelWidget()?.AddCssClass("body-large");
        section.GetLabelWidget()?.AddCssClass("heading");
        section.SetChild(rows);
        section.SetExpanded(levelsExpanded);
        section.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "expanded")
            {
                levelsExpanded = section.GetExpanded();
            }
        };

        return section;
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

    private Gtk.Box CreateSkills(IReadOnlyList<SkillStrength> skills)
    {
        var rows = Ui.Column(10);

        foreach (var skill in skills)
        {
            var percentage = Math.Round(skill.Strength * 100);
            rows.Append(CreateBarRow(skill.Name, skill.Strength, $"{percentage}% average strength"));
            if (!string.IsNullOrEmpty(skill.QuickId))
            {
                var practice = Ui.TextButton($"Practice {skill.Name}", () => Navigator.StartSession(focus: new SessionFocus(QuickId: skill.QuickId)));
                practice.SetHalign(Gtk.Align.Start);
                rows.Append(practice);
            }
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
