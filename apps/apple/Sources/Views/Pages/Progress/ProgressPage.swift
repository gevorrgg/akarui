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
    #if os(iOS)
    @Environment(\.akarui) private var appearance
    @Environment(\.horizontalSizeClass) private var widthClass
    @ScaledMetric(relativeTo: .body) private var minimumOverviewWidth: CGFloat = 760
    #endif

    var body: some View {
        #if os(iOS)
        if widthClass == .regular, let coverage = statistics.coverage {
            // A floating sidebar or a narrower window can leave less space than the
            // size class suggests. Fit both summaries without changing scroll views.
            ViewThatFits(in: .horizontal) {
                HStack(spacing: 16) {
                    totalsCard
                    coverageCard(coverage).frame(width: 320)
                }
                .frame(minWidth: minimumOverviewWidth, idealWidth: minimumOverviewWidth, maxWidth: .infinity)
                .fixedSize(horizontal: false, vertical: true)
                VStack(spacing: appearance.spacing) {
                    totalsCard
                    coverageCard(coverage)
                }
            }
        } else {
            totalsCard
            if let coverage = statistics.coverage {
                coverageCard(coverage)
            }
        }
        #else
        TotalsSection(totals: statistics.totals)
        Text(statistics.streakText).font(.callout).foregroundStyle(.secondary)
        Text("\(statistics.knownWordCount) words recalled on different days").foregroundStyle(.secondary)
        if let coverage = statistics.coverage {
            CoverageSection(coverage: coverage)
        }
        #endif
        StudyDaysSection(statistics: statistics, year: $choices.studyDaysYear)
        ActivityChartSection(chart: statistics.chart, choices: $choices)
        LevelsSection(levels: statistics.levels, isExpanded: $choices.levelsExpanded)
        TomorrowsReviewsLine(forecast: statistics.forecast)
        SkillsSection(skills: statistics.skills)
        DifficultCharactersSection(characters: statistics.difficultCharacters)
        CommonMixUpsSection(mixUps: statistics.traps)
    }

    #if os(iOS)
    private var totalsCard: some View {
        VStack(alignment: .leading, spacing: 16) {
            TotalsSection(totals: statistics.totals, recalledWords: statistics.knownWordCount)
            if !statistics.streakText.isEmpty {
                Divider()
                Label(statistics.streakText, systemImage: "flame.fill")
                    .font(.subheadline.weight(.medium))
                    .foregroundStyle(.secondary)
            }
        }
        .padding(16)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
        .mobileContentCard()
    }

    private func coverageCard(_ coverage: StatisticsCoverage) -> some View {
        CoverageSection(coverage: coverage)
            .padding(16)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
            .mobileContentCard()
    }
    #endif
}
