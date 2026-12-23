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
    @State private var statistics: Loaded<StatisticsState> = .loading

    var body: some View {
        LoadedView(loaded: statistics) { shown in
            StatisticsContent(statistics: shown, metric: $metric, range: $range)
        }
        .task(id: "\(state.progressVersion)|\(metric)|\(range)") {
            let request: [String: JSONValue] = ["metric": .string(metric), "range": .string(range)]
            let loaded = await Loaded.run { try await state.engine.send("statistics", request, as: StatisticsState.self) }

            if case .failed = loaded, statistics.value != nil {
                return
            }

            statistics = loaded
        }
    }
}

private struct StatisticsContent: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let statistics: StatisticsState
    @Binding var metric: String
    @Binding var range: String

    var body: some View {
        let totals = statistics.totals

        Page {
            WrappingRow(spacing: 28, lineSpacing: 12) {
                Total(value: String(totals.learnedCount), label: "learned", detail: "\(totals.startedCount) started")
                Total(value: String(totals.reviewCount), label: "answers", detail: "")
                Total(value: totals.retentionText, label: "retention", detail: "remembered when due")
                Total(value: totals.accuracyText, label: "accuracy", detail: "of all answers")
                Total(value: totals.timeText, label: "study time", detail: "")
            }
            .frame(maxWidth: .infinity, alignment: .leading)

            ActivitySquaresView(activity: statistics.activity)
                .frame(maxWidth: .infinity)
                .padding(.vertical, 8)

            Heading("Activity")
            HStack(spacing: 10) {
                SegmentedChoice(choices: metrics, chosenValue: metric) { metric = $0 }.fixedSize()
                SegmentedChoice(choices: ranges, chosenValue: range) { range = $0 }.fixedSize()
            }
            BarChart(chart: statistics.chart)

            if !statistics.levels.isEmpty {
                Heading("By JLPT level")
                ForEach(statistics.levels, id: \.name) { level in
                    LevelRow(level: level)
                }
            }

            if !statistics.forecast.isEmpty {
                Heading("Coming up")
                HStack(spacing: 16) {
                    ForEach(statistics.forecast, id: \.label) { day in
                        VStack {
                            Text(String(day.count)).fontWeight(.semibold).foregroundStyle(akarui.colors.ink)
                            MutedText(day.label, size: 12)
                        }
                    }
                }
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

private struct Total: View {
    @Environment(\.akarui) private var akarui
    let value: String
    let label: String
    let detail: String

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(value).font(.system(size: 26, weight: .bold)).foregroundStyle(akarui.colors.ink)
            MutedText(label, size: 13)

            if !detail.isEmpty {
                MutedText(detail, size: 13)
            }
        }
    }
}

/// Bars for each day, week or month; the value of each is read out by screen readers.
private struct BarChart: View {
    @Environment(\.akarui) private var akarui
    let chart: ActivityChart

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(chart.totalText).font(.system(size: 22, weight: .semibold)).foregroundStyle(akarui.colors.ink)
            MutedText(chart.caption, size: 13)

            Canvas { context, size in
                drawBars(in: &context, size: size)
            }
            .frame(height: 140)
            .accessibilityLabel(spokenBars)

            HStack(spacing: 0) {
                ForEach(chart.bars) { bar in
                    MutedText(bar.axisLabel, size: 11).frame(maxWidth: .infinity)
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
