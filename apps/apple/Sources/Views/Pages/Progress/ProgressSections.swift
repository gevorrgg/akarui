import SwiftUI

/// The five overall figures: learned, answers, retention, accuracy and study time.
///
/// Five even columns where there is room (always on the Mac). On a phone, three above and two
/// below, each figure under its name, the rows lined up at the top.
struct TotalsSection: View {
    let totals: StatisticsTotals

    var body: some View {
        #if os(macOS)
        fiveColumns
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, 4)
        #else
        ViewThatFits(in: .horizontal) {
            fiveColumns.frame(minWidth: 560)
            threeAboveTwo
        }
        .fixedSize(horizontal: false, vertical: true)
        .padding(.vertical, 4)
        #endif
    }

    private var fiveColumns: some View {
        HStack(alignment: .top, spacing: 16) {
            learned
            answers
            retention
            accuracy
            studyTime
        }
    }

    /// Six narrow columns: three figures two columns wide above, the other two in the middle below.
    private var threeAboveTwo: some View {
        Grid(alignment: .topLeading, horizontalSpacing: 16, verticalSpacing: 16) {
            GridRow {
                learned.gridCellColumns(2)
                answers.gridCellColumns(2)
                retention.gridCellColumns(2)
            }
            GridRow {
                EmptyGridCell()
                accuracy.gridCellColumns(2)
                studyTime.gridCellColumns(2)
                EmptyGridCell()
            }
        }
    }

    private var learned: TotalFigure { TotalFigure(value: String(totals.learnedCount), label: "Learned", detail: "\(totals.startedCount) started") }
    private var answers: TotalFigure { TotalFigure(value: totals.reviewCount.formatted(), label: "Answers", detail: "all time") }
    private var retention: TotalFigure { TotalFigure(value: totals.retentionText, label: "Retention", detail: "remembered when due") }
    private var accuracy: TotalFigure { TotalFigure(value: totals.accuracyText, label: "Accuracy", detail: "of all answers") }
    private var studyTime: TotalFigure { TotalFigure(value: totals.timeText, label: "Study Time", detail: "all time") }
}

/// A grid cell that takes up a column and nothing else.
private struct EmptyGridCell: View {
    var body: some View {
        Color.clear.gridCellUnsizedAxes([.horizontal, .vertical])
    }
}

/// How much of the whole library is learned: two rings, side by side where there is room and one
/// under the other on a phone.
struct CoverageSection: View {
    let coverage: StatisticsCoverage

    var body: some View {
        #if os(macOS)
        HStack(alignment: .top, spacing: 32) { rings }
            .padding(.top, 8)
        #else
        ViewThatFits(in: .horizontal) {
            HStack(alignment: .top, spacing: 24) { rings }
            VStack(alignment: .leading, spacing: 16) { rings }
        }
        .padding(.top, 4)
        #endif
    }

    @ViewBuilder
    private var rings: some View {
        CoverageRing(title: "Characters", count: coverage.learnedCharacterCount, total: coverage.characterCount,
                     detail: "learned, of every kanji and kana")
        CoverageRing(title: "Words You Can Read", count: coverage.readableWordCount, total: coverage.wordCount,
                     detail: "with every character learned")
    }
}

/// The squares of the days studied over a year, and the menu choosing which year.
struct StudyDaysSection: View {
    static let anchor = "study-days"
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    let statistics: StatisticsState
    @Binding var year: Int?

    var body: some View {
        HStack(alignment: .firstTextBaseline) {
            Heading("Study Days")
            Spacer()
            StudyDaysYearMenu(years: statistics.activityYears, year: $year)
        }
        .padding(.top, 8)
        .id(Self.anchor)

        calendar
            .padding(.bottom, 8)
    }

    private var periodName: String {
        year.map(String.init) ?? "the past year"
    }

    private var calendar: ActivityCalendar {
        #if os(macOS)
        ActivityCalendar(activity: statistics.activity, periodName: periodName)
        #else
        // On a phone the year is wider than the screen and scrolls sideways.
        ActivityCalendar(activity: statistics.activity, periodName: periodName, scrolls: sizeClass == .compact)
        #endif
    }
}

/// The activity bar chart, with the choice of what it counts and over which days.
struct ActivityChartSection: View {
    private static let measures = [
        Choice(value: "time", label: "Time"),
        Choice(value: "answers", label: "Answers"),
        Choice(value: "learned", label: "Learned"),
    ]

    private static let periods = [
        Choice(value: "week", label: "Week"),
        Choice(value: "month", label: "Month"),
        Choice(value: "year", label: "Year"),
    ]

    let chart: ActivityChart
    @Binding var choices: StatisticsChoices

    var body: some View {
        Heading("Activity")
        // Side by side when they fit, one under the other with large text.
        WrappingRow(spacing: 10, lineSpacing: 10) {
            SegmentedChoice(choices: Self.measures, chosenValue: choices.chartMeasure) { choices.chartMeasure = $0 }
                .fixedSize()
            periodChoice
                .fixedSize()
        }
        .frame(maxWidth: .infinity, alignment: .leading)

        ActivityBarChart(chart: chart) {
            ChartDaysControl(period: choices.chartPeriod, chosenDays: $choices.chosenChartDays)
        }
    }

    /// Chosen days take the place of the latest week, month or year, which then shows none of them
    /// chosen, until one is chosen again.
    private var periodChoice: some View {
        let shownPeriod = choices.chosenChartDays == nil ? choices.chartPeriod : ""
        return SegmentedChoice(choices: Self.periods, chosenValue: shownPeriod) { chosen in
            choices.chartPeriod = chosen
            choices.chosenChartDays = nil
        }
    }
}

/// One disclosure for the full breakdown of kanji, kana and words.
struct LevelsSection: View {
    @Environment(\.akarui) private var akarui
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let levels: [LevelProgress]
    @Binding var isExpanded: Bool

    var body: some View {
        if !levels.isEmpty {
            VStack(alignment: .leading, spacing: akarui.spacing) {
                disclosure
                if isExpanded {
                    ForEach(levels, id: \.name) { level in
                        ShareRow(name: level.name, share: learnedShare(of: level), detail: detail(of: level))
                    }
                }
            }
        }
    }

    private var disclosure: some View {
        Button {
            let animate = akarui.usesAnimations && !reduceMotion
            withAnimation(animate ? .easeInOut(duration: 0.2) : nil) { isExpanded.toggle() }
        } label: {
            HStack(spacing: 10) {
                Image(systemName: "chevron.forward")
                    .rotationEffect(.degrees(isExpanded ? 90 : 0))
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(.secondary)
                    .accessibilityHidden(true)
                Heading("Scripts and JLPT levels").multilineTextAlignment(.leading)
            }
            .frame(maxWidth: .infinity, minHeight: 44, alignment: .leading)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityIdentifier("profile.levels")
        .accessibilityValue(isExpanded ? "Expanded" : "Collapsed")
        .accessibilityAddTraits(.isHeader)
    }

    private func learnedShare(of level: LevelProgress) -> Double {
        level.totalCount == 0 ? 0 : Double(level.learnedCount) / Double(level.totalCount)
    }

    private func detail(of level: LevelProgress) -> String {
        "\(level.learnedCount) learned · \(level.startedCount) started · \(level.totalCount) in all"
    }
}

/// What tomorrow brings, only when it brings something. The sessions choose the reviews
/// themselves, so a whole week of counts would be more than anyone needs.
struct TomorrowsReviewsLine: View {
    @Environment(\.akarui) private var akarui
    /// Reviews due per day, today first.
    let forecast: [ForecastDay]

    private var tomorrowsCount: Int {
        forecast.count > 1 ? forecast[1].count : 0
    }

    var body: some View {
        if tomorrowsCount > 0 {
            Text("Tomorrow: **\(tomorrowsCount) \(tomorrowsCount == 1 ? "character" : "characters")** to review")
                .foregroundStyle(akarui.colors.ink)
                .padding(.top, 8)
        }
    }
}

/// How strong each skill is: reading, meaning, writing and so on.
struct SkillsSection: View {
    @Environment(Navigator.self) private var navigator
    let skills: [SkillStrength]

    var body: some View {
        if !skills.isEmpty {
            Heading("Skills")
            ForEach(skills, id: \.skill) { skill in
                HStack {
                    ShareRow(name: skill.name, share: skill.strength, detail: "\(Int(skill.strength * 100))%")
                    if !skill.quickId.isEmpty {
                        Button { navigator.startSession(focus: SessionFocus(quickId: skill.quickId)) } label: {
                            Image(systemName: "play.circle").font(.title3)
                        }.buttonStyle(.borderless).accessibilityLabel("Practise " + skill.name)
                    }
                }
            }
        }
    }
}

/// The characters missed most often; each opens its own page.
struct DifficultCharactersSection: View {
    let characters: [DifficultCharacter]

    var body: some View {
        if !characters.isEmpty {
            Heading("Difficult characters")
            WrappingRow(spacing: 10, lineSpacing: 10) {
                ForEach(characters, id: \.symbol) { character in
                    DifficultCharacterButton(character: character)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
    }
}

/// The kinds of mistake made most often, with advice on each.
struct CommonMixUpsSection: View {
    @Environment(\.akarui) private var akarui
    let mixUps: [TrapCount]

    var body: some View {
        if !mixUps.isEmpty {
            Heading("Common mix-ups")
            ForEach(mixUps, id: \.trap) { mixUp in
                VStack(alignment: .leading, spacing: 2) {
                    Text("\(mixUp.name) · \(mixUp.count)").foregroundStyle(akarui.colors.ink)
                    MutedText(mixUp.advice, size: 13)
                }
                .padding(.vertical, 4)
            }
        }
    }
}
