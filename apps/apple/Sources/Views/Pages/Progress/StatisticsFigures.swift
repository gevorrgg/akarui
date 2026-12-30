import SwiftUI

/// One of the overall figures: what it counts, the number, and a word on how it is counted.
struct TotalFigure: View {
    @Environment(\.akarui) private var akarui
    let value: String
    let label: String
    let detail: String

    /// The engine sends an en dash for a figure not known yet; it shows as a quiet em dash.
    private var isUnknown: Bool { value == "–" }

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(label)
                .font(.callout.weight(.medium))
                .foregroundStyle(akarui.colors.muted)

            Text(isUnknown ? "—" : value)
                #if os(iOS)
                .font(.title2.bold())
                #else
                .font(.system(size: 24, weight: .semibold))
                #endif
                .monospacedDigit()
                .foregroundStyle(isUnknown ? akarui.colors.muted : akarui.colors.ink)
                .lineLimit(1)
                .minimumScaleFactor(0.6)

            Text(detail)
                .font(.statisticCaption)
                .foregroundStyle(akarui.colors.muted)
                #if os(macOS)
                .lineLimit(2)
                #endif
                .fixedSize(horizontal: false, vertical: true)

            #if os(macOS)
            Spacer(minLength: 0)
            #endif
        }
        #if os(iOS)
        .frame(maxWidth: .infinity, alignment: .topLeading)
        #else
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        #endif
        .accessibilityElement(children: .combine)
    }
}

/// A share of the library: a ring with the percentage in it, and how many of how many.
struct CoverageRing: View {
    @Environment(\.akarui) private var akarui
    let title: String
    let count: Int
    let total: Int
    let detail: String

    private let ringSize: CGFloat = 76
    private let lineWidth: CGFloat = 8

    private var share: Double { total == 0 ? 0 : Double(count) / Double(total) }

    /// Whole percentages, with one decimal while under one percent but not nothing.
    private var percentText: String {
        let percent = share * 100
        let isUnderOnePercent = percent > 0 && percent < 1
        if isUnderOnePercent {
            return percent.formatted(.number.precision(.fractionLength(1))) + "%"
        }
        return Int(percent.rounded(.down)).formatted() + "%"
    }

    /// How much of the ring is filled: a small arc shows as soon as anything is learned.
    private var filledPart: Double {
        count == 0 ? 0 : max(0.02, min(1, share))
    }

    var body: some View {
        HStack(spacing: 16) {
            ring
            description
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("\(title): \(percentText), \(count) of \(total) \(detail)")
    }

    private var ring: some View {
        ZStack {
            Circle()
                .stroke(akarui.colors.ghost, lineWidth: lineWidth)

            // Filled from the top, clockwise.
            Circle()
                .trim(from: 0, to: filledPart)
                .stroke(akarui.colors.good, style: StrokeStyle(lineWidth: lineWidth, lineCap: .round))
                .rotationEffect(.degrees(-90))

            Text(percentText)
                #if os(iOS)
                .font(.headline)
                #else
                .font(.system(size: 17, weight: .semibold))
                #endif
                .monospacedDigit()
                .foregroundStyle(akarui.colors.ink)
                .minimumScaleFactor(0.7)
                .lineLimit(1)
                .padding(.horizontal, lineWidth + 4)
        }
        .frame(width: ringSize, height: ringSize)
    }

    private var description: some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(title)
                .font(.headline)
                .foregroundStyle(akarui.colors.ink)

            Text("\(count.formatted()) of \(total.formatted())")
                #if os(iOS)
                .font(.studyProgress)
                #else
                .font(.callout)
                .monospacedDigit()
                #endif
                .foregroundStyle(akarui.colors.ink)

            Text(detail)
                .font(.statisticCaption)
                .foregroundStyle(akarui.colors.muted)
                .fixedSize(horizontal: false, vertical: true)
        }
    }
}

/// A name, a detail beside it, and a thin bar filled to the share.
struct ShareRow: View {
    @Environment(\.akarui) private var akarui
    let name: String
    /// From 0 to 1.
    let share: Double
    let detail: String

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            #if os(iOS)
            ViewThatFits(in: .horizontal) {
                HStack(alignment: .firstTextBaseline) {
                    Text(name).font(.body.weight(.medium))
                    Spacer(minLength: 8)
                    Text(detail).font(.studyProgress).foregroundStyle(.secondary)
                }
                VStack(alignment: .leading, spacing: 2) {
                    Text(name).font(.body.weight(.medium))
                    Text(detail).font(.studyProgress).foregroundStyle(.secondary)
                }
            }
            #else
            HStack {
                Text(name).foregroundStyle(akarui.colors.ink).frame(width: 72, alignment: .leading)
                MutedText(detail, size: 13)
            }
            #endif
            ShareBar(share: share)
                .frame(height: 6)
        }
        .padding(.vertical, 4)
    }
}

/// A thin rounded bar, filled from the left to the share (0 to 1).
struct ShareBar: View {
    @Environment(\.akarui) private var akarui
    let share: Double

    var body: some View {
        GeometryReader { geometry in
            let boundedShare = min(1, max(0, share))
            ZStack(alignment: .leading) {
                Capsule().fill(akarui.colors.ghost)
                Capsule().fill(akarui.colors.good).frame(width: geometry.size.width * boundedShare)
            }
        }
    }
}

/// A character missed often, with how many times; opens the character's page.
struct DifficultCharacterButton: View {
    @Environment(Navigator.self) private var navigator
    @Environment(\.akarui) private var akarui
    let character: DifficultCharacter

    var body: some View {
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

/// Bars for each day, week or month, with the total above them; screen readers read each bar's value.
struct ActivityBarChart<Accessory: View>: View {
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
            #if os(iOS)
            ViewThatFits(in: .horizontal) {
                chartHeader
                VStack(alignment: .leading, spacing: 10) {
                    summary
                    accessory
                }
            }
            #else
            chartHeader
            #endif

            Canvas { context, size in
                drawBars(in: &context, size: size)
            }
            .frame(height: 140)
            .accessibilityLabel(spokenBars)

            axisLabels
        }
    }

    private var chartHeader: some View {
        HStack(alignment: .top) {
            summary
            Spacer(minLength: 12)
            accessory
        }
    }

    private var summary: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(chart.totalText).scaledFont(22, weight: .semibold).foregroundStyle(akarui.colors.ink)
            MutedText(chart.caption, size: 13)
        }
    }

    private var axisLabels: some View {
        HStack(spacing: 0) {
            ForEach(chart.bars) { bar in
                MutedText(bar.axisLabel, size: 11)
                    .lineLimit(1)
                    .minimumScaleFactor(0.5)
                    .frame(maxWidth: .infinity)
            }
        }
    }

    /// Each bar is centred in an even slot and takes 60% of its width; the tallest possible bar
    /// is `chart.scaleTop`.
    private func drawBars(in context: inout GraphicsContext, size: CGSize) {
        let slotWidth = size.width / CGFloat(max(1, chart.bars.count))
        let barWidth = slotWidth * 0.6
        let scaleTop = max(1, chart.scaleTop)

        for (index, bar) in chart.bars.enumerated() {
            let barHeight = CGFloat(bar.value / scaleTop) * size.height
            let barLeft = CGFloat(index) * slotWidth + (slotWidth - barWidth) / 2
            let barRectangle = CGRect(x: barLeft, y: size.height - barHeight, width: barWidth, height: barHeight)
            context.fill(Path(roundedRect: barRectangle, cornerRadius: 4), with: .color(akarui.colors.accent))
        }

        var baseline = Path()
        baseline.move(to: CGPoint(x: 0, y: size.height))
        baseline.addLine(to: CGPoint(x: size.width, y: size.height))
        context.stroke(baseline, with: .color(akarui.colors.ghost), lineWidth: 1)
    }

    private var spokenBars: String {
        chart.bars.map { bar in "\(bar.title): \(bar.valueText)" }.joined(separator: ", ")
    }
}
