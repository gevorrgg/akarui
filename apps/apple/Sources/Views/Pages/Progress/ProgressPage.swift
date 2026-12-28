import SwiftUI

/// The Progress page: statistics that answer real questions — how much is known, how well it is
/// remembered, and what is hard.
///
/// The page asks the engine for its statistics, and asks again whenever progress changes or the
/// learner chooses other days, another measure or another year.
struct ProgressPage: View {
    @Environment(AppState.self) private var state
    @State private var choices = StatisticsChoices()
    @State private var statistics: Loaded<StatisticsState> = .loading

    init(initial: StatisticsState? = nil) {
        if let initial { _statistics = State(initialValue: .ready(initial)) }
    }

    var body: some View {
        LoadedView(loaded: statistics) { loadedStatistics in
            StatisticsContent(statistics: loadedStatistics, choices: $choices)
        }
        .task(id: "\(state.progressVersion)|\(state.marks.difficultyRevision)|\(choices.reloadKey)") {
            await loadStatistics()
        }
    }

    private func loadStatistics() async {
        let request = choices.engineRequest
        let loaded = await Loaded.run { try await state.engine.statistics(request) }

        // A failed reload keeps the statistics already shown.
        let alreadyShowsStatistics = statistics.value != nil
        if case .failed = loaded, alreadyShowsStatistics {
            return
        }
        if !Task.isCancelled { statistics = loaded }
    }
}

/// What the learner chose to see on the Progress page.
struct StatisticsChoices: Equatable {
    /// What the activity chart counts: "time", "answers" or "learned".
    var chartMeasure = "time"
    /// The latest days the chart shows: "week", "month" or "year".
    var chartPeriod = "week"
    /// Days the learner picked for the chart, on the Mac; nil shows the latest `chartPeriod`.
    var chosenChartDays: ChartDays?
    /// The calendar year the study-day squares show; nil shows the past year up to today.
    var studyDaysYear: Int?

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
private struct StatisticsContent: View {
    let statistics: StatisticsState
    @Binding var choices: StatisticsChoices
    #if os(iOS)
    @Environment(Navigator.self) private var navigator
    @Environment(\.isShownPage) private var isShown
    #endif

    var body: some View {
        #if os(iOS)
        ScrollViewReader { scroller in
            sections
                .task(id: isShown && navigator.pendingStudyDays) {
                    guard isShown, navigator.pendingStudyDays else { return }
                    choices.studyDaysYear = nil
                    scroller.scrollTo(StudyDaysSection.anchor, anchor: .top)
                    navigator.pendingStudyDays = false
                }
        }
        #else
        sections
        #endif
    }

    private var sections: some View {
        Page {
            TotalsSection(totals: statistics.totals)
            Text(statistics.streakText).font(.callout).foregroundStyle(.secondary)
            Text("\(statistics.knownWordCount) words recalled on different days").foregroundStyle(.secondary)
            if !statistics.examHistory.isEmpty { ExamHistory(records: statistics.examHistory) }
            if let coverage = statistics.coverage {
                CoverageSection(coverage: coverage)
            }
            StudyDaysSection(statistics: statistics, year: $choices.studyDaysYear)
            ActivityChartSection(chart: statistics.chart, choices: $choices)
            LevelsSection(levels: statistics.levels)
            TomorrowsReviewsLine(forecast: statistics.forecast)
            SkillsSection(skills: statistics.skills)
            DifficultCharactersSection(characters: statistics.difficultCharacters)
            CommonMixUpsSection(mixUps: statistics.traps)
        }
    }
}
