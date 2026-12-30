import SwiftUI

/// What the learner chose to see in the Progress section.
struct StatisticsChoices: Equatable {
    /// What the activity chart counts: "time", "answers" or "learned".
    var chartMeasure = "time"
    /// The latest days the chart shows: "week", "month" or "year".
    var chartPeriod = "week"
    /// Days the learner picked for the chart, on the Mac; nil shows the latest `chartPeriod`.
    var chosenChartDays: ChartDays?
    /// The calendar year the study-day squares show; nil shows the past year up to today.
    var studyDaysYear: Int?
    /// A window-local disclosure choice, not a reason to reload statistics.
    var levelsExpanded = true

    /// Changes whenever the engine must be asked again.
    var reloadKey: String {
        let chosenDaysKey = chosenChartDays.map { DayKey.make($0.first) + DayKey.make($0.last) } ?? ""
        return "\(chartMeasure)|\(chartPeriod)|\(chosenDaysKey)|\(studyDaysYear ?? 0)"
    }

    /// The `statistics` request for the engine.
    var engineRequest: [String: JSONValue] {
        var request: [String: JSONValue] = ["metric": .string(chartMeasure), "range": .string(chartPeriod)]
        if let chosenChartDays {
            request["chartStart"] = .string(DayKey.make(chosenChartDays.first))
            request["chartEnd"] = .string(DayKey.make(chosenChartDays.last))
        }
        // A whole year of squares: a calendar year, or the last 53 weeks.
        if let studyDaysYear {
            request["squaresYear"] = .number(Double(studyDaysYear))
        } else {
            request["squaresWeeks"] = .number(53)
        }
        return request
    }
}

/// The loaded statistics, section by section.
struct StatisticsContent: View {
    let statistics: StatisticsState
    @Binding var choices: StatisticsChoices

    var body: some View {
        TotalsSection(totals: statistics.totals)
        Text(statistics.streakText).font(.callout).foregroundStyle(.secondary)
        Text("\(statistics.knownWordCount) words recalled on different days").foregroundStyle(.secondary)
        if let coverage = statistics.coverage {
            CoverageSection(coverage: coverage)
        }
        StudyDaysSection(statistics: statistics, year: $choices.studyDaysYear)
        ActivityChartSection(chart: statistics.chart, choices: $choices)
        LevelsSection(levels: statistics.levels, isExpanded: $choices.levelsExpanded)
        TomorrowsReviewsLine(forecast: statistics.forecast)
        SkillsSection(skills: statistics.skills)
        DifficultCharactersSection(characters: statistics.difficultCharacters)
        CommonMixUpsSection(mixUps: statistics.traps)
    }
}
