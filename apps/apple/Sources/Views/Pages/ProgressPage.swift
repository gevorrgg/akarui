import SwiftUI

private let metrics = [
    Choice(value: "time", label: "Time"),
    Choice(value: "answers", label: "Answers"),
    Choice(value: "learned", label: "Learned"),
]

private let ranges = [
    Choice(value: "week", label: "Week"),
    Choice(value: "month", label: "Month"),
    Choice(value: "year", label: "Year"),
]

/// Statistics that answer real questions: how much is known, how well it is remembered, what is hard.
struct ProgressPage: View {
    @Environment(AppState.self) private var state
    @State private var metric = "time"
    @State private var range = "week"
    /// On the Mac: the days chosen for the chart (nil for the latest days of `range`), and the year
    /// the squares show (nil for the past year up to today).
    @State private var chartDays: ChartDays?
    @State private var squaresYear: Int?
    @State private var statistics: Loaded<StatisticsState> = .loading

    var body: some View {
        LoadedView(loaded: statistics) { shown in
            StatisticsContent(statistics: shown, metric: $metric, range: $range, chartDays: $chartDays, squaresYear: $squaresYear)
        }
        .task(id: "\(state.progressVersion)|\(metric)|\(range)|\(chartDays.map { DayKey.make($0.first) + DayKey.make($0.last) } ?? "")|\(squaresYear ?? 0)") {
            var request: [String: JSONValue] = ["metric": .string(metric), "range": .string(range)]
            if let chartDays {
                request["chartStart"] = .string(DayKey.make(chartDays.first))
                request["chartEnd"] = .string(DayKey.make(chartDays.last))
            }
            // A whole year of squares: a calendar year, or the last 53 weeks.
            if let squaresYear {
                request["squaresYear"] = .number(Double(squaresYear))
            } else {
                request["squaresWeeks"] = .number(53)
            }
            let loaded = await Loaded.run { try await state.engine.send("statistics", request, as: StatisticsState.self) }

            if case .failed = loaded, statistics.value != nil {
                return
            }

            statistics = loaded
        }
    }
}

/// A calendar day as the engine names it: "2026-12-23", in the learner's time zone.
enum DayKey {
    static func make(_ date: Date) -> String {
        let parts = Calendar.current.dateComponents([.year, .month, .day], from: date)

        return String(format: "%04d-%02d-%02d", parts.year ?? 0, parts.month ?? 0, parts.day ?? 0)
    }

    static func date(_ key: String) -> Date? {
        let parts = key.split(separator: "-").compactMap { Int($0) }
        guard parts.count == 3 else { return nil }

        return Calendar.current.date(from: DateComponents(year: parts[0], month: parts[1], day: parts[2], hour: 12))
    }
}

private struct StatisticsContent: View {
    @Environment(Navigator.self) private var navigator
    #if os(iOS)
    @Environment(\.horizontalSizeClass) private var sizeClass
    #endif
    @Environment(\.akarui) private var akarui
    let statistics: StatisticsState
    @Binding var metric: String
    @Binding var range: String
    @Binding var chartDays: ChartDays?
    @Binding var squaresYear: Int?


    @ViewBuilder
    private func totalCards(_ totals: StatisticsTotals) -> some View {
        TotalCard(value: String(totals.learnedCount), label: "Learned", detail: "\(totals.startedCount) started")
        TotalCard(value: totals.reviewCount.formatted(), label: "Answers", detail: "all time")
        TotalCard(value: totals.retentionText, label: "Retention", detail: "remembered when due")
        TotalCard(value: totals.accuracyText, label: "Accuracy", detail: "of all answers")
        TotalCard(value: totals.timeText, label: "Study Time", detail: "all time")
    }
    var body: some View {
        let totals = statistics.totals

        Page {
            #if os(macOS)
            // Five even columns on the page itself; every figure on one line.
            HStack(alignment: .top, spacing: 16) {
                totalCards(totals)
            }
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, 4)

            if let coverage = statistics.coverage {
                HStack(alignment: .top, spacing: 32) {
                    CoverageRing(
                        title: "Characters",
                        count: coverage.learnedCharacterCount,
                        total: coverage.characterCount,
                        detail: "learned, of every kanji and kana"
                    )
                    CoverageRing(
                        title: "Words You Can Read",
                        count: coverage.readableWordCount,
                        total: coverage.wordCount,
                        detail: "with every character learned"
                    )
                }
                .padding(.top, 8)
            }
            #else
            // As on the Mac: five even columns where there is room; on a phone three and two, each
            // figure under its name, the rows lined up at the top.
            ViewThatFits(in: .horizontal) {
                HStack(alignment: .top, spacing: 16) {
                    totalCards(totals)
                }
                .frame(minWidth: 560)

                // Six narrow columns: three figures two wide above, the other two in the middle below.
                Grid(alignment: .topLeading, horizontalSpacing: 16, verticalSpacing: 16) {
                    GridRow {
                        TotalCard(value: String(totals.learnedCount), label: "Learned", detail: "\(totals.startedCount) started")
                            .gridCellColumns(2)
                        TotalCard(value: totals.reviewCount.formatted(), label: "Answers", detail: "all time")
                            .gridCellColumns(2)
                        TotalCard(value: totals.retentionText, label: "Retention", detail: "remembered when due")
                            .gridCellColumns(2)
                    }
                    GridRow {
                        Color.clear.gridCellUnsizedAxes([.horizontal, .vertical])
                        TotalCard(value: totals.accuracyText, label: "Accuracy", detail: "of all answers")
                            .gridCellColumns(2)
                        TotalCard(value: totals.timeText, label: "Study Time", detail: "all time")
                            .gridCellColumns(2)
                        Color.clear.gridCellUnsizedAxes([.horizontal, .vertical])
                    }
                }
            }
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, 4)

            if let coverage = statistics.coverage {
                // Side by side where there is room, one under the other on a phone.
                ViewThatFits(in: .horizontal) {
                    HStack(alignment: .top, spacing: 24) { coverageRings(coverage) }
                    VStack(alignment: .leading, spacing: 16) { coverageRings(coverage) }
                }
                .padding(.top, 4)
            }
            #endif

            HStack(alignment: .firstTextBaseline) {
                Heading("Study Days")
                Spacer()
                SquaresYearMenu(years: statistics.activityYears, year: $squaresYear)
            }
            .padding(.top, 8)
            #if os(macOS)
            ActivityCalendar(activity: statistics.activity, periodName: squaresYear.map(String.init) ?? "the past year")
                .padding(.bottom, 8)
            #else
            ActivityCalendar(activity: statistics.activity, periodName: squaresYear.map(String.init) ?? "the past year", scrolls: sizeClass == .compact)
                .padding(.bottom, 8)
            #endif

            Heading("Activity")
            // Side by side when they fit, one under the other with large text.
            WrappingRow(spacing: 10, lineSpacing: 10) {
                SegmentedChoice(choices: metrics, chosenValue: metric) { metric = $0 }.fixedSize()
                // Chosen days take the place of the latest week, month or year until one is chosen again.
                SegmentedChoice(choices: ranges, chosenValue: chartDays == nil ? range : "") { chosen in
                    range = chosen
                    chartDays = nil
                }
                .fixedSize()
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            BarChart(chart: statistics.chart) {
                ChartDaysControl(range: range, days: $chartDays)
            }

            if !statistics.levels.isEmpty {
                Heading("By JLPT level")
                ForEach(statistics.levels, id: \.name) { level in
                    LevelRow(level: level)
                }
            }

            // What tomorrow brings, only when it brings something: the sessions choose the reviews
            // themselves, so a week of counts would be more than anyone needs.
            if statistics.forecast.count > 1, statistics.forecast[1].count > 0 {
                let count = statistics.forecast[1].count
                Text("Tomorrow: **\(count) \(count == 1 ? "character" : "characters")** to review")
                    .foregroundStyle(akarui.colors.ink)
                    .padding(.top, 8)
            }

            if !statistics.skills.isEmpty {
                Heading("Skills")
                ForEach(statistics.skills, id: \.skill) { skill in
                    ShareRow(name: skill.name, share: skill.strength, detail: "\(Int(skill.strength * 100))%")
                }
            }

            if !statistics.difficultCharacters.isEmpty {
                Heading("Difficult characters")
                WrappingRow(spacing: 10, lineSpacing: 10) {
                    ForEach(statistics.difficultCharacters, id: \.symbol) { character in
                        difficultCharacter(character)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }

            if !statistics.traps.isEmpty {
                Heading("Common mix-ups")
                ForEach(statistics.traps, id: \.trap) { trap in
                    VStack(alignment: .leading, spacing: 2) {
                        Text("\(trap.name) · \(trap.count)").foregroundStyle(akarui.colors.ink)
                        MutedText(trap.advice, size: 13)
                    }
                    .padding(.vertical, 4)
                }
            }
        }
    }

    @ViewBuilder
    private func coverageRings(_ coverage: StatisticsCoverage) -> some View {
        CoverageRing(title: "Characters", count: coverage.learnedCharacterCount, total: coverage.characterCount, detail: "learned, of every kanji and kana")
        CoverageRing(title: "Words You Can Read", count: coverage.readableWordCount, total: coverage.wordCount, detail: "with every character learned")
    }

    private func difficultCharacter(_ character: DifficultCharacter) -> some View {
        Button {
            navigator.open(character: character.symbol)
        } label: {
            VStack(spacing: 2) {
                JapaneseText(character.symbol, size: 30)
                MutedText("\(character.missCount) missed", size: 12)
            }
            .padding(.horizontal, 14)
            .padding(.vertical, 8)
            .background(RoundedRectangle(cornerRadius: 16, style: .continuous).fill(akarui.colors.surface))
            .hoverHighlight(radius: 16)
        }
        .buttonStyle(.plain)
    }
}

/// A share of the library: a ring with the percentage in it, and how many of how many.
private struct CoverageRing: View {
    @Environment(\.akarui) private var akarui
    let title: String
    let count: Int
    let total: Int
    let detail: String

    private var share: Double { total == 0 ? 0 : Double(count) / Double(total) }

    /// Whole percentages, with one decimal while it is under one percent but not nothing.
    private var percentText: String {
        let percent = share * 100

        if percent > 0, percent < 1 {
            return percent.formatted(.number.precision(.fractionLength(1))) + "%"
        }

        return Int(percent.rounded(.down)).formatted() + "%"
    }

    private let ring: CGFloat = 76
    private let lineWidth: CGFloat = 8

    var body: some View {
        HStack(spacing: 16) {
            ZStack {
                Circle()
                    .stroke(akarui.colors.ghost, lineWidth: lineWidth)

                // From the top, clockwise; a little arc shows as soon as anything is learned.
                Circle()
                    .trim(from: 0, to: count == 0 ? 0 : max(0.02, min(1, share)))
                    .stroke(akarui.colors.good, style: StrokeStyle(lineWidth: lineWidth, lineCap: .round))
                    .rotationEffect(.degrees(-90))

                Text(percentText)
                    .font(.system(size: 17, weight: .semibold))
                    .monospacedDigit()
                    .foregroundStyle(akarui.colors.ink)
                    .minimumScaleFactor(0.7)
                    .lineLimit(1)
                    .padding(.horizontal, lineWidth + 4)
            }
            .frame(width: ring, height: ring)

            VStack(alignment: .leading, spacing: 3) {
                Text(title)
                    .font(.headline)
                    .foregroundStyle(akarui.colors.ink)

                Text("\(count.formatted()) of \(total.formatted())")
                    .font(.callout)
                    .monospacedDigit()
                    .foregroundStyle(akarui.colors.ink)

                Text(detail)
                    .font(.caption)
                    .foregroundStyle(akarui.colors.muted)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("\(title): \(percentText), \(count) of \(total) \(detail)")
    }
}

/// One figure of the totals on the Mac, a column of the row: what it counts, the number, a word on how.
private struct TotalCard: View {
    @Environment(\.akarui) private var akarui
    let value: String
    let label: String
    let detail: String

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(label)
                .font(.callout.weight(.medium))
                .foregroundStyle(akarui.colors.muted)

            // A figure not known yet shows as a quiet dash.
            Text(value == "–" ? "—" : value)
                .font(.system(size: 24, weight: .semibold))
                .monospacedDigit()
                .foregroundStyle(value == "–" ? akarui.colors.muted : akarui.colors.ink)
                .lineLimit(1)
                .minimumScaleFactor(0.6)

            Text(detail)
                .font(.caption)
                .foregroundStyle(akarui.colors.muted)
                .lineLimit(2)
                .fixedSize(horizontal: false, vertical: true)

            Spacer(minLength: 0)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .accessibilityElement(children: .combine)
    }
}

/// Bars for each day, week or month; the value of each is read out by screen readers.
private struct BarChart<Accessory: View>: View {
    @Environment(\.akarui) private var akarui
    let chart: ActivityChart
    /// Beside the total, at the trailing edge: where the Mac chooses the chart's days.
    let accessory: Accessory

    init(chart: ActivityChart, @ViewBuilder accessory: () -> Accessory = { EmptyView() }) {
        self.chart = chart
        self.accessory = accessory()
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(alignment: .top) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(chart.totalText).scaledFont(22, weight: .semibold).foregroundStyle(akarui.colors.ink)
                    MutedText(chart.caption, size: 13)
                }

                Spacer(minLength: 12)

                accessory
            }

            Canvas { context, size in
                drawBars(in: &context, size: size)
            }
            .frame(height: 140)
            .accessibilityLabel(spokenBars)

            HStack(spacing: 0) {
                ForEach(chart.bars) { bar in
                    MutedText(bar.axisLabel, size: 11)
                        .lineLimit(1)
                        .minimumScaleFactor(0.5)
                        .frame(maxWidth: .infinity)
                }
            }
        }
    }

    private func drawBars(in context: inout GraphicsContext, size: CGSize) {
        let count = max(1, chart.bars.count)
        let slot = size.width / CGFloat(count)
        let barWidth = slot * 0.6
        let scaleTop = max(1, chart.scaleTop)

        for (index, bar) in chart.bars.enumerated() {
            let height = CGFloat(bar.value / scaleTop) * size.height
            let x = CGFloat(index) * slot + (slot - barWidth) / 2
            let rectangle = CGRect(x: x, y: size.height - height, width: barWidth, height: height)

            context.fill(Path(roundedRect: rectangle, cornerRadius: 4), with: .color(akarui.colors.accent))
        }

        var baseline = Path()
        baseline.move(to: CGPoint(x: 0, y: size.height))
        baseline.addLine(to: CGPoint(x: size.width, y: size.height))
        context.stroke(baseline, with: .color(akarui.colors.ghost), lineWidth: 1)
    }

    private var spokenBars: String {
        let spokenParts = chart.bars.map { bar in "\(bar.title): \(bar.valueText)" }
        return spokenParts.joined(separator: ", ")
    }
}

private struct LevelRow: View {
    let level: LevelProgress

    var body: some View {
        let share = level.totalCount == 0 ? 0 : Double(level.learnedCount) / Double(level.totalCount)
        let detail = "\(level.learnedCount) learned · \(level.startedCount) started · \(level.totalCount) in all"

        ShareRow(name: level.name, share: share, detail: detail)
    }
}

private struct ShareRow: View {
    @Environment(\.akarui) private var akarui
    let name: String
    let share: Double
    let detail: String

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(name).foregroundStyle(akarui.colors.ink).frame(width: 72, alignment: .leading)
                MutedText(detail, size: 13)
            }

            GeometryReader { geometry in
                let boundedShare = min(1, max(0, share))

                ZStack(alignment: .leading) {
                    Capsule().fill(akarui.colors.ghost)
                    Capsule().fill(akarui.colors.good).frame(width: geometry.size.width * boundedShare)
                }
            }
            .frame(height: 6)
        }
        .padding(.vertical, 4)
    }
}

/// The first and last day chosen for the chart, in order.
struct ChartDays: Hashable {
    let first: Date
    let last: Date

    init(_ one: Date, _ other: Date) {
        first = min(one, other)
        last = max(one, other)
    }

    var dayCount: Int {
        (ChartCalendarMath.calendar.dateComponents([.day], from: ChartCalendarMath.calendar.startOfDay(for: first), to: ChartCalendarMath.calendar.startOfDay(for: last)).day ?? 0) + 1
    }

    /// "17–23 Dec 2026", "24 Nov – 23 Dec 2026", "29 Dec 2025 – 4 Jan 2026", "Thu 10 Dec 2026"
    var text: String {
        let calendar = ChartCalendarMath.calendar
        let lastText = last.formatted(.dateTime.day().month(.abbreviated).year())

        if calendar.isDate(first, inSameDayAs: last) {
            return last.formatted(.dateTime.weekday(.abbreviated).day().month(.abbreviated).year())
        }

        if calendar.isDate(first, equalTo: last, toGranularity: .month) {
            return "\(first.formatted(.dateTime.day()))–\(lastText)"
        }

        let sameYear = calendar.isDate(first, equalTo: last, toGranularity: .year)
        let firstText = first.formatted(sameYear ? .dateTime.day().month(.abbreviated) : .dateTime.day().month(.abbreviated).year())
        return "\(firstText) – \(lastText)"
    }

    func contains(_ day: Date) -> Bool {
        let calendar = ChartCalendarMath.calendar
        let start = calendar.startOfDay(for: first)
        let end = calendar.startOfDay(for: last)
        let shown = calendar.startOfDay(for: day)

        return shown >= start && shown <= end
    }
}

enum ChartCalendarMath {
    /// Weeks start on Monday, as the engine counts them.
    static let calendar: Calendar = {
        var calendar = Calendar.current
        calendar.firstWeekday = 2
        return calendar
    }()

    static func day(_ date: Date, plus count: Int) -> Date {
        calendar.date(byAdding: .day, value: count, to: date) ?? date
    }

    static var today: Date { calendar.startOfDay(for: Date()) }
}

/// The year the squares show, or the last months, as a pull-down button like the app's other filters.
private struct SquaresYearMenu: View {
    let years: [Int]
    @Binding var year: Int?

    var body: some View {
        Menu {
            Picker("Period", selection: $year) {
                Text("Past Year").tag(Int?.none)
                Divider()
                ForEach(years, id: \.self) { year in
                    Text(String(year)).tag(Int?.some(year))
                }
            }
            .pickerStyle(.inline)
            .labelsHidden()
        } label: {
            Text(year.map(String.init) ?? "Past Year")
        }
        .menuStyle(.button)
        .buttonStyle(.bordered)
        .fixedSize()
        .accessibilityLabel("Period of the study days")
    }
}

/// The chart's days on the Mac: the latest ones, or a first and last day chosen on a calendar, with
/// arrows that move chosen days back or forward by their own length.
private struct ChartDaysControl: View {
    let range: String
    @Binding var days: ChartDays?
    @State private var isPicking = false

    private var latestName: String {
        switch range {
        case "month": "Last 30 Days"
        case "year": "Last 12 Months"
        default: "Last 7 Days"
        }
    }

    var body: some View {
        HStack(spacing: 8) {
            if let days {
                Button("Latest") { self.days = nil }
                    .buttonStyle(.borderless)
                    .help("Show the latest days")

                ControlGroup {
                    Button {
                        move(days, by: -1)
                    } label: {
                        Label("Earlier", systemImage: "chevron.left")
                    }
                    .help("The same number of days before")

                    Button {
                        move(days, by: 1)
                    } label: {
                        Label("Later", systemImage: "chevron.right")
                    }
                    .disabled(ChartCalendarMath.calendar.isDate(days.last, inSameDayAs: Date()) || days.last > Date())
                    .help("The same number of days after")
                }
                .controlGroupStyle(.navigation)
                .labelStyle(.iconOnly)
                .fixedSize()
            }

            Button {
                isPicking = true
            } label: {
                Label(days?.text ?? latestName, systemImage: "calendar")
                    .monospacedDigit()
            }
            .buttonStyle(.bordered)
            .help("Choose the first and last day")
            .popover(isPresented: $isPicking, arrowEdge: .bottom) {
                ChartDaysPicker(days: days) { chosen in
                    days = chosen
                    isPicking = false
                }
            }
            #if DEBUG
            // `-AkaruiOpenChartCalendar YES` opens the calendar at launch, so that it can be looked at in checks.
            .task {
                if UserDefaults.standard.bool(forKey: "AkaruiOpenChartCalendar") {
                    try? await Task.sleep(for: .seconds(2.5))
                    #if os(macOS)
                    NSApp.activate()
                    #endif
                    isPicking = true
                }
            }
            #endif
        }
        .fixedSize()
    }

    /// Moves the days by their own length; never past today.
    private func move(_ shown: ChartDays, by steps: Int) {
        let length = shown.dayCount * steps
        var first = ChartCalendarMath.day(shown.first, plus: length)
        var last = ChartCalendarMath.day(shown.last, plus: length)
        let today = ChartCalendarMath.today

        if last > today {
            first = ChartCalendarMath.day(first, plus: -(ChartCalendarMath.calendar.dateComponents([.day], from: today, to: last).day ?? 0))
            last = today
        }

        days = ChartDays(first, last)
    }
}

/// Choosing the chart's days: common spans on the left, a month on the right where one click sets
/// the first day and the next the last (the days between follow the pointer until then).
private struct ChartDaysPicker: View {
    @Environment(\.akarui) private var akarui
    let days: ChartDays?
    let choose: (ChartDays?) -> Void

    @State private var shown: Date
    /// The first day clicked, waiting for the last one.
    @State private var anchor: Date?
    @State private var hovered: Date?

    private let calendar = ChartCalendarMath.calendar
    private let cell: CGFloat = 34

    init(days: ChartDays?, choose: @escaping (ChartDays?) -> Void) {
        self.days = days
        self.choose = choose
        _shown = State(initialValue: days?.last ?? Date())
    }

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            presets
                .frame(width: 150)
                .padding(.vertical, 12)

            Divider()

            VStack(alignment: .leading, spacing: 12) {
                header
                dayGrid
                Divider()
                VStack(alignment: .leading, spacing: 2) {
                    Text(footerText)
                        .font(.callout)
                        .foregroundStyle(akarui.colors.ink)
                        .monospacedDigit()
                        .lineLimit(1)

                    Text(anchor == nil ? "Click the first day, then the last." : "Now click the last day.")
                        .font(.caption)
                        .foregroundStyle(akarui.colors.muted)
                }
            }
            .padding(16)
            .frame(width: cell * 7 + 32)
        }
        .fixedSize()
    }

    /// The days marked now: from the clicked first day to the pointer, or the chosen days.
    private var marked: ChartDays? {
        if let anchor {
            return ChartDays(anchor, hovered ?? anchor)
        }

        return days
    }

    private var footerText: String {
        guard let span = marked else {
            return "Latest days"
        }

        return "\(span.text) · \(span.dayCount) \(span.dayCount == 1 ? "day" : "days")"
    }

    // Common spans

    private var presets: some View {
        let today = ChartCalendarMath.today
        let thisMonth = calendar.dateInterval(of: .month, for: today)!.start
        let lastMonth = calendar.date(byAdding: .month, value: -1, to: thisMonth)!
        let thisYear = calendar.dateInterval(of: .year, for: today)!.start
        let lastYear = calendar.date(byAdding: .year, value: -1, to: thisYear)!
        let spans: [(String, ChartDays)] = [
            ("Last 7 Days", ChartDays(ChartCalendarMath.day(today, plus: -6), today)),
            ("Last 30 Days", ChartDays(ChartCalendarMath.day(today, plus: -29), today)),
            ("This Month", ChartDays(thisMonth, today)),
            ("Last Month", ChartDays(lastMonth, ChartCalendarMath.day(thisMonth, plus: -1))),
            ("Last 3 Months", ChartDays(calendar.date(byAdding: .month, value: -3, to: ChartCalendarMath.day(today, plus: 1))!, today)),
            ("This Year", ChartDays(thisYear, today)),
            ("Last Year", ChartDays(lastYear, ChartCalendarMath.day(thisYear, plus: -1))),
            ("Last 12 Months", ChartDays(calendar.date(byAdding: .year, value: -1, to: ChartCalendarMath.day(today, plus: 1))!, today)),
        ]

        return VStack(alignment: .leading, spacing: 2) {
            ForEach(spans, id: \.0) { name, span in
                PresetRow(name: name, isChosen: days == span) {
                    choose(span)
                }
            }
        }
        .padding(.horizontal, 8)
    }

    // The month shown, and arrows to the months around it

    private var header: some View {
        HStack {
            Text(shown.formatted(.dateTime.month(.wide).year()))
                .font(.headline)
                .foregroundStyle(akarui.colors.ink)

            Spacer()

            ControlGroup {
                Button {
                    page(by: -1)
                } label: {
                    Label("Previous Month", systemImage: "chevron.left")
                }

                Button {
                    page(by: 1)
                } label: {
                    Label("Next Month", systemImage: "chevron.right")
                }
                .disabled(calendar.compare(shown, to: Date(), toGranularity: .month) != .orderedAscending)
            }
            .controlGroupStyle(.navigation)
            .labelStyle(.iconOnly)
            .fixedSize()
        }
    }

    private func page(by step: Int) {
        if let moved = calendar.date(byAdding: .month, value: step, to: shown) {
            shown = moved
        }
    }

    // Days of the month, Monday first

    private var monthDays: [Date?] {
        guard let month = calendar.dateInterval(of: .month, for: shown),
              let count = calendar.range(of: .day, in: .month, for: shown)?.count else {
            return []
        }

        let leading = (calendar.component(.weekday, from: month.start) - calendar.firstWeekday + 7) % 7
        let dates = (0..<count).compactMap { calendar.date(byAdding: .day, value: $0, to: month.start) }

        return Array(repeating: nil, count: leading) + dates.map(Optional.some)
    }

    private var weekdaySymbols: [String] {
        let symbols = calendar.veryShortStandaloneWeekdaySymbols
        let first = calendar.firstWeekday - 1

        return Array(symbols[first...] + symbols[..<first])
    }

    private var dayGrid: some View {
        let columns = Array(repeating: GridItem(.fixed(cell), spacing: 0), count: 7)

        return VStack(spacing: 4) {
            LazyVGrid(columns: columns, spacing: 0) {
                ForEach(Array(weekdaySymbols.enumerated()), id: \.offset) { _, symbol in
                    Text(symbol)
                        .font(.caption)
                        .foregroundStyle(akarui.colors.muted)
                        .frame(height: 20)
                }
            }

            LazyVGrid(columns: columns, spacing: 4) {
                ForEach(Array(monthDays.enumerated()), id: \.offset) { index, date in
                    if let date {
                        dayCell(date, column: index % 7)
                    } else {
                        Color.clear.frame(height: cell)
                    }
                }
            }
        }
    }

    private func dayCell(_ date: Date, column: Int) -> some View {
        let day = calendar.startOfDay(for: date)
        let span = marked
        let isInSpan = span?.contains(day) ?? false
        let isEdge = span.map { calendar.isDate(day, inSameDayAs: $0.first) || calendar.isDate(day, inSameDayAs: $0.last) } ?? false
        let isToday = calendar.isDateInToday(day)
        let isFuture = day > ChartCalendarMath.today
        let lastOfMonth = calendar.range(of: .day, in: .month, for: day)?.count == calendar.component(.day, from: day)
        let isBandStart = (span.map { calendar.isDate(day, inSameDayAs: $0.first) } ?? false) || column == 0 || calendar.component(.day, from: day) == 1
        let isBandEnd = (span.map { calendar.isDate(day, inSameDayAs: $0.last) } ?? false) || column == 6 || lastOfMonth

        return Button {
            click(day)
        } label: {
            Text(day.formatted(.dateTime.day()))
                .font(.system(size: 13, weight: isEdge || isToday ? .semibold : .regular))
                .monospacedDigit()
                .foregroundStyle(
                    isEdge ? akarui.colors.onAccent
                        : isToday ? akarui.colors.accent
                        : isFuture ? akarui.colors.muted.opacity(0.5)
                        : akarui.colors.ink
                )
                .frame(width: cell, height: cell)
                // The first and last day over the band of the days between.
                .background {
                    if isEdge {
                        Circle().fill(akarui.colors.accent).padding(2)
                    }
                }
                .background {
                    if isInSpan {
                        UnevenRoundedRectangle(
                            topLeadingRadius: isBandStart ? cell / 2 : 0,
                            bottomLeadingRadius: isBandStart ? cell / 2 : 0,
                            bottomTrailingRadius: isBandEnd ? cell / 2 : 0,
                            topTrailingRadius: isBandEnd ? cell / 2 : 0
                        )
                        .fill(akarui.colors.accentSoft)
                    }
                }
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(isFuture)
        .onHover { isInside in
            if isInside, !isFuture {
                hovered = day
            } else if hovered.map({ calendar.isDate($0, inSameDayAs: day) }) == true {
                hovered = nil
            }
        }
        .accessibilityLabel(day.formatted(date: .complete, time: .omitted))
        .accessibilityAddTraits(isEdge ? .isSelected : [])
    }

    /// The first click sets the first day; the second sets the last and chooses the days.
    private func click(_ day: Date) {
        if let anchor {
            choose(ChartDays(anchor, day))
            self.anchor = nil
        } else {
            anchor = day
        }
    }
}

/// A common span in the picker's list, marked when it is the one chosen.
private struct PresetRow: View {
    @Environment(\.akarui) private var akarui
    let name: String
    let isChosen: Bool
    let action: () -> Void
    @State private var isHovered = false

    var body: some View {
        Button(action: action) {
            Text(name)
                .font(.callout)
                .foregroundStyle(isChosen ? akarui.colors.onAccent : akarui.colors.ink)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 10)
                .padding(.vertical, 6)
                .background(
                    RoundedRectangle(cornerRadius: 8, style: .continuous)
                        .fill(isChosen ? akarui.colors.accent : isHovered ? akarui.colors.surface : .clear)
                )
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { isHovered = $0 }
    }
}
