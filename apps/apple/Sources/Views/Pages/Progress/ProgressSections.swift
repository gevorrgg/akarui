import SwiftUI

/// Keep the Mac's five figures in one line. On mobile, recalled words is the sixth
/// figure so each row has the same rhythm, even as Dynamic Type changes the column count.
struct TotalsSection: View {
    let totals: StatisticsTotals
    #if os(iOS)
    let recalledWords: Int
    @Environment(\.horizontalSizeClass) private var widthClass
    @Environment(\.dynamicTypeSize) private var typeSize

    private var columns: [GridItem] {
        let useThreeColumns = widthClass == .regular && typeSize <= .xxLarge
        let count = typeSize.isAccessibilitySize ? 1 : (useThreeColumns ? 3 : 2)
        return Array(repeating: GridItem(.flexible(), spacing: 16, alignment: .topLeading), count: count)
    }
    #endif

    var body: some View {
        #if os(macOS)
        HStack(alignment: .top, spacing: 16) {
            learned
            answers
            retention
            accuracy
            studyTime
        }
        .fixedSize(horizontal: false, vertical: true)
        .padding(.vertical, 4)
        #else
        LazyVGrid(columns: columns, alignment: .leading, spacing: 18) {
            learned
            answers
            retention
            accuracy
            studyTime
            TotalFigure(value: recalledWords.formatted(), label: "Words", detail: "recalled on different days")
        }
        #endif
    }

    private var learned: TotalFigure { TotalFigure(value: String(totals.learnedCount), label: "Learned", detail: "\(totals.startedCount) started") }
    private var answers: TotalFigure { TotalFigure(value: totals.reviewCount.formatted(), label: "Answers", detail: "all time") }
    private var retention: TotalFigure { TotalFigure(value: totals.retentionText, label: "Retention", detail: "remembered when due") }
    private var accuracy: TotalFigure { TotalFigure(value: totals.accuracyText, label: "Accuracy", detail: "of all answers") }
    private var studyTime: TotalFigure { TotalFigure(value: totals.timeText, label: "Study Time", detail: "all time") }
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
            #if os(iOS)
            .padding(16)
            .mobileContentCard()
            #else
            .padding(.bottom, 8)
            #endif
    }

    private var periodName: String {
        year.map(String.init) ?? "the past year"
    }

    @ViewBuilder
    private var calendar: some View {
        #if os(macOS)
        ActivityCalendar(activity: statistics.activity, periodName: periodName)
        #else
        // Resizable iPad windows can be narrower than a whole year of tappable days.
        let scrollingCalendar = ActivityCalendar(activity: statistics.activity, periodName: periodName, scrolls: true)
        if sizeClass == .regular {
            ViewThatFits(in: .horizontal) {
                ActivityCalendar(activity: statistics.activity, periodName: periodName)
                    .frame(minWidth: 540, idealWidth: 540, maxWidth: .infinity)
                scrollingCalendar
            }
        } else {
            scrollingCalendar
        }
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
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var widthClass
    @Environment(\.dynamicTypeSize) private var typeSize
    #endif

    var body: some View {
        Heading("Activity")
        #if os(iOS)
        VStack(alignment: .leading, spacing: 14) {
            if widthClass == .regular && typeSize <= .xLarge {
                ViewThatFits(in: .horizontal) {
                    HStack(spacing: 16) { chartPickers }
                        .frame(minWidth: 600, idealWidth: 600, maxWidth: .infinity)
                    VStack(spacing: 14) { chartPickers }
                }
            } else {
                chartPickers
            }
            chartView
        }
        .pickerStyle(.segmented)
        .padding(16)
        .mobileContentCard()
        #else
        // Side by side when they fit, one under the other with large text.
        WrappingRow(spacing: 10, lineSpacing: 10) {
            SegmentedChoice(choices: Self.measures, chosenValue: choices.chartMeasure) { choices.chartMeasure = $0 }
                .fixedSize()
            periodChoice
                .fixedSize()
        }
        .frame(maxWidth: .infinity, alignment: .leading)

        chartView
        #endif
    }

    #if os(iOS)
    @ViewBuilder
    private var chartPickers: some View {
        Picker("Measure", selection: $choices.chartMeasure) {
            ForEach(Self.measures, id: \.valueText) { Text($0.label).tag($0.valueText) }
        }
        Picker("Period", selection: selectedPeriod) {
            ForEach(Self.periods, id: \.valueText) { Text($0.label).tag($0.valueText) }
            if choices.chosenChartDays != nil {
                Text("Custom").tag("")
            }
        }
    }
    #endif

    private var chartView: some View {
        ActivityBarChart(chart: chart) {
            ChartDaysControl(period: choices.chartPeriod, chosenDays: $choices.chosenChartDays)
        }
    }

    /// Chosen days take the place of the latest week, month or year, which then shows none of them
    /// chosen, until one is chosen again.
    private var selectedPeriod: Binding<String> {
        Binding {
            choices.chosenChartDays == nil ? choices.chartPeriod : ""
        } set: { chosen in
            guard !chosen.isEmpty else { return }
            choices.chartPeriod = chosen
            choices.chosenChartDays = nil
        }
    }

    #if os(macOS)
    private var periodChoice: some View {
        SegmentedChoice(choices: Self.periods, chosenValue: selectedPeriod.wrappedValue) {
            selectedPeriod.wrappedValue = $0
        }
    }
    #endif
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
            #if os(iOS)
            .padding(.horizontal, 16)
            .padding(.vertical, isExpanded ? 12 : 6)
            .mobileContentCard()
            #endif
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

/// Related rows share one surface on a grouped phone page; Mac retains its flat layout.
private struct ProgressRows<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        #if os(iOS)
        VStack(alignment: .leading, spacing: 12) { content }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(16)
            .mobileContentCard()
        #else
        content
        #endif
    }
}

/// How strong each skill is: reading, meaning, writing and so on.
struct SkillsSection: View {
    @Environment(Navigator.self) private var navigator
    let skills: [SkillStrength]

    var body: some View {
        if !skills.isEmpty {
            Heading("Skills")
            ProgressRows {
                ForEach(skills, id: \.skill) { skill in
                    HStack {
                        ShareRow(name: skill.name, share: skill.strength, detail: "\(Int(skill.strength * 100))%")
                        if !skill.quickId.isEmpty {
                            Button { navigator.startSession(focus: SessionFocus(quickId: skill.quickId)) } label: {
                                Image(systemName: "play.circle").font(.title3)
                                    #if os(iOS)
                                    .frame(minWidth: 44, minHeight: 44)
                                    .contentShape(Rectangle())
                                    #endif
                            }.buttonStyle(.borderless).accessibilityLabel("Practise " + skill.name)
                        }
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
            ProgressRows {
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
}
