import SwiftUI

/// The days as squares on the Mac, read like a calendar: the months over their weeks, the weekdays
/// beside the rows, a key from less to more, and what a day held when the pointer rests on it.
/// The squares grow or shrink to the width they are given, up to their usual size.
struct ActivityCalendar: View {
    @Environment(\.akarui) private var akarui
    let activity: ActivitySquares
    /// What the squares cover ("2026", "the last 6 months"), for the summary under them.
    var periodName: String?
    /// On a phone a year of weeks does not fit: the weeks scroll sideways at a fixed size, starting
    /// at the latest, with the weekdays and the line under them staying in place.
    var scrolls = false

    @State private var width: CGFloat = 0
    @State private var hoveredDay: DaySquare?

    private static let scrollingStep: CGFloat = 13
    private let largestStep: CGFloat = 18
    private let smallestStep: CGFloat = 9
    private let weekdayColumn: CGFloat = 30
    private let monthRow: CGFloat = 18
    private static let weekdayNames = ["Mon", "", "Wed", "", "Fri", "", ""]

    private let footerHeight: CGFloat = 20
    private let footerSpacing: CGFloat = 10

    var body: some View {
        // The width comes from the page, never from the squares: they are sized to fit it.
        GeometryReader { geometry in
            VStack(alignment: .leading, spacing: footerSpacing) {
                HStack(alignment: .top, spacing: 0) {
                    weekdays
                    if scrolls {
                        ScrollView(.horizontal) {
                            weeks
                        }
                        .scrollIndicators(.hidden)
                        .defaultScrollAnchor(.trailing)
                    } else {
                        weeks
                    }
                }

                footer
                    .frame(width: scrolls ? geometry.size.width : gridWidth, height: footerHeight)
            }
            .onAppear { width = geometry.size.width }
            .onChange(of: geometry.size.width) { _, newWidth in width = newWidth }
        }
        .frame(height: monthRow + step * 7 + footerSpacing + footerHeight)
    }

    private var gridWidth: CGFloat { weekdayColumn + CGFloat(weekCount) * step - gap }

    private var weeks: some View {
        VStack(alignment: .leading, spacing: 0) {
            months
            squares
        }
    }

    // Layout

    private var weekCount: Int { max(1, activity.weeks.count) }

    /// The distance from one square to the next: as large as fits, and never larger than usual.
    private var step: CGFloat {
        if scrolls { return Self.scrollingStep }
        guard width > 0 else { return largestStep }
        let fitting = (width - weekdayColumn) / CGFloat(weekCount)

        return max(smallestStep, min(largestStep, fitting.rounded(.down)))
    }

    private var gap: CGFloat { max(2, (step * 0.2).rounded()) }
    private var square: CGFloat { step - gap }

    private var weekdays: some View {
        VStack(alignment: .leading, spacing: 0) {
            Color.clear.frame(width: weekdayColumn, height: monthRow)

            ForEach(Array(Self.weekdayNames.enumerated()), id: \.offset) { _, name in
                Text(name)
                    .font(.system(size: 10))
                    .foregroundStyle(akarui.colors.muted)
                    .frame(width: weekdayColumn, height: step, alignment: .leading)
            }
        }
        .accessibilityHidden(true)
    }

    /// Each month's name over the first of its weeks; a name runs on over the next weeks.
    private var months: some View {
        ZStack(alignment: .topLeading) {
            ForEach(Array(activity.monthLabels.enumerated()), id: \.offset) { index, label in
                if !label.isEmpty {
                    Text(label)
                        .font(.system(size: 10))
                        .foregroundStyle(akarui.colors.muted)
                        .fixedSize()
                        .offset(x: CGFloat(index) * step)
                }
            }
        }
        .frame(width: CGFloat(weekCount) * step, height: monthRow, alignment: .topLeading)
        .accessibilityHidden(true)
    }

    private var squares: some View {
        Canvas { context, _ in
            drawSquares(in: &context)
        }
        .frame(width: CGFloat(weekCount) * step, height: step * 7)
        .onContinuousHover { phase in
            switch phase {
            case .active(let location): hoveredDay = day(at: location)
            case .ended: hoveredDay = nil
            }
        }
        #if os(iOS)
        // No pointer on a phone: a tap shows the day, a second tap on it hides it again.
        .onTapGesture { location in
            let tapped = day(at: location)
            hoveredDay = tapped?.key == hoveredDay?.key ? nil : tapped
        }
        #endif
        .accessibilityElement()
        .accessibilityLabel(summary)
    }

    private func drawSquares(in context: inout GraphicsContext) {
        let shades = akarui.colors.activityShades

        for (weekIndex, week) in activity.weeks.enumerated() {
            for (dayIndex, day) in week.enumerated() where day.isOutside != true {
                let shadeIndex = min(max(day.shade, 0), shades.count - 1)
                let rectangle = CGRect(x: CGFloat(weekIndex) * step, y: CGFloat(dayIndex) * step, width: square, height: square)
                let shape = Path(roundedRect: rectangle, cornerRadius: square * 0.25)

                context.fill(shape, with: .color(shades.isEmpty ? akarui.colors.ghost : shades[shadeIndex]))

                if day.key == hoveredDay?.key {
                    context.stroke(shape, with: .color(akarui.colors.ink.opacity(0.7)), lineWidth: 1.5)
                }
            }
        }
    }

    private func day(at location: CGPoint) -> DaySquare? {
        let weekIndex = Int(location.x / step)
        let dayIndex = Int(location.y / step)

        guard activity.weeks.indices.contains(weekIndex), (0..<7).contains(dayIndex),
              activity.weeks[weekIndex].indices.contains(dayIndex) else {
            return nil
        }

        let day = activity.weeks[weekIndex][dayIndex]

        return day.isOutside == true ? nil : day
    }

    // Under the squares

    private var footer: some View {
        HStack(alignment: .firstTextBaseline, spacing: 12) {
            // The day under the pointer, or the period at a glance.
            Text(hoveredDay?.description ?? summary)
                .font(.callout)
                .foregroundStyle(hoveredDay == nil ? akarui.colors.muted : akarui.colors.ink)
                .lineLimit(1)
                .truncationMode(.tail)
                .contentTransition(.identity)

            Spacer(minLength: 0)

            key
        }
    }

    private var key: some View {
        HStack(spacing: 4) {
            Text("Less").font(.system(size: 10)).foregroundStyle(akarui.colors.muted)

            ForEach(Array(akarui.colors.activityShades.enumerated()), id: \.offset) { _, shade in
                RoundedRectangle(cornerRadius: 2.5, style: .continuous)
                    .fill(shade)
                    .frame(width: 10, height: 10)
            }

            Text("More").font(.system(size: 10)).foregroundStyle(akarui.colors.muted)
        }
        .accessibilityHidden(true)
    }

    /// "48 days of study, 1 312 answers in 2026 · 3 days in a row"
    private var summary: String {
        let days = activity.weeks.joined().filter { $0.isOutside != true }
        let studiedDays = days.filter { $0.answerCount > 0 }.count
        let answers = days.reduce(0) { $0 + $1.answerCount }
        let dayWord = studiedDays == 1 ? "day" : "days"
        let answerWord = answers == 1 ? "answer" : "answers"
        let period = periodName.map { " in \($0)" } ?? ""

        return "\(studiedDays) \(dayWord) of study, \(answers.formatted()) \(answerWord)\(period) · \(activity.streakText)"
    }
}
